using UnityEngine;

namespace RO.Town
{
    /// Kasabanın güçlerini oyunlara taşır: altın, can, ipucu, boss ve sandık bonusları, seçili kahraman kostümü.
    public static class TownPerks
    {
        public static VillageSim Now => TownGame.Load();

        /// Seçili kostümle karakter resmi: Hero("front") → "character_green_front".
        public static string Hero(string pose) => "character_" + Skin + "_" + pose;

        public static string Skin
        {
            get
            {
                string s = PlayerPrefs.GetString("heroSkin", "beige");
                return System.Array.IndexOf(VillageSim.Skins, s) >= 0 ? s : "beige";
            }
            set { PlayerPrefs.SetString("heroSkin", value); PlayerPrefs.Save(); }
        }

        public static int Apply(float bonus, int coins) => Mathf.RoundToInt(coins * (1 + bonus));
    }
}
