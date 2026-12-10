using CutiePie.Core.Shop;
using NUnit.Framework;
using UnityEngine;

namespace CutiePie.Core.Editor.Tests
{
    /// <summary>
    /// SafeArea'nın saf hesabı (ComputeOffsets / ApplyOffsets / Inset), taklit kancası ve rozetin gölge payı hesabı.
    /// Ekran 2400x1080 (20:9) ve 1920x1080 (16:9) piksel; üst kutu yerel birimleri Canvas birimidir.
    /// </summary>
    public class SafeAreaTests
    {
        private static readonly Rect Wide = new Rect(0f, 0f, 2400f, 1080f);
        private const float Notch = 100f;
        private const float Eps = 0.001f;

        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            SafeArea.StopSimulating();
            if (_go != null)
            {
                Object.DestroyImmediate(_go);
            }
        }

        [Test]
        public void FullScreen_NoOffsets()
        {
            SafeArea.ComputeOffsets(Wide, new Vector2(2147f, 966f), Wide, SafeAreaEdges.All, out Vector2 min, out Vector2 max);
            Assert.AreEqual(Vector2.zero, min);
            Assert.AreEqual(Vector2.zero, max);
        }

        [Test]
        public void LeftNotch_ShiftsOnlyLeftEdge_InCanvasUnits()
        {
            // Canvas 2400 px'i 2000 birimle çiziyor: 100 px = 83.33 birim.
            Rect safe = SafeArea.Inset(Wide, Notch, 0f, 0f, 0f);
            SafeArea.ComputeOffsets(Wide, new Vector2(2000f, 900f), safe, SafeAreaEdges.Horizontal, out Vector2 min, out Vector2 max);
            Assert.AreEqual(Notch * 2000f / 2400f, min.x, Eps);
            Assert.AreEqual(0f, max.x, Eps);
            Assert.AreEqual(0f, min.y, Eps);
            Assert.AreEqual(0f, max.y, Eps);
        }

        [Test]
        public void RightNotch_ShiftsOnlyRightEdge()
        {
            Rect safe = SafeArea.Inset(Wide, 0f, Notch, 0f, 0f);
            SafeArea.ComputeOffsets(Wide, Wide.size, safe, SafeAreaEdges.Horizontal, out Vector2 min, out Vector2 max);
            Assert.AreEqual(0f, min.x, Eps);
            Assert.AreEqual(-Notch, max.x, Eps);
        }

        // Landscape Left → Right: çentik diğer kenara geçer; yeniden uygulanınca kutu aynalanır ve eski kenar serbest kalır.
        [Test]
        public void Rotation_LeftToRight_MirrorsAndUpdatesRect()
        {
            RectTransform rt = CreateRect();
            RectTransform parent = (RectTransform)rt.parent;
            parent.sizeDelta = Wide.size;

            SafeArea.ComputeOffsets(Wide, Wide.size, SafeArea.Inset(Wide, Notch, 0f, 0f, 0f), SafeAreaEdges.Horizontal,
                out Vector2 min, out Vector2 max);
            SafeArea.ApplyOffsets(rt, SafeAreaEdges.Horizontal, min, max);
            Assert.AreEqual(Notch, rt.offsetMin.x, Eps);
            Assert.AreEqual(0f, rt.offsetMax.x, Eps);
            Assert.AreEqual(Wide.width - Notch, rt.rect.width, Eps);

            SafeArea.ComputeOffsets(Wide, Wide.size, SafeArea.Inset(Wide, 0f, Notch, 0f, 0f), SafeAreaEdges.Horizontal,
                out min, out max);
            SafeArea.ApplyOffsets(rt, SafeAreaEdges.Horizontal, min, max);
            Assert.AreEqual(0f, rt.offsetMin.x, Eps);
            Assert.AreEqual(-Notch, rt.offsetMax.x, Eps);
            Assert.AreEqual(Wide.width - Notch, rt.rect.width, Eps);
        }

        // Shop 20:9: üst bar 1920 birimlik tasarım alanının içinde (ekranda ortada 1920 px); güvenli alan tüm ekran →
        // kutu iki yana 240 birim dışarı genişler. Sol çentikte sol kenar çentiğin bittiği yere gelir.
        [Test]
        public void NarrowScaledParent_ExpandsToSafeEdges()
        {
            var parentScreen = new Rect(240f, 0f, 1920f, 1080f);
            var designSize = new Vector2(1920f, 1080f);

            SafeArea.ComputeOffsets(parentScreen, designSize, Wide, SafeAreaEdges.Horizontal, out Vector2 min, out Vector2 max);
            Assert.AreEqual(-240f, min.x, Eps);
            Assert.AreEqual(240f, max.x, Eps);

            SafeArea.ComputeOffsets(parentScreen, designSize, SafeArea.Inset(Wide, Notch, 0f, 0f, 0f), SafeAreaEdges.Horizontal,
                out min, out max);
            Assert.AreEqual(Notch - 240f, min.x, Eps);
            Assert.AreEqual(240f, max.x, Eps);
        }

