using CutiePie.Core.Data;
using UnityEngine;

namespace CutiePie.Core
{
    /// <summary>
    /// Seviye başına en iyi yıldız ve en iyi skor; toplam yıldız. Erişim: GameManager.Instance.Progress.
    /// Veriyi kendisi tutmaz; tek kaynak SaveSystem'dir.
    /// Skor = round kazancı (RoundResult.goldEarned; 2x reklam bonusu hariç). Kaçırmayla erken biten round da sayılır.
    /// Rekor yalnızca RoundManager round'u bitirirken (RoundEnded'dan önce) yazılır; Mola → Çık (AbandonRound) yazmaz.
    /// </summary>
    public class ProgressService
    {
        private readonly LevelData[] _levels;

        /// <param name="levels">Oyundaki seviyeler (GameConfig.levels); toplam yıldız yalnızca bunlardan sayılır.</param>
        public ProgressService(LevelData[] levels)
        {
            _levels = levels;
        }

        /// <summary>Round sonucunun skoru (rekorda karşılaştırılan değer).</summary>
        public static int ScoreOf(RoundResult result) => result != null ? Mathf.Max(0, result.goldEarned) : 0;

        /// <summary>Süresi dolarak biten toplam round sayısı (kaçırmayla erken biten ve yarıda bırakılan sayılmaz).</summary>
        public int CompletedRounds => SaveSystem.Instance != null ? SaveSystem.Instance.CompletedRounds : 0;

        /// <summary>Seviye en az bir kez bitirildi mi (yarıda bırakılan round sayılmaz).</summary>
        public bool HasRecord(string levelId) =>
            SaveSystem.Instance != null && SaveSystem.Instance.TryGetLevelRecord(levelId, out _, out _);

        /// <summary>Seviyenin en iyi yıldızı; hiç bitirilmediyse 0.</summary>
        public int GetBestStars(string levelId)
        {
            int stars = 0;
            SaveSystem.Instance?.TryGetLevelRecord(levelId, out stars, out _);
            return stars;
        }

        /// <summary>Seviyenin en iyi skoru; hiç bitirilmediyse 0.</summary>
        public int GetBestScore(string levelId)
        {
            int score = 0;
            SaveSystem.Instance?.TryGetLevelRecord(levelId, out _, out score);
            return score;
        }

        /// <summary>
        /// Oyundaki seviyelerin (GameConfig.levels) en iyi yıldızlarının toplamı. Artık oyunda olmayan seviyelerin
        /// kayıtları sayılmaz. İleride seviye kilitleri bunu kullanır.
        /// </summary>
        public int TotalStars
        {
            get
            {
                if (_levels == null || SaveSystem.Instance == null)
                {
                    return 0;
                }

                int total = 0;
                foreach (LevelData level in _levels)
                {
                    if (level != null)
                    {
                        total += GetBestStars(level.id);
                    }
                }

                return total;
            }
        }

        /// <summary>
        /// Round sonucunu seviyenin rekoruyla karşılaştırır, sonucun rekor alanlarını (hadPreviousRecord, previousBest*,
        /// isNewBest*) doldurur ve yalnızca daha iyi olan değerleri yazar (eşitlik rekor değildir; yıldız ve skor ayrı ayrı).
        /// Round bitirilmiş sayılıyorsa (RoundResult.CountsAsCompletedRound) CompletedRounds bir artar. İlk bitirmede kayıt her durumda oluşur. Diske SaveSystem RoundEnded'da yazar.
        /// levelId boşsa veya kayıt yüklenmediyse hiçbir şey yazılmaz, alanlar varsayılan kalır ve false döner.
        /// </summary>
        public bool RecordRound(RoundResult result)
        {
            SaveSystem save = SaveSystem.Instance;
            if (result == null || string.IsNullOrEmpty(result.levelId) || save == null || !save.IsLoaded)
            {
                return false;
            }

            if (result.CountsAsCompletedRound)
            {
                save.AddCompletedRound();
            }

            int stars = Mathf.Max(0, result.stars);
            int score = ScoreOf(result);

            result.hadPreviousRecord = save.TryGetLevelRecord(result.levelId, out int bestStars, out int bestScore);
            result.previousBestStars = bestStars;
            result.previousBestScore = bestScore;
            result.isNewBestStars = stars > bestStars;
            result.isNewBestScore = score > bestScore;

            return save.SetLevelRecord(result.levelId, Mathf.Max(stars, bestStars), Mathf.Max(score, bestScore));
        }
    }
}
