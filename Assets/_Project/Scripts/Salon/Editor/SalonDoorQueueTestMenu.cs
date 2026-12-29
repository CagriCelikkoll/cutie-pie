using System.Text;
using CutiePie.Core;
using UnityEditor;
using UnityEngine;

namespace CutiePie.Salon.Editor
{
    /// <summary>
    /// Yalnızca editörde, Play sırasında: G41 kapıda bekleme testi için Salon menüsü.
    /// - "Boş Masaları Kirlet": yalnızca gerçekten boş (Empty) ve kimseye ayrılmamış masaları kirli yapar (müşteri yemiş gibi);
    ///   yürüyerek gelen müşterinin masası Occupied olduğu için dokunulmaz. Böylece yeni gelen müşteriler kapıda bekler.
    ///   Kirli masaya dokununca temizlenir ve kapıdaki ilk müşteri oraya yürür.
    /// - "Müşteri Durumlarını Yazdır": her müşterinin durumu, sabrı ve masası ile round'un kaçırma sayısını Console'a yazar.
    /// Yalnızca Table, Customer ve RoundManager'ın public API'sini kullanır.
    /// </summary>
    public static class SalonDoorQueueTestMenu
    {
        private const string DirtyMenuPath = "Cutie Pie/Salon/Test - Boş Masaları Kirlet";
        private const string DumpMenuPath = "Cutie Pie/Salon/Test - Müşteri Durumlarını Yazdır";

        [MenuItem(DirtyMenuPath)]
        private static void DirtyFreeTables()
        {
            TableManager manager = Object.FindObjectOfType<TableManager>();
            int dirtied = 0;
            foreach (Table table in manager.Tables)
            {
                if (table == null || !table.IsFree || table.Occupant != null || table.IsCleaning)
                {
                    continue;
                }

                // Müşterisiz ayrılıp kirletilir (Reserve → Occupied → MarkDirty → Dirty).
                if (table.Reserve(null))
                {
                    table.MarkDirty();
                    dirtied++;
                }
            }

            CustomerSpawner spawner = Object.FindObjectOfType<CustomerSpawner>();
            int waiting = spawner != null ? spawner.DoorQueueCount : 0;
            Debug.Log($"[SalonDoorQueueTestMenu] {dirtied} masa kirletildi. Kapıda bekleyen: {waiting}.");
        }

        [MenuItem(DumpMenuPath)]
        private static void DumpCustomers()
        {
            var log = new StringBuilder();
            RoundManager round = Object.FindObjectOfType<RoundManager>();
            if (round != null)
            {
                log.AppendLine($"Kaçırma: {round.Misses}/{round.MaxMisses}  Kalan süre: {round.RemainingSeconds:F1}");
            }

            foreach (Customer customer in Object.FindObjectsOfType<Customer>())
            {
                int tableIndex = customer.Table != null ? customer.Table.Index : -1;
                log.AppendLine($"#{customer.Id} {customer.State} sabır {customer.PatienceRatio:P0} masa {tableIndex}");
            }

            foreach (Table table in Object.FindObjectOfType<TableManager>().Tables)
            {
                if (table != null && table.State != TableState.Locked)
                {
                    string occupant = table.Occupant != null ? "#" + table.Occupant.Id : "-";
                    log.AppendLine($"Masa {table.Index}: {table.State} müşteri {occupant}");
                }
            }

            Debug.Log("[SalonDoorQueueTestMenu]\n" + log);
        }

        [MenuItem(DirtyMenuPath, true)]
        [MenuItem(DumpMenuPath, true)]
        private static bool ValidatePlaying() => EditorApplication.isPlaying && Object.FindObjectOfType<TableManager>() != null;
    }
}
