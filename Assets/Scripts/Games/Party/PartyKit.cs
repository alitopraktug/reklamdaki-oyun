using System;
using UnityEngine;

namespace RO.Party
{
    /// Parti oyunlarının ortak küçük kuralları: bitince ödül (günde birkaç kez) ve yanlışlıkla çıkmayı önleyen iki dokunuşlu çıkış.
    public static class PartyKit
    {
        public const int Reward = 25, PerDay = 3;

        /// Maç bitince çağrılır; günlük hakkı varsa altını verir ve bildirir.
        public static void Celebrate()
        {
            int day = (int)(DateTime.UtcNow - new DateTime(2024, 1, 1)).TotalDays;
            if (PlayerPrefs.GetInt("partyRewDay", -1) != day) { PlayerPrefs.SetInt("partyRewDay", day); PlayerPrefs.SetInt("partyRewN", 0); }
            int n = PlayerPrefs.GetInt("partyRewN", 0);
            if (n >= PerDay) return;
            PlayerPrefs.SetInt("partyRewN", n + 1);
            PlayerPrefs.Save();
            Save.Coins += Reward;
            Toast.Show("Parti ödülü +" + Reward + " altın (bugün " + (n + 1) + "/" + PerDay + ")");
        }

        static float armedAt = -10;

        /// Ortadaki çıkış düğmesi: 2 sn içinde ikinci dokunuşta çıkar (heyecanla basan biri oyunu bitirmesin).
        public static void ExitTap()
        {
            if (Time.unscaledTime - armedAt < 2f) { armedAt = -10; App.I.ShowMenu(); return; }
            armedAt = Time.unscaledTime;
            Toast.Show("Çıkmak için bir daha bas");
        }
    }
}
