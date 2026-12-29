using System;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>Okun vurgulanan hedefin hangi yanında duracağı tercihi (yer yoksa ya da dolu alansa diğerleri denenir).</summary>
    public enum TutorialArrowSide
    {
        /// <summary>Liste/ızgara öğesiyse önce sağ, sonra sol; değilse ekranın ortasına bakan yan.</summary>
        Auto = 0,
        Right = 1,
        Left = 2,
        Top = 3,
        Bottom = 4
    }

    /// <summary>
    /// Rehberin tek balonu: metnin yerelleştirme anahtarı ve vurgulanacak öğeler.
    /// Hedef bir UI öğesi (RectTransform) ya da dünya nesnesi (altındaki Renderer'ların sınırları) olabilir.
    /// Birden çok hedef: her biri ayrı delik ve ayrı çerçeve alır (groupTargets işaretliyse hepsi tek delikte birleşir);
    /// ok ilk görünür hedefe bakar (en önemli hedef ilk sıraya yazılır). Hedef yoksa ekranın tamamı kararır.
    /// waitForAction işaretliyse balon dokunmayla değil, oyuncunun deliğin içindeki eylemiyle ilerler (G40).
    /// </summary>
    [Serializable]
    public class TutorialStep
    {
        [Tooltip("Balon metninin yerelleştirme anahtarı (tr/en.oynanis.json).")]
        public string key;

        [Tooltip("Hedeflerden hiçbiri görünmüyorsa bu metin vurgusuz gösterilir (ör. fırın şeridi boşken). Boşsa key kullanılır.")]
        public string emptyKey;

        [Tooltip("Vurgulanacak öğeler; ilki en önemlisidir (ok ona bakar). Boşsa vurgu yok.")]
        public Transform[] targets = Array.Empty<Transform>();

        [Tooltip("İşaretliyse bütün hedefler tek delikte birleşir (ör. Salon'un hazırlama alanı).")]
        public bool groupTargets;

        [Tooltip("Okun hedefin hangi yanında duracağı tercihi.")]
        public TutorialArrowSide arrowSide = TutorialArrowSide.Auto;

        [Tooltip("İşaretliyse hedeflerden hiçbiri görünmezken (ve emptyKey boşken) bu balon atlanır.")]
        public bool optional;

        [Tooltip("Eylem bekleyen balon: dokunmak geçirmez, ekrana yalnızca deliklerden dokunulur. Rehberi açan bileşen " +
                 "(ör. SalonTutorial) oyuncu doğru eylemi yapınca ScreenTutorial.ShowStep ile sonraki balona geçer.")]
        public bool waitForAction;

        /// <summary>
        /// Aşçı + balonun (ve mümkünse okun) kapatmaması gereken ek öğeler; vurgulanmaz, karartılır (ör. eylemin gideceği
        /// tezgâhtaki tepsi). Yalnızca çalışma anında ScreenTutorial.SetKeepClear ile verilir; kaydedilmez, prefab'ı değiştirmez.
        /// </summary>
        [NonSerialized] public Transform[] keepClear = Array.Empty<Transform>();

        public TutorialStep()
        {
        }

        public TutorialStep(string key, bool optional = false)
        {
            this.key = key;
            this.optional = optional;
        }

        /// <summary>Hedeflerden en az biri sahnede etkin mi?</summary>
        public bool HasVisibleTarget()
        {
            if (targets == null)
            {
                return false;
            }

            foreach (Transform target in targets)
            {
                if (target != null && target.gameObject.activeInHierarchy)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Hedef görünmüyor ve yerine gösterilecek vurgusuz metin var mı?</summary>
        public bool UsesEmptyVariant() => !string.IsNullOrEmpty(emptyKey) && !HasVisibleTarget();

        /// <summary>Bu balon atlanmalı mı (isteğe bağlı, hedef yok, yerine metin de yok)?</summary>
        public bool ShouldSkip() => optional && string.IsNullOrEmpty(emptyKey) && !HasVisibleTarget();

        /// <summary>Hedeflerden biri liste/ızgara öğesi mi (üstünde LayoutGroup olan bir kutunun çocuğu)?</summary>
        public bool HasListTarget()
        {
            if (targets == null)
            {
                return false;
            }

            foreach (Transform target in targets)
            {
                if (target != null && target.parent != null && target.parent.GetComponent<LayoutGroup>() != null)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
