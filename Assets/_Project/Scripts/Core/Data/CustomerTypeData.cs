using System;
using System.Collections.Generic;
using UnityEngine;

namespace CutiePie.Core.Data
{
    /// <summary>Müşteri tipi: sabır, bahşiş ve görünüm.</summary>
    [CreateAssetMenu(fileName = "CustomerType_", menuName = "Cutie Pie/Customer Type")]
    public class CustomerTypeData : ScriptableObject
    {
        public string id;

        [Tooltip("Sabır barının tamamen bitme süresi (saniye). Yalnızca aşağıdaki basamaklardan hiçbiri uymuyorsa kullanılır.")]
        [Min(0f)] public float patienceSeconds;

        [Tooltip("İlerledikçe azalan sabır. Süresi dolarak biten round sayısına uyan en yüksek eşiğin sabrı kullanılır. " +
                 "Boşsa patienceSeconds geçerlidir.")]
        public List<PatienceTier> patienceTiers = new List<PatienceTier>();

        [Tooltip("Bahşiş hesabında kullanılan çarpan.")]
        [Min(0f)] public float tipMultiplier;

        [Header("Görünüm")]
        public Sprite sprite;

        [Tooltip("Sprite yokken kullanılan yer tutucu rengi.")]
        public Color placeholderColor = Color.white;

        /// <summary>Süresi dolarak bitirilen round sayısına göre sabır (saniye); uyan basamak yoksa patienceSeconds.</summary>
        public float GetPatienceSeconds(int completedRounds)
        {
            float seconds = patienceSeconds;
            int bestThreshold = -1;
            foreach (PatienceTier tier in patienceTiers)
            {
                if (completedRounds >= tier.minCompletedRounds && tier.minCompletedRounds > bestThreshold)
                {
                    bestThreshold = tier.minCompletedRounds;
                    seconds = tier.patienceSeconds;
                }
            }

            return seconds;
        }
    }

    /// <summary>Bir sabır basamağı: bitirilen round eşiği ve o eşikten sonraki sabır.</summary>
    [Serializable]
    public class PatienceTier
    {
        [Tooltip("Bu basamak için gereken, süresi dolarak biten round sayısı.")]
        [Min(0)] public int minCompletedRounds;

        [Tooltip("Sabır barının tamamen bitme süresi (saniye).")]
        [Min(1f)] public float patienceSeconds;
    }
}
