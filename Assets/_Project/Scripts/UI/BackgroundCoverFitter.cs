using UnityEngine;
using UnityEngine.EventSystems;

namespace CutiePie.UI
{
    /// <summary>
    /// Tam ekran arka planı oranını bozmadan ekranı kaplayacak şekilde ölçekler ("Envelope Parent" gibi), ama tasarımdaki bir
    /// odak noktasını (ör. tezgâhın üst kenarı) yanındaki DesignAreaFitter içeriğiyle hizalı tutar: düz Envelope'da içerik
    /// "sığdır", zemin "kapla" ölçeği aldığı için 16:9 dışındaki ekranlarda içerik zemindeki çizgiden kayar.
    /// Hizalama yüzünden bir kenar açıkta kalacaksa zemin o kadar daha büyütülür.
    /// Anchor, pivot, konum, boyut ve ölçek bu bileşen tarafından sürülür. Editörde de çalışır.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class BackgroundCoverFitter : UIBehaviour
    {
        private const DrivenTransformProperties DrivenProperties =
            DrivenTransformProperties.Anchors | DrivenTransformProperties.Pivot | DrivenTransformProperties.AnchoredPosition |
            DrivenTransformProperties.SizeDelta | DrivenTransformProperties.Scale;

        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        [Tooltip("Tasarım alanının referans boyutu (içerikteki DesignAreaFitter ile aynı).")]
        [SerializeField] private Vector2 designSize = new Vector2(1920f, 1080f);

        [Tooltip("İçerikle hizalı kalacak nokta (tasarım merkezine göre, y yukarı). Sıfır: ekranın ortası.")]
        [SerializeField] private Vector2 focus;

        private DrivenRectTransformTracker tracker;
        private Vector2 lastParentSize = new Vector2(-1f, -1f);
        private bool applying;

        protected override void OnEnable()
        {
            base.OnEnable();
            Apply();
        }

        protected override void OnDisable()
        {
            tracker.Clear();
            lastParentSize = new Vector2(-1f, -1f);
            base.OnDisable();
        }

        protected override void OnTransformParentChanged() => Apply();

        protected override void OnCanvasHierarchyChanged() => Apply();

        private void LateUpdate()
        {
            RectTransform parent = transform.parent as RectTransform;
            if (parent != null && parent.rect.size != lastParentSize)
            {
                Apply();
            }
        }

#if UNITY_EDITOR
        // OnValidate içinde RectTransform değiştirmek uyarı verir; bir sonraki LateUpdate uygular.
        protected override void OnValidate()
        {
            base.OnValidate();
            lastParentSize = new Vector2(-1f, -1f);
        }
#endif

        private void Apply()
        {
            RectTransform parent = transform.parent as RectTransform;
            if (applying || !isActiveAndEnabled || parent == null)
            {
                return;
            }

            Vector2 size = parent.rect.size;
            lastParentSize = size;

            // Üst kutu henüz boyutlanmadıysa (prefab düzenleme, 0 boyutlu Canvas) yerleşim korunur.
            if (size.x <= 0f || size.y <= 0f || designSize.x <= 0f || designSize.y <= 0f)
            {
                return;
            }

            applying = true;
            try
            {
                var tf = (RectTransform)transform;
                tracker.Clear();
                tracker.Add(this, tf, DrivenProperties);

                float contentScale = Mathf.Min(size.x / designSize.x, size.y / designSize.y);
                Vector2 target = focus * contentScale;
                float scale = Mathf.Max(CoverScale(size.x, designSize.x, focus.x, target.x),
                    CoverScale(size.y, designSize.y, focus.y, target.y));

                tf.anchorMin = tf.anchorMax = tf.pivot = Center;
                tf.sizeDelta = designSize;
                tf.anchoredPosition = target - focus * scale;
                tf.localScale = new Vector3(scale, scale, 1f);
            }
            finally
            {
                applying = false;
            }
        }

        // Odak target'a oturunca iki kenarın da ekran kenarına ulaşması için gereken en küçük ölçek.
        private static float CoverScale(float parent, float design, float focusValue, float target)
        {
            float positive = (parent * 0.5f - target) / Mathf.Max(1f, design * 0.5f - focusValue);
            float negative = (parent * 0.5f + target) / Mathf.Max(1f, design * 0.5f + focusValue);
            return Mathf.Max(positive, negative);
        }
    }
}
