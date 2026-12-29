using System.Collections.Generic;
using UnityEngine;

namespace CutiePie.Salon
{
    /// <summary>
    /// Sahnedeki masa yerlerini sırasıyla tutar; açık/kilitli kurulumunu ve boş masa seçimini yapar.
    /// </summary>
    public class TableManager : MonoBehaviour
    {
        [SerializeField] private SalonSettings settings;

        [Tooltip("Hazırlama alanının bırakma hedefi listesi (PrepArea); masalar tepsi hedefi olarak buraya kaydolur.")]
        [SerializeField] private DropTargetRegistry registry;

        [Tooltip("Masaya bırakılan tepsiyi teslim eden bileşen.")]
        [SerializeField] private OrderDelivery delivery;

        [Tooltip("Index sırasına göre masalar (liste sırası = Table.Index).")]
        [SerializeField] private List<Table> tables = new List<Table>();

        // Rastgele seçimde her seferinde yeni liste oluşturmamak için tekrar kullanılır.
        private readonly List<Table> freeBuffer = new List<Table>();

        // Bu sahnede daha önce kurulum yapıldı mı? İlk kurulumda (sahneye giriş, ör. Shop'tan) açılma animasyonu oynamaz.
        private bool hasSetupBefore;

        public IReadOnlyList<Table> Tables => tables;

        /// <summary>
        /// İlk openCount masayı açar, gerisini kilitler. Aynı sahnede ikinci ve sonraki kurulumlarda ("Tekrar oyna")
        /// önceki round'da kilitli olup şimdi açılan masalar açılma animasyonu oynatır.
        /// baseCount: seviyenin başlangıç masa sayısı; üstündeki açık masalar satış ödemesini artırır (OrderDelivery).
        /// </summary>
        public void Setup(int openCount, int baseCount)
        {
            if (settings == null)
            {
                Debug.LogError("[TableManager] SalonSettings atanmamış.", this);
                return;
            }

            if (openCount > tables.Count)
            {
                Debug.LogWarning($"[TableManager] İstenen açık masa sayısı ({openCount}) masa yerinden ({tables.Count}) fazla.", this);
            }

            if (registry == null || delivery == null)
            {
                Debug.LogWarning("[TableManager] DropTargetRegistry veya OrderDelivery atanmamış; masaya teslim çalışmaz. Builder 6. adımı çalıştırın.", this);
            }

            for (int i = 0; i < tables.Count; i++)
            {
                Table table = tables[i];
                if (table == null)
                {
                    continue;
                }

                bool open = i < openCount;
                bool newlyUnlocked = hasSetupBefore && open && table.State == TableState.Locked;
                table.Initialize(settings, open, registry, delivery, newlyUnlocked);
            }

            if (delivery != null)
            {
                delivery.SetExtraTableCount(Mathf.Max(0, Mathf.Min(openCount, tables.Count) - baseCount));
            }

            hasSetupBefore = true;
        }

        /// <summary>Boş masalardan rastgele birini verir; boş masa yoksa false döner.</summary>
        public bool TryGetRandomFreeTable(out Table table)
        {
            freeBuffer.Clear();
            foreach (Table t in tables)
            {
                if (t != null && t.IsFree)
                {
                    freeBuffer.Add(t);
                }
            }

            if (freeBuffer.Count == 0)
            {
                table = null;
                return false;
            }

            table = freeBuffer[Random.Range(0, freeBuffer.Count)];
            return true;
        }

        /// <summary>Sırası verilen masayı döner.</summary>
        public bool TryGetTable(int index, out Table table)
        {
            table = index >= 0 && index < tables.Count ? tables[index] : null;
            return table != null;
        }

        private void OnValidate()
        {
            // Liste sırası ile masaların Index değeri tutarlı olmalı.
            for (int i = 0; i < tables.Count; i++)
            {
                if (tables[i] != null && tables[i].Index != i)
                {
                    Debug.LogWarning($"[TableManager] Liste sırası {i} ama masanın Index değeri {tables[i].Index}.", tables[i]);
                }
            }
        }
    }
}
