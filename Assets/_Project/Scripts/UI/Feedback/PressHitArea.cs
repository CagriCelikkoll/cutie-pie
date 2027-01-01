using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// G43a: çizim yapmayan, yalnızca dokunuş alan görünmez alan. ButtonPressFeedback düğmenin ilk çocuğu olarak düğmenin
    /// kutusuna yayar ve basma efekti düğmeyi küçültürken bunu ters ölçekler; böylece dokunma alanı düğmenin basılmamış
    /// boyunda sabit kalır, yalnızca görsel küçülür (kenara kısa basınca tıklama kaybolmaz).
    /// Dokunuş düğmeye kadar yukarı çıkar (Button ve ScrollRect olayları aynen çalışır). Mesh üretmez (çizim maliyeti yok);
    /// MaskableGraphic olduğu için kaydırma alanının maskesi (RectMask2D / Mask) onu da keser. Yerleşim grupları onu yok sayar.
    /// GraphicRaycaster her Graphic'in CanvasRenderer'ını okur; bu yüzden CanvasRenderer zorunludur. Bu nitelik eklenmeden
    /// önce oluşmuş nesnelerde eksikse OnEnable'da tamamlanır ("Düğme Basma Efektini Kur" menüsü prefab'lara da ekler).
    /// </summary>
    [AddComponentMenu("")]
    [RequireComponent(typeof(CanvasRenderer))]
    public class PressHitArea : MaskableGraphic, ILayoutIgnorer
    {
        public bool ignoreLayout => true;

        protected override void OnEnable()
        {
            // Graphic, CanvasRenderer'ı OnEnable'da kullanmaya başlar; eksikse önce eklenir.
            if (GetComponent<CanvasRenderer>() == null)
            {
                gameObject.AddComponent<CanvasRenderer>();
            }

            base.OnEnable();
        }

        protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();
    }
}
