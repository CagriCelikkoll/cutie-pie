using System;
using System.Collections.Generic;
using CutiePie.Core.Data;
using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>
    /// Süslenen pastanın ekran tarafındaki tam hâli (G28): üstü kaplayan krema, kenardaki gül yuvaları ve süsler.
    /// Core'un CakeBuild sözleşmesi değişmez; puana giren kısım (kapak kreması + Core parçasına bağlı süsler) oradan okunur,
    /// güller ve yalnızca görsel süsler yalnızca burada yaşar (kayda / fişe girmez). Dilimleme ve sonuç ekranları aynı nesneyi
    /// çizer (D adımı).
    /// </summary>
    [Serializable]
    public class CakeDecorState
    {
        /// <summary>"Üstünü kapla" ile sürülen krema (CakePartData.id); boşsa üst kaplanmamıştır.</summary>
        public string coverCreamId;

        /// <summary>Gül yuvaları (DecorateArtSettings.roseSlots sırası); değer kremanın id'si, boşsa yuva boştur.</summary>
        public List<string> roses = new List<string>();

        /// <summary>Güllerin boyu (0–1, roses ile aynı sıra); kaydı olmayan dolu yuvanın gülü tam boydur.</summary>
        public List<float> roseSizes = new List<float>();

        /// <summary>Konulan süsler; decorationId DecorateArtSettings.DecorationArt.DecorationId'dir.</summary>
        public List<DecorationPlacement> decorations = new List<DecorationPlacement>();

        public bool IsCovered => !string.IsNullOrEmpty(coverCreamId);

        public int RoseCount
        {
            get
            {
                int count = 0;
                foreach (string rose in roses)
                {
                    if (!string.IsNullOrEmpty(rose))
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>Hiç krema ya da süs yoksa true (Temizle'nin işi yok).</summary>
        public bool IsEmpty => !IsCovered && RoseCount == 0 && decorations.Count == 0;

        /// <summary>Yuvadaki gülün kreması; yuva yoksa ya da boşsa null.</summary>
        public string RoseAt(int slot) =>
            slot >= 0 && slot < roses.Count && !string.IsNullOrEmpty(roses[slot]) ? roses[slot] : null;

        /// <summary>Yuvadaki gülün boyu (0–1); yuva boşsa 0.</summary>
        public float RoseSize(int slot)
        {
            if (RoseAt(slot) == null)
            {
                return 0f;
            }

            return slot < roseSizes.Count ? Mathf.Clamp01(roseSizes[slot]) : 1f;
        }

        /// <summary>
        /// Yuvaya verilen boyda gül koyar (liste gerekirse uzar); creamId null ise yuva boşalır. Değiştiyse true.
        /// </summary>
        public bool SetRose(int slot, string creamId, float size = 1f)
        {
            if (slot < 0)
            {
                return false;
            }

            while (roses.Count <= slot)
            {
                roses.Add(null);
            }

            while (roseSizes.Count <= slot)
            {
                roseSizes.Add(1f);
            }

            float newSize = string.IsNullOrEmpty(creamId) ? 0f : Mathf.Clamp01(size);
            if (roses[slot] == creamId && Mathf.Approximately(roseSizes[slot], newSize))
            {
                return false;
            }

            roses[slot] = creamId;
            roseSizes[slot] = newSize;
            return true;
        }

        public void Clear()
        {
            coverCreamId = null;
            roses.Clear();
            roseSizes.Clear();
            decorations.Clear();
        }

        public CakeDecorState Clone()
        {
            var copy = new CakeDecorState();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(CakeDecorState other)
        {
            Clear();
            if (other == null)
            {
                return;
            }

            coverCreamId = other.coverCreamId;
            roses.AddRange(other.roses);
            roseSizes.AddRange(other.roseSizes);
            foreach (DecorationPlacement placement in other.decorations)
            {
                if (placement != null)
                {
                    decorations.Add(new DecorationPlacement { decorationId = placement.decorationId, position = placement.position });
                }
            }
        }

        /// <summary>İki hâl aynı görünüyor mu (geri alma kaydı yalnızca değişiklikte tutulur).</summary>
        public bool SameAs(CakeDecorState other)
        {
            if (other == null || coverCreamId != other.coverCreamId || decorations.Count != other.decorations.Count)
            {
                return false;
            }

            int slots = Math.Max(roses.Count, other.roses.Count);
            for (int i = 0; i < slots; i++)
            {
                if (RoseAt(i) != other.RoseAt(i) || !Mathf.Approximately(RoseSize(i), other.RoseSize(i)))
                {
                    return false;
                }
            }

            for (int i = 0; i < decorations.Count; i++)
            {
                DecorationPlacement a = decorations[i];
                DecorationPlacement b = other.decorations[i];
                if (a == null || b == null || a.decorationId != b.decorationId || a.position != b.position)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>"Geri al" geçmişi: her işlemden önceki hâlin kopyası (en yenisi en üstte).</summary>
    public class CakeDecorHistory
    {
        private readonly List<CakeDecorState> steps = new List<CakeDecorState>();

        public int Count => steps.Count;

        /// <summary>İşlemden önceki hâl (before) şimdikinden farklıysa kaydedilir.</summary>
        public void Record(CakeDecorState before, CakeDecorState now)
        {
            if (before != null && (now == null || !before.SameAs(now)))
            {
                steps.Add(before);
            }
        }

        /// <summary>Son kaydı state'e geri yükler; kayıt yoksa false.</summary>
        public bool TryUndo(CakeDecorState state)
        {
            if (steps.Count == 0 || state == null)
            {
                return false;
            }

            int last = steps.Count - 1;
            state.CopyFrom(steps[last]);
            steps.RemoveAt(last);
            return true;
        }

        public void Clear() => steps.Clear();
    }
}
