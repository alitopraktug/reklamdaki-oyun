using System;
using System.Collections.Generic;
using System.Linq;

namespace RO.Sort
{
    /// Renkli Su'nun kuralları: tüpler alttan üste renk dizileri, her tüp 4 birim alır.
    /// Bölümler tohumla üretilir; aynı bölüm her zaman aynı dizilişle açılır.
    public class SortSim
    {
        public const int Cap = 4;
        public static readonly int[] LevelColors = { 3, 4, 5, 5, 6, 7, 7, 8, 9, 10, 8, 9, 10, 10, 11, 11, 12, 12, 12, 12, 10, 11, 12, 12, 12, 12, 12, 12, 12, 12 };
        public static int Count => LevelColors.Length;

        public List<List<int>> tubes;
        public bool extraUsed;
        public int moves;
        readonly Stack<List<List<int>>> hist = new Stack<List<List<int>>>();

        public SortSim(List<List<int>> tubes) { this.tubes = tubes; }

        public static SortSim Create(int level)
        {
            int n = LevelColors[level];
            var r = new Mulberry((uint)(level * 977 + 31));
            List<List<int>> tubes;
            do
            {
                var pool = new List<int>();
                for (int c = 0; c < n; c++) for (int k = 0; k < Cap; k++) pool.Add(c);
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int j = (int)Math.Floor(r.Next() * (i + 1));
                    (pool[i], pool[j]) = (pool[j], pool[i]);
                }
                tubes = new List<List<int>>();
                for (int t = 0; t < n; t++) tubes.Add(pool.GetRange(t * Cap, Cap));
            } while (tubes.Any(t => t.All(v => v == t[0])));
            tubes.Add(new List<int>());
            tubes.Add(new List<int>());
            return new SortSim(tubes);
        }

        public int TopRun(int i)
        {
            var t = tubes[i];
            if (t.Count == 0) return 0;
            int c = t[t.Count - 1], n = 0;
            for (int k = t.Count - 1; k >= 0 && t[k] == c; k--) n++;
            return n;
        }

        public bool IsComplete(int i) => tubes[i].Count == Cap && tubes[i].All(v => v == tubes[i][0]);
        public bool Solved => tubes.All(t => t.Count == 0 || (t.Count == Cap && t.All(v => v == t[0])));
        public bool CanUndo => hist.Count > 0;

        public bool CanPour(int s, int d)
        {
            if (s == d) return false;
            var a = tubes[s]; var b = tubes[d];
            return a.Count > 0 && b.Count < Cap && (b.Count == 0 || b[b.Count - 1] == a[a.Count - 1]);
        }

        /// Kaç birim döküleceğini söyler (uygulamadan).
        public int PourAmount(int s, int d) => CanPour(s, d) ? Math.Min(TopRun(s), Cap - tubes[d].Count) : 0;

        public int Pour(int s, int d)
        {
            int n = PourAmount(s, d);
            if (n == 0) return 0;
            hist.Push(tubes.Select(t => new List<int>(t)).ToList());
            for (int k = 0; k < n; k++)
            {
                var a = tubes[s];
                tubes[d].Add(a[a.Count - 1]);
                a.RemoveAt(a.Count - 1);
            }
            moves++;
            return n;
        }

        public bool Undo()
        {
            if (hist.Count == 0) return false;
            var back = hist.Pop();
            // +1 tüpten sonra geri alınırsa eklenen boş tüp kalsın (tüp sayısı azalmasın)
            while (back.Count < tubes.Count) back.Add(new List<int>());
            tubes = back;
            moves = Math.Max(0, moves - 1);
            return true;
        }

        public bool AddTube()
        {
            if (extraUsed) return false;
            extraUsed = true;
            tubes.Add(new List<int>());
            return true;
        }

        // İpucu planı: çözüme giden tam hamle listesi ve her adımdan önceki durumun anahtarı.
        List<(int s, int d, string before)> plan;

        /// Mevcut durumdan çözüme giden sıradaki hamle (ipucu). Bulamazsa (-1,-1).
        /// Çözüm yolu bir kez bulunur ve oyuncu ondan sapmadıkça aynı yol izlenir; böylece ipuçları döngüye girmez.
        public (int s, int d) Hint()
        {
            string now = ExactKey(tubes);
            if (plan != null)
            {
                int i = plan.FindIndex(p => p.before == now);
                if (i >= 0) { plan.RemoveRange(0, i); return (plan[0].s, plan[0].d); }
            }
            plan = SolvePath(tubes);
            return plan != null && plan.Count > 0 ? (plan[0].s, plan[0].d) : (-1, -1);
        }

