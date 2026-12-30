using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// G43 tekrar kullanılabilir konfeti patlaması (uGUI). Herhangi bir Canvas'ın içine tam ekran bir katman olarak konur;
    /// Play ile verilen noktadan yukarı ve yanlara parçalar fırlar, yerçekimiyle döne döne düşer, ömrünün sonunda solar.
    /// Renk, şekil, adet ve hareket UIFeedbackSettings'ten gelir. Parçalar kapalı şablondan üretilip havuzda tutulur
    /// (UIFeedbackSettings.confettiMaxPieces sınırı); Prewarm ile patlamadan önce hazırlanabilir. Animasyon gerçek zamanlıdır
    /// (Time.timeScale 0 iken de oynar).
    /// Parçalar tıklama almaz. Katman kapanınca (OnDisable) ya da Clear ile tüm parçalar hemen toplanır.
    /// Kullananlar: RoundEndPanel (3 yıldız / yeni rekor). İleride Tarif Defteri (yeni tarif) aynı bileşeni kullanır.
    /// ParticleSystem kullanılmaz: ekran üstü (Overlay) Canvas'ta UI'nin üstünde çizilmez.
    /// </summary>
    public class ConfettiBurst : MonoBehaviour
    {
        // Takılan bir karede (ör. sahne yüklemesi) parçalar ekrandan fırlamasın diye tek adımın en uzun süresi (teknik sınır).
        private const float MaxStep = 1f / 20f;

        [SerializeField] private UIFeedbackSettings settings;

        [Tooltip("Parçaların çizildiği tam ekran katman; boşsa bu nesne.")]
        [SerializeField] private RectTransform layer;

        [Tooltip("Kapalı şablon parça (Image); ayarlarda şekil yoksa onun sprite'ı kullanılır.")]
        [SerializeField] private Image pieceTemplate;

        private sealed class Piece
        {
            public Image Image;
            public RectTransform Rect;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Rotation;
            public float Spin;
            public float Age;
            public float Lifetime;
            public float SwayPhase;
            public Color Color;
        }

        private readonly List<Piece> active = new List<Piece>();
        private readonly Stack<Piece> pool = new Stack<Piece>();
        private int createdCount;

        /// <summary>Adet ve hareket ayarları (kullanan, ne kadar parça isteyeceğini buradan okur).</summary>
        public UIFeedbackSettings Settings => settings;

        /// <summary>Ekranda parça var mı?</summary>
        public bool IsPlaying => active.Count > 0;

        /// <summary>Ekrandaki parça sayısı (test ve önizleme için).</summary>
        public int ActiveCount => active.Count;

        private RectTransform Layer => layer != null ? layer : (RectTransform)transform;

        private void Awake()
        {
            if (pieceTemplate != null)
            {
                pieceTemplate.gameObject.SetActive(false);
            }
        }

        private void OnDisable() => Clear();

        /// <summary>origin'in merkezinden count parça fırlatır (origin başka bir Canvas'ta olabilir; dünya konumu kullanılır).</summary>
        public void Play(RectTransform origin, int count)
        {
            if (origin == null)
            {
                Play(Vector2.zero, count);
                return;
            }

            Play((Vector2)Layer.InverseTransformPoint(origin.position), count);
        }

        /// <summary>
        /// Katmanın yerel koordinatında (merkez 0,0) verilen noktadan count parça fırlatır. Bileşen kapalıysa, ayar ya da şablon
        /// eksikse hiçbir şey olmaz. Havuz sınırı doluysa sığmayan parçalar atlanır.
        /// </summary>
        public void Play(Vector2 localPosition, int count)
        {
            if (!isActiveAndEnabled || settings == null || pieceTemplate == null || count <= 0)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                Piece piece = Rent();
                if (piece == null)
                {
                    break;
                }

                Launch(piece, localPosition);
                active.Add(piece);
            }
        }

        /// <summary>
        /// Havuzda en az count kapalı parça olacak kadar parça üretir (havuz sınırı confettiMaxPieces aşılmaz). Patlamadan
        /// önce, ör. panel açılırken çağrılır: patlama anında Instantiate olmaz, eski telefonda ilk patlama takılmaz.
        /// Bileşen kapalıyken de çalışır.
        /// </summary>
        public void Prewarm(int count)
        {
            if (settings == null || pieceTemplate == null)
            {
                return;
            }

            while (pool.Count < count && createdCount < settings.confettiMaxPieces)
            {
                pool.Push(CreatePiece());
            }
        }

        /// <summary>Tüm parçaları hemen gizleyip havuza döndürür.</summary>
        public void Clear()
        {
            foreach (Piece piece in active)
            {
                Return(piece);
            }

            active.Clear();
        }

        private void Update()
        {
            if (active.Count == 0 || settings == null)
            {
                return;
            }

            float deltaTime = Mathf.Min(Time.unscaledDeltaTime, MaxStep);
            Vector2 sway = settings.confettiSway;

            // Sondan başa: biten parça listeden çıkarılırken sıra kaymasın.
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Piece piece = active[i];
                piece.Age += deltaTime;
                if (piece.Age >= piece.Lifetime)
                {
                    Return(piece);
                    active.RemoveAt(i);
                    continue;
                }

                piece.Velocity = FeedbackMath.StepVelocity(piece.Velocity, settings.confettiGravity, settings.confettiDrag, deltaTime);

                // Yaprak gibi sağa sola süzülme hızın üstüne eklenir (hızı kalıcı değiştirmez).
                float swayVelocity = sway.x * Mathf.Sin((piece.Age * sway.y + piece.SwayPhase) * 2f * Mathf.PI);
                piece.Position += (piece.Velocity + new Vector2(swayVelocity, 0f)) * deltaTime;
                piece.Rotation += piece.Spin * deltaTime;

                piece.Rect.anchoredPosition = piece.Position;
                piece.Rect.localRotation = Quaternion.Euler(0f, 0f, piece.Rotation);

                Color color = piece.Color;
                color.a *= FeedbackMath.FadeAlpha(piece.Age, piece.Lifetime, settings.confettiFadeDuration);
                piece.Image.color = color;
            }
        }

        private void Launch(Piece piece, Vector2 localPosition)
        {
            float angle = Random.Range(-settings.confettiSpreadAngle, settings.confettiSpreadAngle);
            float speed = RandomIn(settings.confettiSpeedRange);
            float size = RandomIn(settings.confettiSizeRange);
            float aspect = RandomIn(settings.confettiAspectRange);

            piece.Position = localPosition;
            piece.Velocity = FeedbackMath.LaunchVelocity(angle, speed);
            piece.Rotation = Random.Range(0f, 360f);
            piece.Spin = Random.Range(-settings.confettiMaxSpin, settings.confettiMaxSpin);
            piece.Age = 0f;
            piece.Lifetime = Mathf.Max(MaxStep, RandomIn(settings.confettiLifetimeRange));
            piece.SwayPhase = Random.value;
            piece.Color = PickColor();

            piece.Image.sprite = PickSprite();
            piece.Image.color = piece.Color;
            piece.Rect.sizeDelta = new Vector2(size, size * aspect);
            piece.Rect.anchoredPosition = piece.Position;
            piece.Rect.localRotation = Quaternion.Euler(0f, 0f, piece.Rotation);
            piece.Rect.SetAsLastSibling();
            piece.Image.gameObject.SetActive(true);
        }

        private Piece Rent()
        {
            if (pool.Count > 0)
            {
                return pool.Pop();
            }

            return createdCount < settings.confettiMaxPieces ? CreatePiece() : null;
        }

        // Kapalı şablondan yeni (kapalı) bir parça üretir.
        private Piece CreatePiece()
        {
            Image image = Instantiate(pieceTemplate, Layer, false);
            image.gameObject.SetActive(false);
            image.name = "ConfettiPiece";
            image.raycastTarget = false;
            image.type = Image.Type.Simple;

            // Konum katmanın merkezine göre verilir.
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            createdCount++;
            return new Piece { Image = image, Rect = rect };
        }

        private void Return(Piece piece)
        {
            if (piece.Image != null)
            {
                piece.Image.gameObject.SetActive(false);
                pool.Push(piece);
            }
        }

        private Color PickColor()
        {
            List<Color> colors = settings.confettiColors;
            return colors != null && colors.Count > 0 ? colors[Random.Range(0, colors.Count)] : pieceTemplate.color;
        }

        private Sprite PickSprite()
        {
            List<Sprite> sprites = settings.confettiSprites;
            if (sprites != null && sprites.Count > 0)
            {
                Sprite sprite = sprites[Random.Range(0, sprites.Count)];
                if (sprite != null)
                {
                    return sprite;
                }
            }

            return pieceTemplate.sprite;
        }

        private static float RandomIn(Vector2 range) => Random.Range(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y));
    }
}
