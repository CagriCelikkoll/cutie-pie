<#
.SYNOPSIS
    Google Play için imzalı AAB üretir (Unity batchmode).
.DESCRIPTION
    Keystore şifresini gizli girişle sorar, yalnızca bu sürecin ortam değişkenlerine koyar ve iş bitince siler.
    CUTIEPIE_KEYSTORE_PASS zaten tanımlıysa sormaz. Şifre dosyaya, komut satırına veya log'a yazılmaz.
.EXAMPLE
    .\Tools\build-aab.ps1
#>
[CmdletBinding()]
param(
    [string]$Keystore = 'C:\Keys\cutiepie-upload.keystore',
    [string]$KeyAlias = 'cutiepie',
    # Boşsa ProjectVersion.txt'deki sürüm Unity Hub'ın varsayılan klasöründe aranır.
    [string]$UnityPath = ''
)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$settingsPath = Join-Path $project 'ProjectSettings\ProjectSettings.asset'
$logPath = Join-Path $project 'Logs\build-aab.log'
# AndroidBuilder.cs'deki TempFolder ile aynı olmalı.
$tempFolder = 'C:\Builds\_aab-gecici'
$variables = 'CUTIEPIE_KEYSTORE', 'CUTIEPIE_KEYSTORE_PASS', 'CUTIEPIE_KEY_ALIAS', 'CUTIEPIE_KEY_PASS'