        // Bayrağı olmayan eksene dokunulmaz (Shop üst barının dikey yerleşimi korunur).
        [Test]
        public void ApplyOffsets_LeavesUnflaggedAxis()
        {
            RectTransform rt = CreateRect();
            rt.anchorMin = new Vector2(0.2f, 0.88f);
            rt.anchorMax = new Vector2(0.4f, 1f);
            rt.offsetMin = new Vector2(5f, 6f);
            rt.offsetMax = new Vector2(-7f, -8f);

            SafeArea.ApplyOffsets(rt, SafeAreaEdges.Horizontal, new Vector2(10f, 99f), new Vector2(-20f, 99f));
            Assert.AreEqual(new Vector2(0f, 0.88f), rt.anchorMin);
            Assert.AreEqual(new Vector2(1f, 1f), rt.anchorMax);
            Assert.AreEqual(10f, rt.offsetMin.x, Eps);
            Assert.AreEqual(-20f, rt.offsetMax.x, Eps);
            Assert.AreEqual(6f, rt.offsetMin.y, Eps);
            Assert.AreEqual(-8f, rt.offsetMax.y, Eps);
        }

        [Test]
        public void Simulation_InsetsGivenScreenRect_AndStops()
        {
            SafeArea.SimulateInsets(Notch, 0f);
            Assert.IsTrue(SafeArea.IsSimulating);
            Assert.AreEqual(new Rect(Notch, 0f, Wide.width - Notch, Wide.height), SafeArea.GetSafeArea(Wide));

            SafeArea.SimulateInsets(0f, Notch, 10f, 20f);
            Assert.AreEqual(Rect.MinMaxRect(0f, 20f, Wide.width - Notch, Wide.height - 10f), SafeArea.GetSafeArea(Wide));

            SafeArea.StopSimulating();
            Assert.IsFalse(SafeArea.IsSimulating);
            Assert.AreEqual(SafeArea.MapToRect(Screen.safeArea, new Vector2(Screen.width, Screen.height), Wide),
                SafeArea.GetSafeArea(Wide));
        }

        // Gerçek güvenli alan Canvas'ın piksel alanına oranıyla taşınır (ör. 1280x720 ekran, 2400x1080 RenderTexture).
        [Test]
        public void MapToRect_ScalesScreenSafeAreaToCanvasRect()
        {
            var screenSafe = new Rect(64f, 0f, 1216f, 720f); // 1280x720'de 64 px sol çentik
            Rect mapped = SafeArea.MapToRect(screenSafe, new Vector2(1280f, 720f), Wide);
            Assert.AreEqual(120f, mapped.xMin, Eps);
            Assert.AreEqual(2400f, mapped.xMax, Eps);
            Assert.AreEqual(0f, mapped.yMin, Eps);
            Assert.AreEqual(1080f, mapped.yMax, Eps);

            // Aynı boyutta (cihazda Overlay Canvas) değer aynen döner.
            Assert.AreEqual(screenSafe, SafeArea.MapToRect(screenSafe, new Vector2(1280f, 720f), new Rect(0f, 0f, 1280f, 720f)));
        }

        // rozet_yesil: kenarlar sol/sağ 70, alt 110, üst 70 (40 px gölge); 54 birimlik hapta gölge ≈ 12 birim.
        [Test]
        public void BadgeFaceShadow_FromSpriteBorders()
        {
            Assert.AreEqual(12f, CountBadge.FaceShadowHeight(new Vector4(70f, 110f, 70f, 70f), 54f), 0.05f);
            Assert.AreEqual(0f, CountBadge.FaceShadowHeight(new Vector4(32f, 32f, 32f, 32f), 54f), Eps);
            Assert.AreEqual(0f, CountBadge.FaceShadowHeight(Vector4.zero, 54f), Eps);
        }

        private RectTransform CreateRect()
        {
            _go = new GameObject("Parent", typeof(RectTransform));
            var child = new GameObject("Child", typeof(RectTransform));
            child.transform.SetParent(_go.transform, false);
            return (RectTransform)child.transform;
        }
    }
}
