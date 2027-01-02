using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CutiePie.Core.Editor
{
    /// <summary>
    /// Android build'leri: imzalı AAB (Google Play) ve debug imzalı test APK'sı.
    /// AAB'yi Unity debug anahtarıyla üretir; debug imzası çıkarılıp yerine jarsigner ile gerçek imza atılır.
    /// Böylece şifre PlayerSettings'e, Library'ye ve Gradle önbelleğine hiç girmez.
    /// İmza bilgileri yalnızca ortam değişkenlerinden okunur; şifre komut satırına veya log'a yazılmaz.
    /// Batchmode: -buildTarget Android -executeMethod CutiePie.Core.Editor.AndroidBuilder.BuildAab (ya da BuildDebugApk).
    /// İmzalı AAB için önerilen yol: Tools/build-aab.ps1.
    /// Debug APK ayrı bir uygulamadır ("Cutie Pie Dev", com.cutiepiegame.app.dev): telefonda Play sürümünün yanına kurulur.
    /// Ad ve paket yalnızca build sürerken değişir, sonra ProjectSettings.asset eski hâline döner (WithDebugIdentity).
    /// </summary>
    public static class AndroidBuilder
    {
        private const string Root = "Cutie Pie/Build/";
        private const string AabPath = Root + "AAB (imzalı)";
        private const string ApkPath = Root + "APK (test, debug imza, Cutie Pie Dev)";
        private const string VersionPath = Root + "versionCode +1";

        private const string KeystoreVariable = "CUTIEPIE_KEYSTORE";
        private const string KeystorePassVariable = "CUTIEPIE_KEYSTORE_PASS";
        private const string KeyAliasVariable = "CUTIEPIE_KEY_ALIAS";
        private const string KeyPassVariable = "CUTIEPIE_KEY_PASS";

        private const string OutputFolder = @"C:\Builds";
        private const string ProductFileName = "cutiepie";

        // Play'deki uygulamanın kimliği: paket adı yayından sonra değiştirilemez, AAB yalnızca bununla üretilir.
        public const string ReleaseApplicationId = "com.cutiepiegame.app";
        public const string ReleaseProductName = "Cutie Pie";

        // Debug APK'nın kimliği.
        public const string DebugApplicationId = ReleaseApplicationId + ".dev";
        public const string DebugProductName = ReleaseProductName + " Dev";

        private const string SettingsPath = "ProjectSettings/ProjectSettings.asset";

        /// <summary>Debug build sürerken ayarların yedeği; Unity yarıda kapanırsa sonraki açılışta geri yüklenir.</summary>
        public const string SettingsBackupPath = "Library/AndroidBuilder/ProjectSettings.asset.yedek";

        // İmzası doğrulanmamış AAB yalnızca burada durur; her durumda silinir (Tools/build-aab.ps1'deki yolla aynı olmalı).
        private const string TempFolder = OutputFolder + @"\_aab-gecici";

        // Google Play'in istediği en düşük hedef API (CLAUDE.md).
        private const int RequiredTargetSdk = 36;

        private static readonly Regex SignatureFile =
            new Regex(@"^META-INF/([^/]+\.(SF|RSA|DSA|EC)|MANIFEST\.MF)$", RegexOptions.IgnoreCase);
        private static readonly Regex SignatureBlock = new Regex(@"^META-INF/[^/]+\.(RSA|DSA|EC)$", RegexOptions.IgnoreCase);
        private static readonly Regex Sha256Fingerprint = new Regex(@"SHA256:\s*((?:[0-9A-F]{2}:){31}[0-9A-F]{2})");

        // ------------------------------------------------------------------ Menüler

        [MenuItem(AabPath, false, 0)]
        private static void BuildAabFromMenu() => RunFromMenu(BuildAab);

        [MenuItem(ApkPath, false, 1)]
        private static void BuildDebugApkFromMenu() => RunFromMenu(BuildDebugApk);

        [MenuItem(VersionPath, false, 20)]
        private static void IncrementVersionCode()
        {
            int current = PlayerSettings.Android.bundleVersionCode;
            int next = current + 1;
            if (!EditorUtility.DisplayDialog("versionCode +1",
                    $"versionCode {current} → {next} yapılsın mı?\n\nHer Google Play yüklemesi öncekinden büyük bir versionCode ister.",
                    "Artır", "Vazgeç"))
            {
                return;
            }

            PlayerSettings.Android.bundleVersionCode = next;
            AssetDatabase.SaveAssets();
            Debug.Log($"[AndroidBuilder] versionCode {current} → {next}. ProjectSettings.asset değişti, commit edilmeli.");
        }

        private static void RunFromMenu(Action build)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            try
            {
                build();
            }
            catch (BuildFailedException e)
            {
                Debug.LogError(e.Message);
                EditorUtility.DisplayDialog("Build alınamadı", e.Message, "Tamam");
            }
        }

        // ------------------------------------------------------------------ Build'ler

        /// <summary>Google Play için imzalı AAB ve native sembol paketi üretir.</summary>
        public static void BuildAab()
        {
            CheckPlayerSettings();
            CheckReleaseIdentity();
            SigningInfo signing = SigningInfo.FromEnvironment();

            // Gradle gibi alt süreçler şifreyi ortamdan miras almasın.
            string keystorePass = Environment.GetEnvironmentVariable(KeystorePassVariable);
            string keyPass = Environment.GetEnvironmentVariable(KeyPassVariable);
            Environment.SetEnvironmentVariable(KeystorePassVariable, null);
            Environment.SetEnvironmentVariable(KeyPassVariable, null);

            try
            {
                // Şifre ya da alias yanlışsa uzun build başlamadan durur.
                string expectedFingerprint = ReadKeystoreFingerprint(signing);

                DeleteTempFolder();
                string debugSigned = Path.Combine(TempFolder, "debug-imzali.aab");
                string signed = Path.Combine(TempFolder, "imzali.aab");
                Build(debugSigned, true);

                RemoveSignature(debugSigned);
                Sign(debugSigned, signed, signing);
                VerifySignature(signed, expectedFingerprint);

                // Son adı yalnızca doğrulanmış dosya alır.
                string output = OutputPath(".aab");
                MoveOver(signed, output);
                foreach (string symbols in Directory.GetFiles(TempFolder, "*.symbols.zip"))
                {
                    MoveOver(symbols, OutputPath(".symbols.zip"));
                }

                Debug.Log($"[AndroidBuilder] İmza doğrulandı, sertifika SHA256: {expectedFingerprint}");
                Debug.Log($"[AndroidBuilder] Build hazır: {output}");
            }
            finally
            {
                DeleteTempFolder();

                // Açık editörde menü yeniden kullanılabilsin; batchmode'da süreç zaten kapanır.
                if (!Application.isBatchMode)
                {
                    Environment.SetEnvironmentVariable(KeystorePassVariable, keystorePass);
                    Environment.SetEnvironmentVariable(KeyPassVariable, keyPass);
                }
            }
        }

        /// <summary>
        /// Cihazda denemek için debug imzalı APK üretir; keystore gerekmez. Play sürümünden ayrı uygulamadır (Cutie Pie Dev).
        /// </summary>
        public static void BuildDebugApk()
        {
            CheckPlayerSettings();
            CheckReleaseIdentity();
            string output = OutputPath("-dev-debug.apk");
            WithDebugIdentity(() => Build(output, false));
            Debug.Log($"[AndroidBuilder] Build hazır: {output} ({DebugProductName}, {DebugApplicationId})");
        }

        /// <summary>
        /// build sürerken uygulamanın adını ve paketini debug kimliğine çevirir. Bitince, hata olsa da, ayarlar geri yüklenir ve
        /// ProjectSettings.asset bayt bayt eski hâline döner.
        /// </summary>
        public static void WithDebugIdentity(Action build)
        {
            // Editörde bekleyen ayar değişiklikleri varsa önce diske yazılsın; yedek onları da içersin.
            AssetDatabase.SaveAssets();
            byte[] original = File.ReadAllBytes(SettingsPath);
            string applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            string productName = PlayerSettings.productName;
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsBackupPath));
            File.WriteAllBytes(SettingsBackupPath, original);

            try
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, DebugApplicationId);
                PlayerSettings.productName = DebugProductName;
                build();
            }
            finally
            {
                RestoreSettings(original, applicationId, productName);
            }
        }

        private static void RestoreSettings(byte[] original, string applicationId, string productName)
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
            PlayerSettings.productName = productName;
            AssetDatabase.SaveAssets();
            if (!File.ReadAllBytes(SettingsPath).SequenceEqual(original))
            {
                File.WriteAllBytes(SettingsPath, original);
            }

            File.Delete(SettingsBackupPath);
        }

        // Debug build sırasında Unity kapanmış ya da çökmüşse ayarlar debug kimliğiyle kalabilir; yedekten döner.
        [InitializeOnLoadMethod]
        private static void RestoreAfterCrash()
        {
            if (BuildPipeline.isBuildingPlayer || !File.Exists(SettingsBackupPath))
            {
                return;
            }

            RestoreSettings(File.ReadAllBytes(SettingsBackupPath), ReleaseApplicationId, ReleaseProductName);
            Debug.LogWarning("[AndroidBuilder] Debug build yarıda kalmış; ProjectSettings.asset yedekten geri yüklendi.");
        }

        // Her iki build de debug anahtarıyla üretilir; gerçek keystore Unity'ye verilmez.
        private static void Build(string outputPath, bool appBundle)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            bool oldAppBundle = EditorUserBuildSettings.buildAppBundle;
            AndroidCreateSymbols oldSymbols = EditorUserBuildSettings.androidCreateSymbols;

            BuildReport report;
            try
            {
                EditorUserBuildSettings.buildAppBundle = appBundle;
                EditorUserBuildSettings.androidCreateSymbols = appBundle ? AndroidCreateSymbols.Public : AndroidCreateSymbols.Disabled;

                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = outputPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None // Development Build kapalı.
                });
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = oldAppBundle;
                EditorUserBuildSettings.androidCreateSymbols = oldSymbols;
            }

            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new BuildFailedException(
                    $"[AndroidBuilder] Build başarısız: {report.summary.result}, {report.summary.totalErrors} hata. Ayrıntı Console/log dosyasında.");
            }
        }

        private static string OutputPath(string suffix) => Path.Combine(OutputFolder,
            $"{ProductFileName}-{PlayerSettings.bundleVersion}-{PlayerSettings.Android.bundleVersionCode}{suffix}");

        // ------------------------------------------------------------------ Kontroller

        private static void CheckPlayerSettings()
        {
            var errors = new List<string>();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                errors.Add("Aktif platform Android değil (File > Build Settings > Android > Switch Platform).");
            }

            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP)
            {
                errors.Add("Scripting Backend IL2CPP olmalı.");
            }

            if (PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
            {
                errors.Add("Target Architectures yalnızca ARM64 olmalı.");
            }

            if (PlayerSettings.Android.useCustomKeystore)
            {
                errors.Add("Player Settings > Publishing Settings > Custom Keystore kapalı olmalı; imzayı build aracı atar.");
            }

            if ((int)PlayerSettings.Android.targetSdkVersion < RequiredTargetSdk)
            {
                errors.Add($"Target API Level en az {RequiredTargetSdk} olmalı.");
            }

            ThrowIfAny(errors);
        }

        /// <summary>Uygulama adı ya da paketi Play'dekinden farklıysa build başlamaz (ör. debug kimliği geri dönmediyse).</summary>
        public static void CheckReleaseIdentity()
        {
            var errors = new List<string>();
            string applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if (applicationId != ReleaseApplicationId)
            {
                errors.Add($"Paket adı {ReleaseApplicationId} olmalı, şu an {applicationId}.");
            }

            if (PlayerSettings.productName != ReleaseProductName)
            {
                errors.Add($"Uygulama adı \"{ReleaseProductName}\" olmalı, şu an \"{PlayerSettings.productName}\".");
            }

            ThrowIfAny(errors);
        }

        private static void ThrowIfAny(List<string> errors)
        {
            if (errors.Count > 0)
            {
                throw new BuildFailedException("[AndroidBuilder] Build başlatılmadı:\n- " + string.Join("\n- ", errors));
            }
        }

        // ------------------------------------------------------------------ İmzalama

        // Unity'nin attığı debug imzasını tamamen çıkarır; diğer girdiler olduğu gibi kalır.
        private static void RemoveSignature(string aabPath)
        {
            using (ZipArchive zip = ZipFile.Open(aabPath, ZipArchiveMode.Update))
            {
                foreach (ZipArchiveEntry entry in zip.Entries.Where(e => SignatureFile.IsMatch(e.FullName)).ToList())
                {
                    entry.Delete();
                }
            }
        }

        private static void Sign(string input, string output, SigningInfo signing)
        {
            RunJdkTool("jarsigner",
                $"-keystore \"{signing.KeystorePath}\" -storepass:env {KeystorePassVariable} -keypass:env {KeyPassVariable} " +
                $"-signedjar \"{output}\" \"{input}\" \"{signing.KeyAlias}\"", signing);
        }

        private static void VerifySignature(string aabPath, string expectedFingerprint)
        {
            // jarsigner imzasız dosyada da 0 döndürür; bu yüzden çıktısına bakılır.
            string result = RunJdkTool("jarsigner", $"-verify \"{aabPath}\"", null);
            if (!result.Contains("jar verified.") || result.Contains("unsigned entries"))
            {
                throw new BuildFailedException("[AndroidBuilder] AAB imzası doğrulanamadı:\n" + result);
            }

            int blockCount;
            using (ZipArchive zip = ZipFile.OpenRead(aabPath))
            {
                blockCount = zip.Entries.Count(e => SignatureBlock.IsMatch(e.FullName));
            }

            List<string> fingerprints = ReadFingerprints(RunJdkTool("keytool", $"-printcert -jarfile \"{aabPath}\"", null));
            if (blockCount != 1 || fingerprints.Count != 1 || fingerprints[0] != expectedFingerprint)
            {
                throw new BuildFailedException(
                    "[AndroidBuilder] AAB'de yalnızca keystore'un sertifikası olmalı. " +
                    $"İmza sayısı: {blockCount}, sertifikalar: {string.Join(", ", fingerprints)}, beklenen: {expectedFingerprint}");
            }
        }

        private static string ReadKeystoreFingerprint(SigningInfo signing)
        {
            string result = RunJdkTool("keytool",
                $"-list -v -keystore \"{signing.KeystorePath}\" -alias \"{signing.KeyAlias}\" -storepass:env {KeystorePassVariable}", signing);
            List<string> fingerprints = ReadFingerprints(result);
            if (fingerprints.Count == 0)
            {
                throw new BuildFailedException("[AndroidBuilder] Keystore'daki sertifikanın parmak izi okunamadı.");
            }

            return fingerprints[0];
        }

        private static List<string> ReadFingerprints(string keytoolOutput) =>
            Sha256Fingerprint.Matches(keytoolOutput).Cast<Match>().Select(m => m.Groups[1].Value).ToList();

        // Şifreler yalnızca çalıştırılan aracın ortam değişkenlerine konur.
        private static string RunJdkTool(string tool, string arguments, SigningInfo signing)
        {
            string androidPlayer = BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None);
            string executable = Application.platform == RuntimePlatform.WindowsEditor ? tool + ".exe" : tool;
            var startInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(androidPlayer, "OpenJDK", "bin", executable),
                Arguments = "-J-Duser.language=en " + arguments, // Çıktı her bilgisayarda aynı dilde okunsun.
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            if (signing != null)
            {
                startInfo.EnvironmentVariables[KeystorePassVariable] = signing.KeystorePass;
                startInfo.EnvironmentVariables[KeyPassVariable] = signing.KeyPass;
            }

            using (Process process = Process.Start(startInfo))
            {
                var error = process.StandardError.ReadToEndAsync();
                string output = process.StandardOutput.ReadToEnd() + error.Result;
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    throw new BuildFailedException($"[AndroidBuilder] {tool} başarısız (çıkış kodu {process.ExitCode}):\n{output.Trim()}");
                }

                return output;
            }
        }

        // ------------------------------------------------------------------ Dosyalar

        private static void MoveOver(string source, string destination)
        {
            File.Delete(destination);
            File.Move(source, destination);
        }

        private static void DeleteTempFolder()
        {
            if (Directory.Exists(TempFolder))
            {
                Directory.Delete(TempFolder, true);
            }
        }

        // ------------------------------------------------------------------ İmza bilgisi

        private sealed class SigningInfo
        {
            public string KeystorePath { get; private set; }
            public string KeystorePass { get; private set; }
            public string KeyAlias { get; private set; }
            public string KeyPass { get; private set; }

            public static SigningInfo FromEnvironment()
            {
                var errors = new List<string>();
                var info = new SigningInfo
                {
                    KeystorePath = Read(KeystoreVariable, errors),
                    KeystorePass = Read(KeystorePassVariable, errors),
                    KeyAlias = Read(KeyAliasVariable, errors)
                };

                if (!string.IsNullOrEmpty(info.KeystorePath) && !File.Exists(info.KeystorePath))
                {
                    errors.Add($"{KeystoreVariable} ile verilen keystore dosyası yok: {info.KeystorePath}");
                }

                if (errors.Count > 0)
                {
                    errors.Add("İmzalı AAB için Tools/build-aab.ps1 betiğini kullanın.");
                }

                ThrowIfAny(errors);

                // Boşsa anahtar şifresi keystore şifresiyle aynıdır (PKCS12).
                string keyPass = Environment.GetEnvironmentVariable(KeyPassVariable);
                info.KeyPass = string.IsNullOrEmpty(keyPass) ? info.KeystorePass : keyPass;
                return info;
            }

            private static string Read(string variable, List<string> errors)
            {
                string value = Environment.GetEnvironmentVariable(variable);
                if (string.IsNullOrEmpty(value))
                {
                    errors.Add($"{variable} ortam değişkeni tanımlı değil.");
                }

                return value;
            }
        }
    }
}
