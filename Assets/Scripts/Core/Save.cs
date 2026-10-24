using UnityEngine;

namespace RO
{
    /// Oyuncu ilerlemesi: toplam altın, her oyunda açılan bölüm sayısı ve bölüm başına en iyi yıldız.
    public static class Save
    {
        public static int Coins
        {
            get => PlayerPrefs.GetInt("coins", 0);
            set { PlayerPrefs.SetInt("coins", value); PlayerPrefs.Save(); }
        }

        public static int Progress(string game) => PlayerPrefs.GetInt("prog_" + game, 0);

        public static int Stars(string game, int level) => PlayerPrefs.GetInt("stars_" + game + "_" + level, 0);

        public static int TotalStars(string game, int levels)
        {
            int s = 0;
            for (int i = 0; i < levels; i++) s += Stars(game, i);
            return s;
        }

        /// Bölümü bitmiş say ve en iyi yıldızı sakla; ilk kez bitiriliyorsa true döner.
        public static bool Complete(string game, int level, int stars = 3)
        {
            int p = Progress(game);
            bool first = p <= level;
            if (level + 1 > p) PlayerPrefs.SetInt("prog_" + game, level + 1);
            if (stars > Stars(game, level)) PlayerPrefs.SetInt("stars_" + game + "_" + level, stars);
            PlayerPrefs.Save();
            return first;
        }
    }
}
