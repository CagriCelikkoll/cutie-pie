using System;
using UnityEngine;

namespace CutiePie.Salon
{
    /// <summary>
    /// Yalnızca Salon içinde kullanılan olaylar (GameEvents ortak sözleşmesinin parçası değildir).
    /// Bölümler arası iletişim için GameEvents kullanılır.
    /// </summary>
    public static class SalonEvents
    {
        /// <summary>Oyuncu masada oturan bir müşteriye dokundu (siparişi fişe düşer).</summary>
        public static event Action<Customer> CustomerTapped;

        /// <summary>Oturan müşterinin istediği pasta kalmadı; müşteri üzgün bekleyip gidecek (fişi kapanır).</summary>
        public static event Action<Customer> CustomerCakeMissing;

        /// <summary>
        /// Round başladı ama vitrinde hiç pasta stoğu yok (G16). SalonRound yayınlar; UI/NoStockPanel açılır.
        /// Girdi kilitli kalır ve müşteri gelmez; oyuncu mutfağa yönlendirilir.
        /// </summary>
        public static event Action NoCakeStockAtRoundStart;

        public static void RaiseCustomerTapped(Customer customer) => CustomerTapped?.Invoke(customer);

        public static void RaiseCustomerCakeMissing(Customer customer) => CustomerCakeMissing?.Invoke(customer);

        /// <summary>Olayı yayınlar. Dinleyen yoksa (panel sahnede değil) false döner; çağıran oyuncuyu kendisi yönlendirmelidir.</summary>
        public static bool RaiseNoCakeStockAtRoundStart()
        {
            if (NoCakeStockAtRoundStart == null)
            {
                return false;
            }

            NoCakeStockAtRoundStart.Invoke();
            return true;
        }

        // Domain reload kapalıyken önceki Play oturumundan kalan abonelikleri temizler.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSubscriptions()
        {
            CustomerTapped = null;
            CustomerCakeMissing = null;
            NoCakeStockAtRoundStart = null;
        }
    }
}
