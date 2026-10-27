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
    /// İlk 6 bölüm elle çizildi; 7-30 aşağıdaki yapı taşlarından (üç/iki/dört oda, raflar, cepler, havza) kuruldu ve PinVerify'da tüm pim sıralarıyla denendi.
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

        /// İki geniş oda (10, 11 genişlik), altlarında 1-2 numaralı pimler.
        static IEnumerable<string> Top2(char a, char b)
        {
            yield return "########################";
            for (int i = 0; i < 3; i++) yield return "#" + Rep(a, 10) + "#" + Rep(b, 11) + "#";
            yield return "#1111111111#22222222222#";
            yield return "#..........#...........#";
            yield return "#..........#...........#";
        }

        /// Dört dar oda (5, 5, 5, 4 genişlik), altlarında 1-4 numaralı pimler.
        static IEnumerable<string> Top4(char a, char b, char c, char d)
        {
            yield return "########################";
            for (int i = 0; i < 3; i++) yield return "#" + Rep(a, 5) + "#" + Rep(b, 5) + "#" + Rep(c, 5) + "#" + Rep(d, 4) + "#";
            yield return "#11111#22222#33333#4444#";
            yield return "#.....#.....#.....#....#";
            yield return "#.....#.....#.....#....#";
        }

        /// Zikzak raflar: düşen her şeyi önce sağa, sonra sola saptırır.
        static IEnumerable<string> Shelves()
        {
            yield return "#......................#";
            yield return "#...............########";
            yield return "#......................#";
            yield return "########...............#";
            yield return "#......................#";
        }

        /// Ortası duvarla bölünmüş iki cep; her cebin kendi taban pimi var.
        static IEnumerable<string> Split(char left, char right, char pinL, char pinR)
        {
            yield return "#..........##..........#";
            yield return "##.........##.........##";
            yield return "###" + Rep(left, 8) + "##" + Rep(right, 8) + "###";
            yield return "###" + Rep(pinL, 8) + "##" + Rep(pinR, 8) + "###";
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
            Lv("Suyu lavın altına hazırla.", Build(Top3('L', 'G', 'W'), Basin(false, '.', '4'))),
            Lv("Raflar akışı saptırır. Önce suyu indir.", Build(Top2('W', 'G'), Shelves(), Basin(false, 'L', '3'))),
            Lv("Kayayla canavarı durdur.", Build(Top3('S', 'G', 'W'), Basin(true, '.', '4'))),
            Lv("Hangi cep güvenli?", Build(Top3('W', 'G', 'L'), Split('L', '.', '4', '5'))),
            Lv("Her tehlike işine yaramaz.", Build(Top3('L', 'S', 'G'), Basin(true, '.', '4'))),
            Lv("Dört oda: altın en kenarda.", Build(Top4('L', 'W', 'S', 'G'), Basin(true, '.', '5'))),
            Lv("Lavı canavara, suyu lava.", Build(Top3('W', 'L', 'G'), Basin(true, '.', '4'), Lower('L', '5'))),
            Lv("Raflardan kayan kaya canavarı bulur.", Build(Top2('S', 'G'), Shelves(), Basin(true, '.', '3'))),
            Lv("Tanıdık geldi mi? Bu sefer tersi.", Build(Top3('G', 'S', 'W'), Basin(true, '.', '4'), Lower('L', '5'))),
            Lv("Sağ cepte lav, sol cepte su.", Build(Top3('G', 'S', 'G'), Split('W', 'L', '4', '5')), 0.75f),
            Lv("Lavı önce söndürmezsen altın erir.", Build(Top3('W', 'L', 'S'), Basin(true, 'G', '4'))),
            Lv("Dört oda, iki kese.", Build(Top4('G', 'L', 'W', 'G'), Shelves(), Lower('L', '5')), 0.75f),
            Lv("Havzadaki su aşağıdaki lavı söndürebilir.", Build(Top3('G', 'S', 'L'), Basin(true, 'W', '4'), Lower('L', '5'))),
            Lv("Ara final: raflar, cepler, canavar.", Build(Top2('W', 'G'), Shelves(), Split('L', 'S', '3', '4'), Basin(true, '.', '5'))),
            // 21-30: üçüncü dünya, daha az hata payı
            Lv("Ateşi havuzda söndür.", Build(Top3('G', 'L', 'G'), Basin(false, 'W', '4')), 0.75f),
            Lv("Raflı lav yolu.", Build(Top4('W', 'L', 'G', 'S'), Shelves(), Basin(true, 'L', '5'))),
            Lv("Kaya önce mi, su önce mi?", Build(Top3('S', 'G', 'L'), Basin(true, 'W', '4'), Lower('L', '5'))),
            Lv("Canavarı ateşle durdur, cepleri doğru aç.", Build(Top2('L', 'G'), Split('W', '.', '3', '4'), Basin(true, '.', '5'))),
            Lv("Üstte lav, altta güvenli.", Build(Top3('G', 'W', 'S'), Basin(true, 'L', '4'), Lower('W', '5'))),
            Lv("Dört oda, tek kese, çok ateş.", Build(Top4('L', 'G', 'L', 'W'), Split('.', '.', '5', '6'))),
            Lv("Çift lav, tek şans.", Build(Top3('W', 'G', 'S'), Basin(true, 'L', '4'), Lower('L', '5'))),
            Lv("İki kese de kurtulsun, raflara dikkat.", Build(Top2('G', 'G'), Shelves(), Split('L', 'W', '3', '4')), 0.75f),
            Lv("Çok lav, az su.", Build(Top3('L', 'L', 'G'), Basin(false, 'W', '4'), Lower('L', '5'))),
            Lv("Büyük final.", Build(Top4('W', 'S', 'G', 'L'), Shelves(), Split('L', '.', '5', '6'))),
        };
    }
}
