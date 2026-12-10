using System;
using UnityEngine;

namespace CutiePie.Core
{
    /// <summary>SafeArea bileşeninin güvenli alana yasladığı kenarlar.</summary>
    [Flags]
    public enum SafeAreaEdges
    {
        None = 0,
        Left = 1,
        Right = 2,
        Top = 4,
        Bottom = 8,
        Horizontal = Left | Right,
        Vertical = Top | Bottom,
        All = Left | Right | Top | Bottom
    }

    /// <summary>
    /// RectTransform'un seçilen kenarlarını cihazın güvenli alanının (Screen.safeArea: çentik, yuvarlak köşe, gezinme çubuğu)
    /// kenarlarına eşitler. Hesap üst kutunun ekrandaki yerine ve ölçeğine göre yapılır; bu yüzden hem tam ekran bir panelin
    /// içinde hem de ölçeklenen bir tasarım alanının (DesignAreaFitter) içinde çalışır. Üst kutu güvenli alandan darsa kutu
    /// üst kutunun dışına doğru genişler (ör. Shop üst barı 20:9'da tasarım alanından taşıp ekranın kenarlarına açılır).
    ///
    /// Kullanım:
    /// - Kenara yakın öğeleri (geri butonu, altın, başlık) tam ekran yayılan boş bir çocuğa ("SafeArea") koyun ve bu bileşeni
    ///   o çocuğa ekleyin. Zemin/arka plan çizimleri SafeArea'nın dışında, tam ekranda kalmalı (çentiğin altı da boyalı görünür).
    /// - Yatay oyunda genellikle Edges = Horizontal (Left | Right) yeterlidir; çentik sol ya da sağ kenardadır.
    /// - Kenar bayrağı açık olan eksende kutunun anchor'ları 0–1 yapılır; bayrağı kapalı uç üst kutunun kenarında kalır.
    ///   Hiç bayrağı olmayan eksene dokunulmaz (ör. Horizontal'da dikey anchor ve offset'ler sizde kalır).
    /// - Çocukları kenarlara bağlayın: soldakiler anchor (0, y), sağdakiler anchor (1, y). Oranla yerleşen çocuklar
    ///   (anchor 0.2–0.4 gibi) güvenli alan genişliğinin oranına göre yerleşir.
    /// - Yalnızca çalışma anında uygulanır (sahneye ekran boyutuna bağlı değer yazılmaz); 16:9'da çentik yoksa hiçbir şey
    ///   değişmez. Döndürme (Landscape Left ↔ Right) ve çözünürlük değişimi LateUpdate'te izlenir.
    /// - Editörde deneme: Play modunda Device Simulator ya da "Cutie Pie/Güvenli Alan" menüsü (SimulateInsets).
    ///   Testlerde SimulateInsets / StopSimulating kullanılır; hesap ComputeOffsets ile saf olarak da sınanabilir.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class SafeArea : MonoBehaviour
    {
        [Tooltip("Güvenli alanın kenarına yaslanacak kenarlar. Yatay oyunda genellikle Left | Right.")]
        [SerializeField] private SafeAreaEdges edges = SafeAreaEdges.Horizontal;

        private static bool s_simulating;
        private static float s_left;
        private static float s_right;
        private static float s_top;
        private static float s_bottom;

        private RectTransform _rectTransform;
        private DrivenRectTransformTracker _tracker;
        private State _lastState;
        private bool _hasState;

        // Son uygulamadaki girdiler; her karede karşılaştırılır (kutulama olmasın diye IEquatable).
        private struct State : IEquatable<State>
        {
            public Rect Safe;
            public Rect ParentScreen;
            public Vector2 ParentSize;
            public SafeAreaEdges Edges;

            public bool Equals(State other) =>
                Safe == other.Safe && ParentScreen == other.ParentScreen && ParentSize == other.ParentSize && Edges == other.Edges;
        }

        /// <summary>Yaslanan kenarlar; değişince hemen uygulanır.</summary>
        public SafeAreaEdges Edges
        {
            get => edges;
            set
            {
                edges = value;
                _hasState = false;
                Apply();
            }
        }

        /// <summary>Güvenli alan taklit ediliyor mu (SimulateInsets).</summary>
        public static bool IsSimulating => s_simulating;

        /// <summary>
        /// Editör/test kancası: güvenli alanı ekranın (Canvas'ın piksel alanının) kenarlarından verilen piksel kadar içeride
        /// kabul eder. Ör. SimulateInsets(100, 0) = 100 px sol çentik. StopSimulating'e kadar geçerlidir.
        /// </summary>
        public static void SimulateInsets(float left, float right, float top = 0f, float bottom = 0f)
        {
            s_simulating = true;
            s_left = Mathf.Max(0f, left);
            s_right = Mathf.Max(0f, right);
            s_top = Mathf.Max(0f, top);
            s_bottom = Mathf.Max(0f, bottom);
        }

        /// <summary>Taklidi kapatır; gerçek Screen.safeArea kullanılır.</summary>
        public static void StopSimulating() => s_simulating = false;

        /// <summary>
        /// Geçerli güvenli alan (piksel, sol alttan). screenRect: Canvas'ın çizildiği piksel alanı (kök Canvas.pixelRect);
        /// taklit bu alana uygulanır. Taklit yoksa Screen.safeArea, ekrana oranıyla screenRect'e taşınır (cihazda Overlay
        /// Canvas'ın alanı ekranın kendisidir, değer aynen döner; RenderTexture'a çizilen Canvas'ta da doğru kenarları verir).
        /// </summary>
        public static Rect GetSafeArea(Rect screenRect) =>
            s_simulating
                ? Inset(screenRect, s_left, s_right, s_top, s_bottom)
                : MapToRect(Screen.safeArea, new Vector2(Screen.width, Screen.height), screenRect);

        /// <summary>Ekran boyutundaki (screenSize) bir alanı, oranları korunarak hedef piksel alanına taşır.</summary>
        public static Rect MapToRect(Rect area, Vector2 screenSize, Rect target)
        {
            if (screenSize.x <= 0f || screenSize.y <= 0f || (target.size == screenSize && target.position == Vector2.zero))
            {
                return area;
            }

            float sx = target.width / screenSize.x;
            float sy = target.height / screenSize.y;
            return new Rect(target.x + area.x * sx, target.y + area.y * sy, area.width * sx, area.height * sy);
        }

        /// <summary>Ekran alanını kenarlardan içeri çeker (genişlik/yükseklik eksiye düşmez).</summary>
        public static Rect Inset(Rect screenRect, float left, float right, float top, float bottom)
        {
            float xMin = screenRect.xMin + left;
            float yMin = screenRect.yMin + bottom;
            float xMax = Mathf.Max(xMin, screenRect.xMax - right);
            float yMax = Mathf.Max(yMin, screenRect.yMax - top);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        /// <summary>
        /// Saf hesap: kutunun kenarları güvenli alanın kenarlarına otursun diye üst kutuya göre offsetMin/offsetMax
        /// (anchor 0–1 varsayımıyla, üst kutunun yerel birimi). parentScreenRect: üst kutunun ekrandaki yeri (piksel),
        /// parentLocalSize: üst kutunun yerel boyutu (rect.size). Bayrağı kapalı kenarın offset'i 0'dır (üst kutunun kenarı).
        /// Değer eksi olabilir: üst kutu güvenli alandan darsa kutu dışarı genişler.
        /// </summary>
        public static void ComputeOffsets(Rect parentScreenRect, Vector2 parentLocalSize, Rect safeArea, SafeAreaEdges edges,
            out Vector2 offsetMin, out Vector2 offsetMax)
        {
            float unitsPerPixelX = parentScreenRect.width > 0f ? parentLocalSize.x / parentScreenRect.width : 0f;
            float unitsPerPixelY = parentScreenRect.height > 0f ? parentLocalSize.y / parentScreenRect.height : 0f;

            offsetMin = new Vector2(
                Has(edges, SafeAreaEdges.Left) ? (safeArea.xMin - parentScreenRect.xMin) * unitsPerPixelX : 0f,
                Has(edges, SafeAreaEdges.Bottom) ? (safeArea.yMin - parentScreenRect.yMin) * unitsPerPixelY : 0f);
            offsetMax = new Vector2(
                Has(edges, SafeAreaEdges.Right) ? (safeArea.xMax - parentScreenRect.xMax) * unitsPerPixelX : 0f,
                Has(edges, SafeAreaEdges.Top) ? (safeArea.yMax - parentScreenRect.yMax) * unitsPerPixelY : 0f);
        }

        /// <summary>ComputeOffsets sonucunu kutuya yazar; yalnızca bayrağı olan eksenlere dokunur.</summary>
        public static void ApplyOffsets(RectTransform rt, SafeAreaEdges edges, Vector2 offsetMin, Vector2 offsetMax)
        {
            bool horizontal = (edges & SafeAreaEdges.Horizontal) != 0;
            bool vertical = (edges & SafeAreaEdges.Vertical) != 0;
            Vector2 anchorMin = rt.anchorMin;
            Vector2 anchorMax = rt.anchorMax;
            Vector2 min = rt.offsetMin;
            Vector2 max = rt.offsetMax;
            if (horizontal)
            {
                anchorMin.x = 0f;
                anchorMax.x = 1f;
                min.x = offsetMin.x;
                max.x = offsetMax.x;
            }

            if (vertical)
            {
                anchorMin.y = 0f;
                anchorMax.y = 1f;
                min.y = offsetMin.y;
                max.y = offsetMax.y;
            }

            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = min;
            rt.offsetMax = max;
        }

        private static bool Has(SafeAreaEdges edges, SafeAreaEdges edge) => (edges & edge) != 0;

        private void OnEnable()
        {
            _hasState = false;
            Apply();
        }

        private void OnDisable()
        {
            _tracker.Clear();
            _hasState = false;
        }

        // Güvenli alan (döndürme), ekran boyutu ya da üst kutunun ekrandaki yeri/ölçeği değiştiyse yeniden uygulanır.
        private void LateUpdate() => Apply();

        private void Apply()
        {
            if (!isActiveAndEnabled || !(transform.parent is RectTransform parent))
            {
                return;
            }

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return;
            }

            Canvas root = canvas.rootCanvas;
            Camera camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            var state = new State
            {
                Safe = GetSafeArea(root.pixelRect),
                ParentScreen = ScreenRectOf(parent, camera),
                ParentSize = parent.rect.size,
                Edges = edges
            };

            if (_hasState && state.Equals(_lastState))
            {
                return;
            }

            _lastState = state;
            _hasState = true;

            if (_rectTransform == null)
            {
                _rectTransform = (RectTransform)transform;
            }

            _tracker.Clear();
            DrivenTransformProperties driven = DrivenTransformProperties.None;
            if ((edges & SafeAreaEdges.Horizontal) != 0)
            {
                driven |= DrivenTransformProperties.AnchorMinX | DrivenTransformProperties.AnchorMaxX |
                          DrivenTransformProperties.AnchoredPositionX | DrivenTransformProperties.SizeDeltaX;
            }

            if ((edges & SafeAreaEdges.Vertical) != 0)
            {
                driven |= DrivenTransformProperties.AnchorMinY | DrivenTransformProperties.AnchorMaxY |
                          DrivenTransformProperties.AnchoredPositionY | DrivenTransformProperties.SizeDeltaY;
            }

            _tracker.Add(this, _rectTransform, driven);

            ComputeOffsets(state.ParentScreen, state.ParentSize, state.Safe, edges, out Vector2 offsetMin, out Vector2 offsetMax);
            ApplyOffsets(_rectTransform, edges, offsetMin, offsetMax);
        }

        private static readonly Vector3[] Corners = new Vector3[4];

        private static Rect ScreenRectOf(RectTransform rt, Camera camera)
        {
            rt.GetWorldCorners(Corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, Corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, Corners[2]);
            return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x),
                Mathf.Max(min.y, max.y));
        }
    }
}
