namespace CutiePie.UI
{
    /// <summary>
    /// Mutfak adımlarında "oyuncu takıldı" sayacı: adımda ilerleme olmadan geçen süreyi tutar. Ekran her ilerlemede Reset,
    /// adım sürerken her karede Tick çağırır; süre dolunca Tick bir kez true döner ve ekran kısa ipucunu gösterir.
    /// </summary>
    public class KitchenIdleHint
    {
        private float elapsed;

        /// <summary>İpucu şu an gösteriliyor mu (bir sonraki ilerlemeye kadar).</summary>
        public bool IsShown { get; private set; }

        /// <summary>Süre bu karede dolduysa true (ilerleme olana kadar yalnızca bir kez).</summary>
        public bool Tick(float deltaTime, float delay)
        {
            if (IsShown || delay <= 0f)
            {
                return false;
            }

            elapsed += deltaTime;
            if (elapsed < delay)
            {
                return false;
            }

            IsShown = true;
            return true;
        }

        /// <summary>İlerleme oldu: sayaç baştan başlar. İpucu gösteriliyorduysa true (ekran asıl yazısına döner).</summary>
        public bool Reset()
        {
            bool wasShown = IsShown;
            elapsed = 0f;
            IsShown = false;
            return wasShown;
        }
    }
}
