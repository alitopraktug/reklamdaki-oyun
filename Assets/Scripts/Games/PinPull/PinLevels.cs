using System.Collections.Generic;
using System.Linq;

namespace RO.Pin
{
    public class PinLevel
    {
        public string hint;
        public float need = 0.5f;
        public string[] map;
    }

    /// Bölüm haritaları. # duvar · 1-9 pim · W su · L lav · G altın · S kaya · H kahraman · E canavar
    /// İlk 6 bölüm elle çizildi; 7-20 aşağıdaki yapı taşlarından kuruldu ve PinVerify'da tüm pim sıralarıyla denendi.
    public static class PinLevels
    {
        static readonly string[] Funnel =
        {
            "##....................##",
            "###..................###",
            "####................####",
            "#####..............#####",
            "######............######",
            "#######..........#######",
            "########........########",
            "#########.HHHH.#########",
            "#########.HHHH.#########",
            "########################",
        };

        static string[] M(params string[] top)
        {
            var l = new List<string>(top);
            l.AddRange(Funnel);
            return l.ToArray();
        }

        static string Rep(char c, int n) => new string(c, n);

        // ---------- yapı taşları ----------

        /// Üç oda (6, 6, 8 genişlik), altlarında 1-2-3 numaralı pimler.
        static IEnumerable<string> Top3(char a, char b, char c)
        {
            yield return "########################";
            for (int i = 0; i < 3; i++) yield return "#" + Rep(a, 6) + "#" + Rep(b, 6) + "#" + Rep(c, 8) + "#";
            yield return "#111111#222222#33333333#";
            yield return "#......#......#........#";
            yield return "#......#......#........#";
        }

        /// Odalar doğrudan huniye açılır.
        static IEnumerable<string> Open()
        {
            yield return "#......................#";
            yield return "#......................#";
        }

        /// Ortadaki havza: istenirse canavar ve tabanında bir sıra (havuz); altında `pin` numaralı taban pimi.
        static IEnumerable<string> Basin(bool monster, char pool, char pin)
        {
            yield return "##....................##";
            yield return "###..................###";
            yield return "####................####";
            string m = monster ? "#####......EE......#####" : "#####..............#####";
            yield return m;
            yield return m;
            yield return pool == '.' ? "#####..............#####" : "#####" + Rep(pool, 14) + "#####";
            yield return "#####" + Rep(pin, 14) + "#####";
            yield return "#......................#";
        }

        /// Alttaki geniş havuz ve onu tutan pim.
        static IEnumerable<string> Lower(char pool, char pin)
        {
            yield return "#......................#";
            yield return "#" + Rep(pool, 22) + "#";
            yield return "#" + Rep(pin, 22) + "#";
            yield return "#......................#";
        }

        static string[] Build(params IEnumerable<string>[] parts) => M(parts.SelectMany(p => p).ToArray());

        static PinLevel Lv(string hint, string[] map, float need = 0.5f) => new PinLevel { hint = hint, map = map, need = need };

