using System;
using System.Collections.Generic;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Tezgâhın karıştırma kasesi (G23).
    /// Adım 1: malzemelerin bırakma alanıdır (ContainsScreenPoint). Malzeme düşünce kasede küçük simgesi belirir, hamur seviyesi
    /// yükselir, hamur kısa süre malzemenin rengine kayar ve kase hafifçe zıplar. Üstte "Kase · 3 / 6" yazar.
    /// Adım 2: BeginMixing'den sonra kasenin üstünde parmakla daire çizilir. Kase merkezine göre açı değişimi biriktirilir;
    /// yön serbesttir. Sağa sola düz karıştırma da sayılır: alınan yol açıya çevrilir, açı ve yoldan büyük olan eklenir.
    /// minMixStep'ten küçük (titreyen parmak) ve tek olayda çok büyük (sıçrayan) hareketler sayılmaz.
    /// Biriken açı mixTurns x 360°'ye ulaşınca MixCompleted yayınlanır. İlerleme halkası dolar, hamur rengi koyulaşır,
    /// kasedeki malzeme simgeleri karıştıkça kaybolur, kaşık parmağı izler.
    /// Animasyonlar gerçek zamanla akar (Time.unscaledDeltaTime).
    /// G30: malzemenin CounterSettings.bowlLayers'ta çizimi varsa simge yerine kasenin içinde o çizim (kase_ici_*) düşerek belirir;
    /// katmanlar kase_arka ile kase_on arasındadır ve listedeki sırayla çizilir. Karıştırma başlayınca hamur açılır, katmanlar
    /// ilk layerFadeTurns turda solarak hamura dönüşür. Çizimi olmayan malzeme eski simge davranışını kullanır.
    /// </summary>
    /// <remarks>
    /// Adım 3 (G24): karıştırma bittikten sonra kase sürüklenebilir (kalıba dökmek için) ve dokunulabilir.
    /// Bu sürükleme/dokunma olaylarını kendisi işlemez, PourDrag* / Tapped ile CounterPanel'e bildirir.
    /// Dökme animasyonu SetPour ile sürülür.
    /// </remarks>
    public class MixingBowl : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private const string KeyCount = "kitchen.counter.bowl";
        private const float FullTurnDegrees = 360f;

        [SerializeField] private CounterSettings settings;

        [Tooltip("Bırakma ve karıştırma alanı (kasenin kendisi); merkez bunun ortasıdır.")]
        [SerializeField] private RectTransform dropArea;

        [Tooltip("Zıplama animasyonunun uygulandığı görsel grup (kase + hamur + simgeler).")]
        [SerializeField] private RectTransform visual;

        [SerializeField] private Image batter;

        [Tooltip("Kaseye düşen malzeme simgelerinin eklendiği kutu.")]
        [SerializeField] private RectTransform slotContainer;

        [Tooltip("Kapalı şablon simge (malzeme başına bir kopya).")]
        [SerializeField] private Image slotTemplate;

        [Tooltip("Kase içi katmanlarının (kase_ici_*) eklendiği kutu; kase_arka ile kase_on arasında, kase_arka ile aynı yer ve boyutta.")]
        [SerializeField] private RectTransform layerContainer;

        [Tooltip("Radyal dolan ilerleme halkası (Image.Type.Filled).")]
        [SerializeField] private Image progressRing;

        [SerializeField] private GameObject progressTrack;
        [SerializeField] private RectTransform spoon;

        [Tooltip("Malzeme kasenin üstündeyken görünen parıltı.")]
        [SerializeField] private Image hoverGlow;

        [SerializeField] private LocalizedText countText;

        [Tooltip("Kaseye düşen simgelerin kase merkezine göre konumları (sırayla kullanılır).")]
        [SerializeField] private Vector2[] slotPositions =
        {
            new Vector2(-70f, 20f), new Vector2(60f, 40f), new Vector2(0f, -40f),
            new Vector2(-40f, 70f), new Vector2(80f, -30f), new Vector2(-90f, -40f),
            new Vector2(20f, 80f), new Vector2(40f, -80f)
        };

        /// <summary>Karıştırma ilerlemesi değişti (0–1).</summary>
        public event Action<float> MixProgressChanged;

        /// <summary>Karıştırma %100 oldu.</summary>
        public event Action MixCompleted;

        /// <summary>Karıştırma bittikten sonra kase sürüklenmeye başladı / sürükleniyor / bırakıldı (adım 3: kalıba dökme).</summary>
        public event Action<PointerEventData> PourDragStarted;

        public event Action<PointerEventData> PourDragMoved;
        public event Action<PointerEventData> PourDragEnded;

        /// <summary>Karıştırma bittikten sonra kaseye dokunuldu (sürüklemeden).</summary>
        public event Action Tapped;

        private bool pourDragging;

        private readonly List<Image> slots = new List<Image>();

        // Kase içi katmanları; liste, çizim sırasına (bowlLayers indeksi) göre sıralı tutulur.
        private readonly List<BowlLayer> layers = new List<BowlLayer>();

        // 1. adımda simgeyle gösterilen (çizimi olmayan) malzeme var mı; varsa hamur eski davranışla görünür.
        private bool hasIconIngredient;
        private int total;
        private int count;
        private int mixTurns = 1;
        private Color startColor = Color.white;
        private Color readyColor = Color.white;
        private Color flashColor = Color.white;
        private float flashTime;
        private float popTime;
        private float accumulatedDegrees;

        // Son sayılan parmak yeri (kase merkezine göre); parmak buradan minMixStep uzaklaşınca hareket eklenir.
        private Vector2 mixAnchor;
        private bool hasMixAnchor;

        public bool IsMixing { get; private set; }

        public bool IsMixed { get; private set; }

        /// <summary>Karıştırma ilerlemesi (0–1).</summary>
        public float MixProgress => mixTurns > 0 ? Mathf.Clamp01(accumulatedDegrees / (mixTurns * FullTurnDegrees)) : 1f;

        private void Awake()
        {
            if (slotTemplate != null)
            {
                slotTemplate.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (settings == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (flashTime > 0f)
            {
                flashTime = Mathf.Max(0f, flashTime - dt);
                ApplyBatterColor();
            }

            if (popTime > 0f && visual != null)
            {
                popTime = Mathf.Max(0f, popTime - dt);

                // 0 → tepe → 0: yarım sinüs.
                float t = 1f - popTime / settings.dropPopDuration;
                float scale = 1f + (settings.dropPopScale - 1f) * Mathf.Sin(t * Mathf.PI);
                visual.localScale = new Vector3(scale, scale, 1f);
            }

            foreach (BowlLayer layer in layers)
            {
                if (layer.Age < settings.layerDropDuration)
                {
                    layer.Age = Mathf.Min(settings.layerDropDuration, layer.Age + dt);
                    ApplyLayer(layer);
                }
            }
        }

        // ------------------------------------------------------------------ Kurulum

        /// <summary>Yeni tarif için kaseyi boşaltır.</summary>
        public void ResetBowl(int ingredientCount, int turns, Color batterStart, Color batterReady)
        {
            total = Mathf.Max(0, ingredientCount);
            count = 0;
            mixTurns = Mathf.Max(1, turns);
            startColor = batterStart;
            readyColor = batterReady;
            flashTime = 0f;
            popTime = 0f;
            accumulatedDegrees = 0f;
            hasMixAnchor = false;
            IsMixing = false;
            IsMixed = false;
            pourDragging = false;

            foreach (Image slot in slots)
            {
                if (slot != null)
                {
                    Destroy(slot.gameObject);
                }
            }

            slots.Clear();

            foreach (BowlLayer layer in layers)
            {
                if (layer.Image != null)
                {
                    Destroy(layer.Image.gameObject);
                }
            }

            layers.Clear();
            hasIconIngredient = false;

            if (visual != null)
            {
                visual.localScale = Vector3.one;
                visual.localRotation = Quaternion.identity;
            }

            KitchenUIUtil.SetActive(batter, false);
            KitchenUIUtil.SetActive(progressRing, false);
            KitchenUIUtil.SetActive(progressTrack, false);
            KitchenUIUtil.SetActive(spoon, false);
            SetHover(false);
            ApplyBatterColor();
            UpdateCountText();
        }

        // ------------------------------------------------------------------ Adım 1: malzemeler

        /// <summary>Ekran noktası kasenin üstünde mi (Overlay Canvas'ta camera null).</summary>
        public bool ContainsScreenPoint(Vector2 screenPoint, Camera eventCamera) =>
            dropArea != null && RectTransformUtility.RectangleContainsScreenPoint(dropArea, screenPoint, eventCamera);

        public void SetHover(bool hover)
        {
            if (hoverGlow != null)
            {
                hoverGlow.enabled = hover;
                if (hover && settings != null)
                {
                    hoverGlow.color = settings.bowlHoverColor;
                }
            }
        }

        /// <summary>
        /// Malzeme kaseye düştü: kase içi katmanı (çizimi varsa) ya da simge, hamur seviyesi, renk kayması ve zıplama.
        /// </summary>
        public void AddIngredient(IngredientData ingredient, Sprite iconSprite, Color iconColor, Image.Type iconType)
        {
            count++;
            SetHover(false);

            int order = FindLayerOrder(ingredient);
            if (order >= 0 && layerContainer != null)
            {
                AddLayer(ingredient, order);
            }
            else
            {
                // Eski davranış: kasenin kenarında simge ve hamur.
                hasIconIngredient = true;
                AddIconSlot(ingredient, iconSprite, iconColor, iconType);
            }

            // Bütün malzemeler katmanla görünüyorsa hamur karıştırmaya kadar gizli kalır.
            KitchenUIUtil.SetActive(batter, hasIconIngredient);
            if (batter != null && settings != null)
            {
                float level = total > 1 ? (count - 1f) / (total - 1f) : 1f;
                float scale = Mathf.Lerp(settings.batterMinScale, settings.batterMaxScale, level);
                batter.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }

            if (settings != null)
            {
                // Hamur kısa süre malzemenin rengini alır (Core IngredientData.color; yer tutucu ikonun rengi de budur).
                flashColor = ingredient != null ? ingredient.color : startColor;
                flashTime = settings.dropFlashDuration;
                popTime = settings.dropPopDuration;
            }

            ApplyBatterColor();
            UpdateCountText();
        }

        // Kasenin kenarına malzemenin küçük simgesini ekler (çizimi olmayan malzeme).
        private void AddIconSlot(IngredientData ingredient, Sprite iconSprite, Color iconColor, Image.Type iconType)
        {
            if (slotTemplate != null && slotContainer != null)
            {
                Image slot = Instantiate(slotTemplate, slotContainer, false);
                slot.name = ingredient != null ? $"Slot_{ingredient.id}" : "Slot";
                slot.sprite = iconSprite;
                slot.type = iconType;
                slot.preserveAspect = iconType == Image.Type.Simple;
                slot.color = new Color(iconColor.r, iconColor.g, iconColor.b, 1f);
                Vector2 position =
                    slotPositions != null && slotPositions.Length > 0 ? slotPositions[slots.Count % slotPositions.Length] : Vector2.zero;
                ((RectTransform)slot.transform).anchoredPosition =
                    settings != null ? Vector2.Scale(position, settings.slotPositionScale) : position;
                slot.gameObject.SetActive(true);
                slots.Add(slot);
            }
        }

        // ------------------------------------------------------------------ Adım 2: karıştırma

        public void BeginMixing()
        {
            IsMixing = true;
            IsMixed = false;
            accumulatedDegrees = 0f;
            hasMixAnchor = false;
            KitchenUIUtil.SetActive(progressTrack, true);
            KitchenUIUtil.SetActive(progressRing, true);
            KitchenUIUtil.SetActive(spoon, true);
            if (spoon != null)
            {
                spoon.anchoredPosition = SpoonPosition(Vector2.zero);
            }

            // Hamur tam seviyede katmanların altında açılır; katmanlar karıştırdıkça solup onu gösterir.
            KitchenUIUtil.SetActive(batter, true);
            if (batter != null && settings != null)
            {
                float scale = settings.batterMaxScale;
                batter.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }

            ApplyMixProgress();
        }

        /// <summary>Karıştırmayı hemen bitirir (test aracı).</summary>
        public void CompleteMixing()
        {
            if (!IsMixing)
            {
                return;
            }

            accumulatedDegrees = mixTurns * FullTurnDegrees;
            ApplyMixProgress();
            FinishMixing();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            hasMixAnchor = false;
            if (IsMixing)
            {
                TrackPointer(eventData);
            }
            else if (IsMixed)
            {
                pourDragging = true;
                PourDragStarted?.Invoke(eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (IsMixing)
            {
                TrackPointer(eventData);
            }
            else if (pourDragging)
            {
                PourDragMoved?.Invoke(eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            hasMixAnchor = false;
            if (pourDragging)
            {
                pourDragging = false;
                PourDragEnded?.Invoke(eventData);
            }
        }

        // Sürükleme başlayınca uGUI tıklamayı iptal eder; bu yalnızca gerçek dokunmada gelir.
        public void OnPointerClick(PointerEventData eventData)
        {
            if (IsMixed && !pourDragging)
            {
                Tapped?.Invoke();
            }
        }

        // ------------------------------------------------------------------ Adım 3: kalıba dökme

        /// <summary>Dökme başlıyor: karıştırma halkası gizlenir.</summary>
        public void BeginPour()
        {
            KitchenUIUtil.SetActive(progressRing, false);
            KitchenUIUtil.SetActive(progressTrack, false);
            KitchenUIUtil.SetActive(spoon, false);
            SetHover(false);
        }

        /// <summary>
        /// Dökme animasyonu (0–1): kase tepeye kadar eğilip geri döner, hamur azalır; 1'de hamur kaybolur.
        /// </summary>
        public void SetPour(float progress, float tiltDegrees)
        {
            progress = Mathf.Clamp01(progress);
            if (visual != null)
            {
                visual.localRotation = Quaternion.Euler(0f, 0f, -tiltDegrees * Mathf.Sin(progress * Mathf.PI));
            }

            if (batter != null && settings != null)
            {
                float scale = settings.batterMaxScale * (1f - progress);
                batter.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }

            KitchenUIUtil.SetActive(batter, progress < 1f);
        }

        /// <summary>Kasedeki hamurun şu anki rengi (kalıba dökülen hamur da bu renkte görünür).</summary>
        public Color BatterColor => batter != null ? batter.color : readyColor;

        /// <summary>Kasenin görsel grubu (sürüklerken kopyalanır).</summary>
        public RectTransform Visual => visual;

        // Kase yandan göründüğü için parmağın dairesi, kase ağzındaki yassı elipse indirgenir (G26).
        private Vector2 SpoonPosition(Vector2 offset)
        {
            if (settings == null)
            {
                return offset;
            }

            Vector2 clamped = Vector2.ClampMagnitude(offset, settings.spoonMaxRadius);
            return settings.spoonCenter + Vector2.Scale(clamped, settings.spoonMotionScale);
        }

        private void TrackPointer(PointerEventData eventData)
        {
            if (dropArea == null || settings == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(dropArea, eventData.position,
                    eventData.pressEventCamera, out Vector2 local))
            {
                return;
            }

            Vector2 offset = local - dropArea.rect.center;
            if (spoon != null)
            {
                spoon.anchoredPosition = SpoonPosition(offset);
            }

            if (!hasMixAnchor)
            {
                mixAnchor = offset;
                hasMixAnchor = true;
                return;
            }

            float distance = Vector2.Distance(mixAnchor, offset);
            if (distance < settings.minMixStep)
            {
                return;
            }

            float degrees = MixDegrees(mixAnchor, offset, distance);
            mixAnchor = offset;
            if (degrees <= 0f)
            {
                return;
            }

            accumulatedDegrees += degrees;
            ApplyMixProgress();
            if (MixProgress >= 1f)
            {
                FinishMixing();
            }
        }

        // Hareketin karıştırma payı (derece): merkezin etrafındaki açı ile alınan yolun karşılığından büyük olan.
        // Sıçrama sayılmaz; merkeze çok yakınken açı anlamsızdır, yalnızca yol sayılır.
        private float MixDegrees(Vector2 from, Vector2 to, float distance)
        {
            if (distance > settings.maxMixStepDistance)
            {
                return 0f;
            }

            float linear = distance / Mathf.Max(1f, settings.mixLinearRadius) * Mathf.Rad2Deg;
            if (from.magnitude < settings.minMixRadius || to.magnitude < settings.minMixRadius)
            {
                return linear;
            }

            float angle = Vector2.Angle(from, to);
            return angle <= settings.maxMixStepDegrees ? Mathf.Max(angle, linear) : linear;
        }

        private void FinishMixing()
        {
            IsMixing = false;
            IsMixed = true;
            hasMixAnchor = false;
            KitchenUIUtil.SetActive(progressRing, false);
            KitchenUIUtil.SetActive(progressTrack, false);
            KitchenUIUtil.SetActive(spoon, false);
            MixCompleted?.Invoke();
        }

        private void ApplyMixProgress()
        {
            float progress = MixProgress;
            if (progressRing != null)
            {
                progressRing.fillAmount = progress;
            }

            // Malzeme simgeleri karıştıkça hamura karışıp kaybolur.
            foreach (Image slot in slots)
            {
                if (slot != null)
                {
                    Color color = slot.color;
                    color.a = 1f - progress;
                    slot.color = color;
                }
            }

            // Kase içi katmanları ilk layerFadeTurns turda solar.
            foreach (BowlLayer layer in layers)
            {
                ApplyLayer(layer);
            }

            ApplyBatterColor();
            MixProgressChanged?.Invoke(progress);
        }

        // ------------------------------------------------------------------ Görünüm

        // Taban renk: karıştırmada başlangıçtan hazır renge; malzeme düşünce kısa süre malzemenin rengine kayar.
        private void ApplyBatterColor()
        {
            if (batter == null)
            {
                return;
            }

            Color baseColor = IsMixing || IsMixed ? Color.Lerp(startColor, readyColor, MixProgress) : startColor;
            if (flashTime > 0f && settings != null && settings.dropFlashDuration > 0f)
            {
                float k = flashTime / settings.dropFlashDuration * settings.dropFlashStrength;
                baseColor = Color.Lerp(baseColor, flashColor, k);
            }

            baseColor.a = 1f;
            batter.color = baseColor;
        }

        private void UpdateCountText() => KitchenUIUtil.SetKey(countText, KeyCount, count, total);

        // ------------------------------------------------------------------ Kase içi katmanları (G30)

        // Malzemenin bowlLayers'taki sırası; çizimi yoksa -1 (eski simge davranışı).
        private int FindLayerOrder(IngredientData ingredient)
        {
            if (ingredient == null || settings == null || settings.bowlLayers == null)
            {
                return -1;
            }

            for (int i = 0; i < settings.bowlLayers.Count; i++)
            {
                BowlLayerEntry entry = settings.bowlLayers[i];
                if (entry != null && entry.sprite != null && entry.ingredientId == ingredient.id)
                {
                    return i;
                }
            }

            return -1;
        }

        // Katman kutuyu tamamen kaplar (kase_ici_* çizimleri kase_arka ile aynı boyuttadır); çizim sırasına göre yerleşir.
        private void AddLayer(IngredientData ingredient, int order)
        {
            var go = new GameObject($"Layer_{ingredient.id}", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(layerContainer, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image image = go.GetComponent<Image>();
            image.sprite = settings.bowlLayers[order].sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;

            var layer = new BowlLayer { Image = image, Order = order, Age = 0f };
            int index = 0;
            while (index < layers.Count && layers[index].Order <= order)
            {
                index++;
            }

            layers.Insert(index, layer);
            for (int i = 0; i < layers.Count; i++)
            {
                layers[i].Image.transform.SetSiblingIndex(i);
            }

            ApplyLayer(layer);
        }

        // Düşme (yukarıdan, küçükten büyüyerek, belirerek) ve karıştırmadaki solma birlikte uygulanır.
        private void ApplyLayer(BowlLayer layer)
        {
            if (layer.Image == null || settings == null)
            {
                return;
            }

            float t = Mathf.Clamp01(layer.Age / settings.layerDropDuration);
            float eased = 1f - (1f - t) * (1f - t);
            var rect = layer.Image.rectTransform;
            rect.anchoredPosition = new Vector2(0f, settings.layerDropHeight * (1f - eased));
            float scale = Mathf.Lerp(settings.layerStartScale, 1f, eased);
            rect.localScale = new Vector3(scale, scale, 1f);

            float alpha = t * (1f - LayerFade);
            layer.Image.color = new Color(1f, 1f, 1f, alpha);
            layer.Image.enabled = alpha > 0f;
        }

        // Katmanların solma oranı (0–1): karıştırmanın ilk layerFadeTurns turunda 0'dan 1'e çıkar.
        private float LayerFade
        {
            get
            {
                if (IsMixed)
                {
                    return 1f;
                }

                if (!IsMixing || settings == null)
                {
                    return 0f;
                }

                float fadeTurns = Mathf.Min(settings.layerFadeTurns, mixTurns);
                return Mathf.Clamp01(accumulatedDegrees / (fadeTurns * FullTurnDegrees));
            }
        }

        private class BowlLayer
        {
            public Image Image;
            public int Order;
            public float Age;
        }
    }
}
