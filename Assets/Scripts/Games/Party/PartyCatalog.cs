namespace RO.Party
{
    /// Parti Odası'ndaki bütün oyunlar. index, App.StartGame'e giden sayının onlar basamağıdır (index * 10 + oyuncu sayısı).
    public static class PartyCatalog
    {
        public class Entry
        {
            public int index;
            public string name, desc, icon, cat;
        }

        public const int ZoneFirst = 10;   // köşe oyunları 10'dan başlar (0-2 refleks, 3-5 araba, 6 Tabu)

        public static readonly string[] Categories = { "Refleks", "Cesaret ve şans", "Zekâ ve zamanlama", "Güç", "Arabalar" };

        static Entry E(int i, string name, string desc, string icon, string cat) => new Entry { index = i, name = name, desc = desc, icon = icon, cat = cat };

        public static readonly Entry[] All =
        {
            E(0, "Hızlı Parmak", "Yeşil yanınca ilk basan kazanır.", "Tiles/switch_green", "Refleks"),
            E(2, "Renk Tuzağı", "Yazı ile renk aynıysa bas, değilse sakın.", "Tiles/gem_red", "Refleks"),
            E(15, "Son Kalan", "BAS! yazınca en son basan elenir.", "Tiles/heart", "Refleks"),
            E(17, "Anahtar Kapma", "Anahtarın rengindeki kilide ilk sen dokun.", "Tiles/key_yellow", "Refleks"),
            E(13, "Köstebek Avı", "20 saniyede en çok köstebeği vur.", "Enemies/mouse_rest", "Refleks"),
            E(10, "Bomba Pası", "Bombayı pasla; elinde patlayan elenir.", "Tiles/bomb", "Cesaret ve şans"),
            E(14, "Balon Şişir", "En büyük balon kazanır, ama patlamasın!", "Tiles/gem_blue", "Cesaret ve şans"),
            E(11, "Tam Zamanında", "Sayaç gizlenir: hedef süreyi tam tuttur.", "Tiles/hud_character_5", "Zekâ ve zamanlama"),
            E(12, "Hızlı Hesap", "İşlem doğruysa ilk sen bas.", "Tiles/hud_character_percent", "Zekâ ve zamanlama"),
            E(18, "Kasa Düellosu", "Gizlice kart seç: anahtar, kilit ya da bomba.", "Tiles/lock_blue", "Zekâ ve zamanlama"),
            E(16, "Kaç Tane?", "Yıldızları say, tahminini dokunarak gir.", "Tiles/star", "Zekâ ve zamanlama"),
            E(19, "Halat Çek", "Takımınla ritimle çek, bayrağı kendi tarafına getir.", "Tiles/rope", "Güç"),
            E(1, "Tıklama Yarışı", "En hızlı tıklayan çizgiyi ilk geçer.", "Tiles/hud_player_pink", "Güç"),
            E(3, "Drag Yarışı", "Doğru anda vites at, önce bitir.", "Tiles/flag_green_a", "Arabalar"),
            E(4, "Park Et", "Duvara en yakın dur, çarpma.", "Tiles/sign_exit", "Arabalar"),
            E(5, "Şerit Kaç", "Engellerden kaç, en son sen kal.", "Tiles/saw", "Arabalar"),
        };

        public static Entry Find(int index) { foreach (var e in All) if (e.index == index) return e; return null; }

        /// Köşe oyunlarının kuralları (10-19). Diğer indexler için null.
        public static ZoneSim Create(int index, int players, int seed)
        {
            switch (index)
            {
                case 10: return new BombSim(players, seed);
                case 11: return new TimerSim(players, seed);
                case 12: return new MathSim(players, seed);
                case 13: return new MoleSim(players, seed);
                case 14: return new BalloonSim(players, seed);
                case 15: return new LastSim(players, seed);
                case 16: return new CountSim(players, seed);
                case 17: return new KeySim(players, seed);
                case 18: return new DuelSim(players, seed);
                case 19: return new TugSim(players, seed);
                default: return null;
            }
        }
    }
}