        public static readonly PinLevel[] All =
        {
            new PinLevel { hint = "Altını kahramana indir. Lav değerse yanar.", map = M(
                "########################",
                "#GGGGGGGGG##LLLLLLLLLLL#",
                "#GGGGGGGGG##LLLLLLLLLLL#",
                "#GGGGGGGGG##LLLLLLLLLLL#",
                "#111111111##22222222222#",
                "#.........##...........#",
                "#.........##...........#",
                "#..........#...........#",
                "#......................#",
                "#......................#") },
            new PinLevel { hint = "Su lavı taşa çevirir. Sıra önemli.", map = M(
                "########################",
                "#WWWWWWWW######GGGGGGGG#",
                "#WWWWWWWW######GGGGGGGG#",
                "#WWWWWWWW######GGGGGGGG#",
                "#11111111######22222222#",
                "#........######........#",
                "##........####........##",
                "###........##........###",
                "####................####",
                "#####LLLLLLLLLLLLLL#####",
                "#####LLLLLLLLLLLLLL#####",
                "#####33333333333333#####",
                "#......................#",
                "#......................#") },
            new PinLevel { hint = "Canavarı durdurmadan zemini açma.", map = M(
                "########################",
                "#LLLLLL#WWWWWW#GGGGGGGG#",
                "#LLLLLL#WWWWWW#GGGGGGGG#",
                "#LLLLLL#WWWWWW#GGGGGGGG#",
                "#111111#222222#33333333#",
                "#......#......#........#",
                "#......#......#........#",
                "##....................##",
                "###..................###",
                "####................####",
                "#####......EE......#####",
                "#####......EE......#####",
                "#####..............#####",
                "#####44444444444444#####",
                "#......................#") },
            new PinLevel { hint = "İki keseyi de kurtar. Lav altını yakar.", need = 0.75f, map = M(
                "########################",
                "#GGGGGG##WWWWW#GGGGGGGG#",
                "#GGGGGG##WWWWW#GGGGGGGG#",
                "#GGGGGG##WWWWW#GGGGGGGG#",
                "#111111##44444#22222222#",
                "#......###....#........#",
                "#......####............#",
                "#......#####...........#",
                "#......######LLLLLLLLLL#",
                "#......######LLLLLLLLLL#",
                "#......######3333333333#",
                "#......................#",
                "#......................#") },
            new PinLevel { hint = "Kayalar canavarı ezer.", map = M(
                "########################",
                "#SSSSSSSSS##GGGGGGGGGGG#",
                "#SSSSSSSSS##GGGGGGGGGGG#",
                "#SSSSSSSSS##GGGGGGGGGGG#",
                "#111111111##22222222222#",
                "#.........##...........#",
                "#..........#...........#",
                "##....................##",
                "###..................###",
                "####................####",
                "#####......EE......#####",
                "#####......EE......#####",
                "#####..............#####",
                "#####33333333333333#####",
                "#......................#") },
            new PinLevel { hint = "Hepsi bir arada. Acele etme.", map = M(
                "########################",
                "#WWWWWW#SSSSSS#GGGGGGGG#",
                "#WWWWWW#SSSSSS#GGGGGGGG#",
                "#111111#222222#33333333#",
                "#......#......#........#",
                "##....................##",
                "###..................###",
                "####.......EE.......####",
                "####.......EE.......####",
                "####................####",
                "####4444444444444444####",
                "#......................#",
                "#......................#",
                "#LLLLLLLLLLLLLLLLLLLLLL#",
                "#5555555555555555555555#",
                "#......................#") },

            // 7-20: yapı taşlarından
            Lv("Ortadaki altın, yanlar ateş.", Build(Top3('L', 'G', 'L'), Open())),
            Lv("Lav havzaya inerse önce söndür.", Build(Top3('W', 'G', 'L'), Basin(false, '.', '4'))),
            Lv("Kayayla canavarı durdur.", Build(Top3('S', 'G', 'W'), Basin(true, '.', '4'))),
            Lv("İki keseyi de lavın üstünden geçir.", Build(Top3('G', 'W', 'G'), Basin(false, 'L', '4')), 0.75f),
            Lv("Her tehlike işe yaramaz.", Build(Top3('L', 'S', 'G'), Basin(true, '.', '4'))),
            Lv("Altta bir lav gölü daha var.", Build(Top3('G', 'L', 'W'), Basin(false, '.', '4'), Lower('L', '5'))),
            Lv("Lavı canavara, suyu lava.", Build(Top3('W', 'L', 'G'), Basin(true, '.', '4'), Lower('L', '5'))),
            Lv("Kaya, su, altın. Hangi sırayla?", Build(Top3('S', 'W', 'G'), Basin(true, '.', '4'), Lower('L', '5'))),
            Lv("Tanıdık geldi mi? Bu sefer ters.", Build(Top3('G', 'S', 'W'), Basin(true, '.', '4'), Lower('L', '5'))),
            Lv("Altın canavarın altında.", Build(Top3('L', 'S', 'L'), Basin(true, 'G', '4'))),
            Lv("Lavı önce söndürmezsen altın erir.", Build(Top3('W', 'L', 'S'), Basin(true, 'G', '4'))),
            Lv("İki kese, iki lav, bir su havuzu.", Build(Top3('G', 'L', 'G'), Basin(false, 'W', '4'), Lower('L', '5')), 0.75f),
            Lv("Havzadaki su aşağıdaki lavı söndürebilir.", Build(Top3('G', 'S', 'L'), Basin(true, 'W', '4'), Lower('L', '5'))),
            Lv("Ara final: her şey bir arada.", Build(Top3('L', 'G', 'W'), Basin(true, 'W', '4'), Lower('L', '5'))),
            // 21-30: üçüncü dünya, daha az hata payı
            Lv("İki kese, ortada ateş.", Build(Top3('G', 'L', 'G'), Open()), 0.75f),
            Lv("Lav iki katlı.", Build(Top3('W', 'L', 'G'), Basin(false, '.', '4'), Lower('L', '5'))),
            Lv("Kaya önce mi, su önce mi?", Build(Top3('S', 'G', 'L'), Basin(true, 'W', '4'), Lower('L', '5'))),
            Lv("Canavarı ateşle durdur.", Build(Top3('L', 'W', 'G'), Basin(true, '.', '4'))),
            Lv("Havza yanar, altı serin.", Build(Top3('G', 'W', 'S'), Basin(true, 'L', '4'), Lower('W', '5'))),
            Lv("Altın canavarın dibinde.", Build(Top3('S', 'W', 'L'), Basin(true, 'G', '4'))),
            Lv("Çift lav, tek şans.", Build(Top3('W', 'G', 'S'), Basin(true, 'L', '4'), Lower('L', '5'))),
            Lv("İki kese de kurtulsun.", Build(Top3('G', 'S', 'G'), Basin(true, 'W', '4'), Lower('L', '5')), 0.75f),
            Lv("Çok lav, az su.", Build(Top3('L', 'L', 'G'), Basin(false, 'W', '4'), Lower('L', '5'))),
            Lv("Büyük final.", Build(Top3('W', 'S', 'G'), Basin(true, 'L', '4'), Lower('L', '5'))),
        };
    }
}