function Test-UnityOpen {
    $lock = Join-Path $project 'Temp\UnityLockfile'
    if (-not (Test-Path -LiteralPath $lock)) { return $false }
    try {
        # Çökmeden kalan eski kilit dosyası açılabilir; açık Unity dosyayı tutar.
        $stream = [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None')
        $stream.Close()
        return $false
    } catch {
        return $true
    }
}

# Normalde AndroidBuilder siler; buradaki, Unity çökerse ya da kapatılırsa kalan doğrulanmamış AAB içindir.
function Remove-TempFolder {
    if (-not (Test-Path -LiteralPath $tempFolder)) { return }
    foreach ($attempt in 1..5) {
        try {
            Remove-Item -LiteralPath $tempFolder -Recurse -Force
            return
        } catch {
            Start-Sleep -Seconds 1 # Kapanmakta olan alt süreçler dosyayı tutuyor olabilir.
        }
    }
    Write-Warning "Geçici klasör silinemedi, elle silin: $tempFolder"
}

# --- Ön kontroller ---
if (Test-UnityOpen) {
    Write-Host 'HATA: Proje Unity''de açık. Unity''yi kapatıp yeniden deneyin.' -ForegroundColor Red
    exit 1
}

if (-not $UnityPath) {
    $versionLine = Get-Content -LiteralPath (Join-Path $project 'ProjectSettings\ProjectVersion.txt') -TotalCount 1
    $version = ($versionLine -split ':')[1].Trim()
    $UnityPath = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$version\Editor\Unity.exe"
}
$keytool = Join-Path (Split-Path -Parent $UnityPath) 'Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe'

foreach ($file in $UnityPath, $keytool, $Keystore) {
    if (-not (Test-Path -LiteralPath $file)) {
        Write-Host "HATA: Dosya bulunamadı: $file" -ForegroundColor Red
        exit 1
    }
}

# --- Build ---
$oldValues = @{}
foreach ($name in $variables) { $oldValues[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
$settingsBefore = [IO.File]::ReadAllBytes($settingsPath)
$unityStarted = $false
$unity = $null
$exitCode = 1

try {
    $env:CUTIEPIE_KEYSTORE = (Resolve-Path -LiteralPath $Keystore).ProviderPath
    $env:CUTIEPIE_KEY_ALIAS = $KeyAlias
    if (-not $env:CUTIEPIE_KEYSTORE_PASS) {
        $secure = Read-Host -Prompt 'Keystore şifresi' -AsSecureString
        $env:CUTIEPIE_KEYSTORE_PASS = (New-Object Net.NetworkCredential('', $secure)).Password
    }

    # Uzun build'den önce şifre ve alias denenir; şifre komut satırında görünmez (:env).
    if ($env:CUTIEPIE_KEYSTORE_PASS) {
        & $keytool -list -keystore $env:CUTIEPIE_KEYSTORE -alias $KeyAlias -storepass:env CUTIEPIE_KEYSTORE_PASS | Out-Null
    }
    if (-not $env:CUTIEPIE_KEYSTORE_PASS -or $LASTEXITCODE -ne 0) {
        Write-Host 'HATA: Keystore açılamadı. Şifre ya da alias yanlış.' -ForegroundColor Red
    } else {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $logPath) | Out-Null
        if (Test-Path -LiteralPath $logPath) { Remove-Item -LiteralPath $logPath -Force }

        Write-Host "Build başladı, birkaç dakika sürebilir. Log: $logPath"
        $arguments = "-batchmode -quit -projectPath `"$project`" -buildTarget Android " +
            "-executeMethod CutiePie.Core.Editor.AndroidBuilder.BuildAab -logFile `"$logPath`""
        $unityStarted = $true
        $startTime = Get-Date
        # -Wait kullanılmaz: arkada kalan Gradle sürecini de beklerdi.
        $unity = Start-Process -FilePath $UnityPath -ArgumentList $arguments -PassThru
        $null = $unity.Handle # ExitCode'un okunabilmesi için.
        $unity.WaitForExit()
        $exitCode = $unity.ExitCode
    }
} finally {
    # Ctrl+C ile kesilirse Unity şifreyle çalışmaya devam etmesin.
    if ($unity -and -not $unity.HasExited) {
        & taskkill.exe /PID $unity.Id /T /F | Out-Null
        $unity.WaitForExit()
    }
    foreach ($name in $variables) { [Environment]::SetEnvironmentVariable($name, $oldValues[$name], 'Process') }

    if ($unityStarted) {
        # Unity'nin başlattığı adb sunucusu açık kalır ve şifreli ortamı miras almış olabilir; önceden açık olana dokunulmaz.
        Get-Process -Name adb -ErrorAction SilentlyContinue | Where-Object { $_.StartTime -gt $startTime } |
            Stop-Process -Force -ErrorAction SilentlyContinue
        Remove-TempFolder
        $settingsAfter = [IO.File]::ReadAllBytes($settingsPath)
        if ([Convert]::ToBase64String($settingsBefore) -ne [Convert]::ToBase64String($settingsAfter)) {
            [IO.File]::WriteAllBytes($settingsPath, $settingsBefore)
            Write-Warning 'ProjectSettings.asset build sırasında değişmişti; build öncesi hâline getirildi.'
        }
    }
}

# --- Sonuç ---
if (-not $unityStarted) { exit 1 }

$log = @(Get-Content -LiteralPath $logPath -Encoding UTF8 -ErrorAction SilentlyContinue)
$ready = $log | Where-Object { $_ -match '^\[AndroidBuilder\] Build hazır: (.+)$' } | Select-Object -Last 1
if ($exitCode -ne 0 -or -not $ready) {
    Write-Host "HATA: Build başarısız (Unity çıkış kodu $exitCode). Log: $logPath" -ForegroundColor Red
    $log | Where-Object { $_ -match '\[AndroidBuilder\]|error CS\d+|^- (?!Loaded|Finished)' } | Select-Object -Unique -First 20 | ForEach-Object { Write-Host "  $_" }
    exit 1
}

$aab = ($ready -replace '^\[AndroidBuilder\] Build hazır: ', '').Trim()
$log | Where-Object { $_ -match '^\[AndroidBuilder\] İmza doğrulandı' } | Select-Object -Last 1 | ForEach-Object { Write-Host $_ }
Write-Host "BAŞARILI: $aab ($([math]::Round((Get-Item -LiteralPath $aab).Length / 1MB, 1)) MB)" -ForegroundColor Green
$symbols = [IO.Path]::ChangeExtension($aab, '.symbols.zip')
if (Test-Path -LiteralPath $symbols) {
    Write-Host "Semboller: $symbols ($([math]::Round((Get-Item -LiteralPath $symbols).Length / 1MB, 1)) MB)"
}
Write-Host "Log: $logPath"
exit 0
