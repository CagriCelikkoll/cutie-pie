using UnityEditor;

namespace CutiePie.Core.Editor
{
    /// <summary>
    /// Yalnızca editörde: güvenli alanı (çentik) Play modunda taklit eder ("Cutie Pie/Güvenli Alan/…").
    /// SafeArea bileşenleri ve rozetler (CountBadge) bir sonraki karede yeni alana uyar. Edit moduna dönülünce taklit kapanır.
    /// Gerçek cihaz görünümleri için Device Simulator (Window > General > Device Simulator) da kullanılabilir.
    /// </summary>
    public static class SafeAreaMenu
    {
        private const string Root = "Cutie Pie/Güvenli Alan/";
        private const string LeftPath = Root + "Sol çentik (100 px)";
        private const string RightPath = Root + "Sağ çentik (100 px)";
        private const string OffPath = Root + "Kapalı";

        // Yalnızca editör denemesi için temsilî çentik genişliği (piksel).
        private const float NotchPixels = 100f;

        private static int s_mode; // 0 kapalı, 1 sol, 2 sağ

        [InitializeOnLoadMethod]
        private static void Init() => EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                Set(0);
            }
        };

        [MenuItem(LeftPath, false, 0)]
        private static void Left() => Set(1);

        [MenuItem(RightPath, false, 1)]
        private static void Right() => Set(2);

        [MenuItem(OffPath, false, 2)]
        private static void Off() => Set(0);

        [MenuItem(LeftPath, true)]
        private static bool LeftValidate() => Validate();

        [MenuItem(RightPath, true)]
        private static bool RightValidate() => Validate();

        [MenuItem(OffPath, true)]
        private static bool OffValidate() => Validate();

        private static bool Validate()
        {
            Menu.SetChecked(LeftPath, s_mode == 1);
            Menu.SetChecked(RightPath, s_mode == 2);
            Menu.SetChecked(OffPath, s_mode == 0);
            return true;
        }

        private static void Set(int mode)
        {
            s_mode = mode;
            switch (mode)
            {
                case 1:
                    SafeArea.SimulateInsets(NotchPixels, 0f);
                    break;
                case 2:
                    SafeArea.SimulateInsets(0f, NotchPixels);
                    break;
                default:
                    SafeArea.StopSimulating();
                    break;
            }
        }
    }
}