        static List<(int, int, string)> SolvePath(List<List<int>> start)
        {
            var parent = new Dictionary<string, (string prev, int a, int b)>();
            var seen = new HashSet<string>();
            var st = new Stack<(List<List<int>> t, string key)>();
            string k0 = ExactKey(start);
            st.Push((start.Select(x => new List<int>(x)).ToList(), k0));
            seen.Add(Key(start));
            int it = 0;
            while (st.Count > 0 && ++it < 200000)
            {
                var (t, key) = st.Pop();
                if (t.All(x => x.Count == 0 || (x.Count == Cap && x.All(v => v == x[0]))))
                {
                    var path = new List<(int, int, string)>();
                    while (key != k0) { var p = parent[key]; path.Add((p.a, p.b, p.prev)); key = p.prev; }
                    path.Reverse();
                    return path;
                }
                foreach (var (a, b, nt) in Moves(t))
                {
                    if (!seen.Add(Key(nt))) continue;
                    string nk = ExactKey(nt);
                    parent[nk] = (key, a, b);
                    st.Push((nt, nk));
                }
            }
            return null;
        }

        static string Key(List<List<int>> t) => string.Join("|", t.Select(x => string.Join(",", x)).OrderBy(x => x));
        static string ExactKey(List<List<int>> t) => string.Join("|", t.Select(x => string.Join(",", x)));

        static IEnumerable<(int, int, List<List<int>>)> Moves(List<List<int>> t)
        {
            for (int a = 0; a < t.Count; a++)
            {
                var s = t[a];
                if (s.Count == 0 || (s.Count == Cap && s.All(v => v == s[0]))) continue;
                for (int b = 0; b < t.Count; b++)
                {
                    if (a == b) continue;
                    var d = t[b];
                    if (d.Count >= Cap || (d.Count > 0 && d[d.Count - 1] != s[s.Count - 1])) continue;
                    if (d.Count == 0 && s.All(v => v == s[0])) continue;
                    var nt = t.Select(x => new List<int>(x)).ToList();
                    int top = s[s.Count - 1];
                    while (nt[a].Count > 0 && nt[a][nt[a].Count - 1] == top && nt[b].Count < Cap)
                    {
                        nt[b].Add(top);
                        nt[a].RemoveAt(nt[a].Count - 1);
                    }
                    yield return (a, b, nt);
                }
            }
        }

        /// Başsız çözücü (DFS). Testlerde bölümlerin çözülebilir olduğunu kanıtlar.
        public static bool Solvable(List<List<int>> start, int limit = 400000)
        {
            var seen = new HashSet<string>();
            var st = new Stack<List<List<int>>>();
            st.Push(start);
            int it = 0;
            while (st.Count > 0)
            {
                var t = st.Pop();
                if (t.All(x => x.Count == 0 || (x.Count == Cap && x.All(v => v == x[0])))) return true;
                if (++it > limit) return false;
                for (int a = 0; a < t.Count; a++)
                {
                    var s = t[a];
                    if (s.Count == 0 || (s.Count == Cap && s.All(v => v == s[0]))) continue;
                    for (int b = 0; b < t.Count; b++)
                    {
                        if (a == b) continue;
                        var d = t[b];
                        if (d.Count >= Cap || (d.Count > 0 && d[d.Count - 1] != s[s.Count - 1])) continue;
                        if (d.Count == 0 && s.All(v => v == s[0])) continue;
                        var nt = t.Select(x => new List<int>(x)).ToList();
                        int top = s[s.Count - 1];
                        while (nt[a].Count > 0 && nt[a][nt[a].Count - 1] == top && nt[b].Count < Cap)
                        {
                            nt[b].Add(top);
                            nt[a].RemoveAt(nt[a].Count - 1);
                        }
                        var key = string.Join("|", nt.Select(x => string.Join(",", x)).OrderBy(x => x));
                        if (seen.Add(key)) st.Push(nt);
                    }
                }
            }
            return false;
        }
    }

    /// Tarayıcı prototipindeki mulberry32 ile bit bit aynı; bölümler prototiple aynı çıkar.
    public class Mulberry
    {
        uint s;
        public Mulberry(uint seed) { s = seed; }
        public double Next()
        {
            unchecked
            {
                s += 0x6D2B79F5;
                uint t = (s ^ (s >> 15)) * (1 | s);
                t = (t + ((t ^ (t >> 7)) * (61 | t))) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
    }
}
