using System;
using System.Collections.Generic;
using CutiePie.Core.Data;
using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>Süs bırakmanın sonucu (CakeDecorState.DropDecoration).</summary>
    public enum DecorDropResult
    {
        /// <summary>Hiçbir şey değişmedi (süs aynı yere bırakıldı ya da geçersiz istek).</summary>
        None,

        /// <summary>Izgaradan gelen yeni süs pastaya kondu.</summary>
        Added,

        /// <summary>Pastadaki süsün yeri değişti.</summary>
        Moved,

        /// <summary>Pastadaki süs pastanın dışına bırakıldı ve silindi.</summary>
        Removed,

        /// <summary>Pasta dolu (en fazla süs sayısı); yeni süs konmadı.</summary>
        Full,

        /// <summary>Yeni süs pastanın dışına bırakıldı; konmadı.</summary>
        Outside
    }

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

        // ------------------------------------------------------------------ Süsler (G28-C)

        /// <summary>DropDecoration'da "ızgaradan gelen yeni süs" anlamındaki sıra.</summary>
        public const int NewDecoration = -1;

        private static readonly Vector2 SurfaceCenter = new Vector2(0.5f, 0.5f);

        /// <summary>Pastada en fazla süs var mı.</summary>
        public bool IsFull(int maxDecorations) => decorations.Count >= Math.Max(0, maxDecorations);

        /// <summary>
        /// Süs bırakma. surfacePoint süsün yüzeye oturacağı nokta, süs yüzeyine oranlı (0–1 yüzeyin içi; dışı da olabilir).
        /// Nokta üst elipsin içindeyse olduğu gibi, elipsin dışında ama kenara snapDistance kadar yakınsa kenardaki en yakın
        /// noktaya çekilerek kullanılır (TryResolveTopPoint). surfaceSize yüzeyin boyu (snapDistance ile aynı birimde).
        /// - movingIndex NewDecoration: decorationId'li yeni süs konur (Added); pasta doluysa Full, nokta pastada değilse Outside.
        /// - movingIndex pastadaki süsün sırası: süs oraya taşınır (Moved; aynı yerse None); nokta pastada değilse süs silinir
        ///   (Removed). Taşınan süsün sırası değişmez (puandaki "ilk süs" bozulmaz).
        /// </summary>
        public DecorDropResult DropDecoration(string decorationId, int movingIndex, Vector2 surfacePoint, Vector2 surfaceSize,
            float snapDistance, int maxDecorations)
        {
            bool onCake = TryResolveTopPoint(surfacePoint, surfaceSize, snapDistance, out Vector2 position);
            if (movingIndex != NewDecoration)
            {
                if (movingIndex < 0 || movingIndex >= decorations.Count || decorations[movingIndex] == null)
                {
                    return DecorDropResult.None;
                }

                if (!onCake)
                {
                    decorations.RemoveAt(movingIndex);
                    return DecorDropResult.Removed;
                }

                DecorationPlacement moving = decorations[movingIndex];
                if (moving.position == position)
                {
                    return DecorDropResult.None;
                }

                decorations[movingIndex] = new DecorationPlacement { decorationId = moving.decorationId, position = position };
                return DecorDropResult.Moved;
            }

            if (string.IsNullOrEmpty(decorationId))
            {
                return DecorDropResult.None;
            }

            if (!onCake)
            {
                return DecorDropResult.Outside;
            }

            if (IsFull(maxDecorations))
            {
                return DecorDropResult.Full;
            }

            decorations.Add(new DecorationPlacement { decorationId = decorationId, position = position });
            return DecorDropResult.Added;
        }

        /// <summary>
        /// Yüzeye oranlı noktayı üst elipse oturtur. Elipsin içindeyse aynen döner; dışındaysa ama elipsin yarıçapları
        /// snapDistance kadar büyütülmüş hâlinin içindeyse merkezden geçen doğru üzerinde kenara çekilir; daha uzaksa false.
        /// surfaceSize sıfırsa pay yoktur (yalnızca elipsin içi geçerli).
        /// </summary>
        public static bool TryResolveTopPoint(Vector2 surfacePoint, Vector2 surfaceSize, float snapDistance, out Vector2 position)
        {
            position = surfacePoint;
            Vector2 offset = surfacePoint - SurfaceCenter;
            bool sized = surfaceSize.x > 0f && surfaceSize.y > 0f;
            Vector2 size = sized ? surfaceSize : Vector2.one;
            float a = size.x * 0.5f;
            float b = size.y * 0.5f;
            float dx = offset.x * size.x;
            float dy = offset.y * size.y;

            float inside = dx * dx / (a * a) + dy * dy / (b * b);
            if (inside <= 1f)
            {
                return true;
            }

            float margin = sized ? Mathf.Max(0f, snapDistance) : 0f;
            float outer = dx * dx / ((a + margin) * (a + margin)) + dy * dy / ((b + margin) * (b + margin));
            if (outer > 1f)
            {
                return false;
            }

            Vector2 edge = SurfaceCenter + offset / Mathf.Sqrt(inside);
            position = new Vector2(Mathf.Clamp01(edge.x), Mathf.Clamp01(edge.y));
            return true;
        }

        /// <summary>
        /// Fırın puanına giden süs: tarifin süsü (recipeToppingId) pastadaysa o; değilse pastadaki ilk puanlı süs; o da yoksa
        /// null. isScored, süsün puana girip girmediğini (Core parçasına bağlı mı) söyler. Fazladan süsler sonucu bozmaz.
        /// </summary>
        public string ScoredToppingId(Predicate<string> isScored, string recipeToppingId)
        {
            string first = null;
            foreach (DecorationPlacement placement in decorations)
            {
                string id = placement != null ? placement.decorationId : null;
                if (string.IsNullOrEmpty(id) || isScored == null || !isScored(id))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(recipeToppingId) && id == recipeToppingId)
                {
                    return id;
                }

                first ??= id;
            }

            return first;
        }

        /// <summary>
        /// Puan için CakeBuild (G28-D): taban, kapak kreması (creamId), puanlı süsler konumlarıyla ve kutu. Güller ve yalnızca
        /// görsel süsler yazılmaz. isScored null ise hiçbir süs yazılmaz.
        /// </summary>
        public CakeBuild ToBuild(string baseId, string boxId, Predicate<string> isScored)
        {
            var build = new CakeBuild { baseId = baseId, creamId = coverCreamId, boxId = boxId };
            foreach (DecorationPlacement placement in decorations)
            {
                string id = placement != null ? placement.decorationId : null;
                if (!string.IsNullOrEmpty(id) && isScored != null && isScored(id))
                {
                    build.decorations.Add(new DecorationPlacement { decorationId = id, position = placement.position });
                }
            }

            return build;
        }

        /// <summary>Süs Core'daki bir Decoration parçasına bağlıysa puana girer (CakeBuild'e yazılır).</summary>
        public static bool IsScoredDecoration(KitchenSettings kitchen, string decorationId)
        {
            CakePartData part = kitchen != null ? kitchen.FindPart(decorationId) : null;
            return part != null && part.type == CakePartType.Decoration;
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
