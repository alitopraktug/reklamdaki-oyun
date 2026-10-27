using UnityEngine;

namespace RO
{
    /// Günlük görevleri PlayerPrefs'e bağlar ("quests"; cihazda kalır, gün değişince kendiliğinden yenilenir).
    public static class Quests
    {
        public const string Key = "quests";

        public static QuestSim Load() => new QuestSim(Monetize.Today, PlayerPrefs.GetString(Key, ""));

        public static void Save(QuestSim q)
        {
            PlayerPrefs.SetString(Key, q.Serialize());
            PlayerPrefs.Save();
        }

        /// Oyunların çağırdığı olay; tamamlanan görev olursa kısa bir bildirim gösterir.
        public static void Report(QuestSim.Kind kind, int amount = 1, string game = null)
        {
            var q = Load();
            int before = q.Ready;
            q.Event(kind, amount, game);
            Save(q);
            if (q.Ready > before) Toast.Show("Görev tamamlandı! Ödülünü menüden al.");
        }
    }
}
