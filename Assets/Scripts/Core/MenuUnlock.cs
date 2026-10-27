using System.Collections.Generic;

namespace RO
{
    /// Menünün kademeli açılımı: bitirilen tek kişilik bölüm sayısına göre bölümler görünür.
    public static class MenuUnlock
    {
        public const int Daily = 3, Games = 3, Quests = 5, Party = 8;

        public static int Played(List<GameDef> games)
        {
            int n = 0;
            foreach (var d in games) if (d.id != "party" && d.id != "town") n += Save.Progress(d.id);
            return n;
        }

        public static string NextText(int played)
        {
            if (played < Games) return (Games - played) + " bölüm daha bitir: yeni oyunlar ve günlük ödül açılır!";
            if (played < Quests) return (Quests - played) + " bölüm daha bitir: görevler ve Kasabam açılır!";
            if (played < Party) return (Party - played) + " bölüm daha bitir: Parti Modu, Tabu ve boss koleksiyonu açılır!";
            return null;
        }
    }
}
