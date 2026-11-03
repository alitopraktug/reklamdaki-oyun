using System;
using System.Collections.Generic;

namespace RO.War
{
    public enum WState { Play, Won, Lost }

    public class UnitDef
    {
        public string name;
        public int cost, hp, dmg;
        public float range, speed, rate;   // menzil (birim), hız (birim/sn), saldırı arası (sn)
    }

    public class Unit
    {
        public int side, kind, age, hp, maxHp;
        public float x, cd, hit;
        public UnitDef def;
        public bool dead;
    }

    public class TowerDef
    {
        public string name;
        public int cost, dmg;
        public float range, rate;
    }

    /// Üsteki bir yuvaya kurulmuş kule. Kurulduğu çağın gücüyle ateş eder; satılınca ödenenin yarısı geri gelir.
    public class Tower
    {
        public int side, slot, age, paid;
        public float cd;
        public TowerDef def;
    }

    /// Çağlar Boyu Savaş: tek şeritli üs savaşı. Oyuncu solda (x=0), düşman sağda (x=Length).
    /// Altın zamanla ve öldürmelerle gelir; asker üretilir; tecrübe dolunca çağ atlanır (4 çağ);
    /// her çağın bir özel saldırısı var. Düşman üssü yıkılınca kazanılır. Unity'den bağımsızdır.
    public class AgeWarSim
    {
        public const float Length = 100, BaseRange = 6, BaseHp = 1000;
        /// Askerin şeritte kapladığı genişlik (tür başına). Askerler üst üste binmesin diye aralık ve temas bununla ölçülür.
        public static readonly float[] Body = { 5.5f, 5f, 7.8f, 9.6f };
        public static float Gap(Unit a, Unit b) => (Body[a.kind] + Body[b.kind]) / 2f;
        public static readonly string[] Ages = { "Taş Devri", "Orta Çağ", "Barut Çağı", "Gelecek" };
        /// "...'a geçtin" gibi cümleler için yönelme hâli.
        public static readonly string[] AgesTo = { "Taş Devri'ne", "Orta Çağ'a", "Barut Çağı'na", "Gelecek'e" };
        public static readonly string[] Specials = { "Meteor Yağmuru", "Ok Yağmuru", "Top Ateşi", "Lazer" };
        public static readonly int[] EvolveXp = { 200, 600, 1400 };

        static UnitDef U(string n, int cost, int hp, int dmg, float range, float speed, float rate) =>
            new UnitDef { name = n, cost = cost, hp = hp, dmg = dmg, range = range, speed = speed, rate = rate };

        /// [çağ][tür]: 0 yakın dövüşçü, 1 nişancı, 2 zırhlı dev, 3 çağın efsanesi (pahalı, çok güçlü)
        public static readonly UnitDef[][] Units =
        {
            new[] { U("Sopacı", 15, 55, 12, 2.2f, 5.5f, 1.0f), U("Sapancı", 25, 35, 9, 16, 5f, 1.2f), U("Mamut Binici", 90, 260, 30, 2.6f, 3.6f, 1.4f), U("Dino Binici", 240, 720, 75, 3f, 3.3f, 1.5f) },
            new[] { U("Kılıçlı", 40, 150, 30, 2.2f, 5.5f, 1.0f), U("Okçu", 60, 90, 22, 18, 5f, 1.2f), U("Şövalye", 200, 650, 70, 2.6f, 4.2f, 1.4f), U("Savaş Fili", 520, 1800, 170, 3.2f, 3.4f, 1.5f) },
            new[] { U("Süngülü", 90, 360, 70, 2.2f, 5.8f, 1.0f), U("Tüfekçi", 130, 210, 55, 20, 5.2f, 1.1f), U("Tank", 450, 1500, 160, 9, 3.4f, 1.6f), U("Zırhlı Tren", 1100, 4000, 360, 12, 3f, 1.6f) },
            new[] { U("Kalkanlı", 200, 850, 160, 2.2f, 6f, 0.9f), U("Lazerci", 300, 480, 130, 22, 5.5f, 1.0f), U("Robot Dev", 1000, 3600, 380, 10, 3.6f, 1.4f), U("Titan", 2400, 9500, 900, 12, 3.6f, 1.4f) },
        };
        public const int Kinds = 4;

        static TowerDef T(string n, int cost, int dmg, float range, float rate) => new TowerDef { name = n, cost = cost, dmg = dmg, range = range, rate = rate };

        /// Her çağın kulesi: üs yuvasına kurulur, yaklaşan düşmanı uzaktan vurur. Yeni çağda yenisi açılır.
        public static readonly TowerDef[] Towers =
        {
            T("Taş Atar", 70, 16, 20, 1.2f),
            T("Mancınık", 200, 48, 22, 1.4f),
            T("Top Kulesi", 480, 120, 24, 1.3f),
            T("Lazer Kulesi", 1050, 270, 26, 1.0f),
        };
        public const int TowerSlots = 2;
        public const float TowerRefund = 0.5f;

        public readonly int level;
        public readonly float diff;        // 0..1: düşman geliri ve çağ atlama hızı
        public readonly bool boss;
        public WState state = WState.Play;
        public readonly bool longWar;      // uzun savaş: üsler çok daha dayanıklı, çağlar daha geç gelir, 4 çağın hepsi oynanır
        public readonly float baseMax, xpMul;
        public float t, gold = 60, enemyGold, specialCd, enemySpawnT = 3, baseHp, enemyBaseHp, enemyBaseMax;
        public int age, enemyAge, xp, kills;
        public readonly List<Unit> units = new List<Unit>();
        public readonly Tower[][] towers = { new Tower[TowerSlots], new Tower[TowerSlots] };   // [taraf][yuva]
        public int counterSpawns;   // düşmanın oyuncuya karşılık olarak yolladığı asker sayısı
        readonly Random rnd;

        public event Action<Unit> Spawned, Died;
        public event Action<Unit, Unit> Hit;      // saldıran, vurulan (null: üs)
        public event Action<int> Evolved;          // taraf
        public event Action<int, float> Special;   // çağ, x merkezi
        public event Action<bool> Ended;
        public event Action<Tower, Unit> TowerShot;   // kule, vurulan
        public event Action<int, int> TowerChanged;   // taraf, yuva

        // uzun savaş ayarları (kısa savaşa göre)
        public const float LongBaseMul = 6, LongEnemyBase = 10, LongEnemyBaseDiff = 1, LongXpMul = 2.5f, LongEnemyAgeMul = 2.2f;
        public const float LongEnemyIncome = 0.7f, LongBossIncome = 0.75f, LongBossBase = 1.1f, LongAngerPer10Min = 0.3f;

        // baskı: düşman dalgaları, düşman üs topu, uzatma
        public const float WaveFirst = 35, WaveEvery = 45, WaveGold = 6, LongTimeMul = 1.6f;
        public const int WaveFromLevel = 2, GunFromLevel = 5;
        public const float GunRange = 24, GunRate = 1.2f, GunDmgMul = 1.5f;
        public const float OvertimeAt = 300, LongOvertimeAt = 660, OvertimeRate = 0.004f;   // uzatmada iki üs de saniyede canının %0,4'ünü kaybeder
        public const int MaxLegends = 2;   // efsaneler nüfusa sayılmaz ama aynı anda en fazla 2 tane

        public AgeWarSim(int level, int seed, bool longWar = false)
        {
            this.level = level;
            this.longWar = longWar;
            diff = Math.Min(1f, level / 19f);
            boss = level % 10 == 9;   // diğer oyunlardaki gibi 10. ve 20. savaş
            rnd = new Random(seed);
            baseMax = baseHp = BaseHp * (longWar ? LongBaseMul : 1f);
            xpMul = longWar ? LongXpMul : 1f;
            enemyBaseMax = enemyBaseHp = BaseHp * (boss ? (longWar ? LongBossBase : 1.5f) : 1f) * (longWar ? LongEnemyBase * (1 + diff * LongEnemyBaseDiff) : 0.6f + diff * 0.9f);
            waveT = WaveFirst * (longWar ? LongTimeMul : 1f);
        }

        public int waves, waveLeft;
        public float waveT;
        readonly float[] gunCd = new float[2];
        readonly List<int> recent = new List<int>();   // düşmanın son yolladığı asker türleri (ipucu için)
        public event Action WaveStarted;
        public event Action Overtime;
        bool overtimeSaid;

        public float OvertimeStart => longWar ? LongOvertimeAt : OvertimeAt;
        public bool InOvertime => t > OvertimeStart;
        public float NextWaveIn => waveT;

        public int EvolveNeed => age >= Ages.Length - 1 ? 0 : (int)(EvolveXp[age] * xpMul);

        float R() => (float)rnd.NextDouble();

        public float Income => 6 + age * 4;                       // altın/sn
        // boss fazladan gelir almaz; gücü üssünden ve devlerinden gelir. Uzun savaşta düşman daha yavaş kazanır ama zamanla hırslanır
        public float EnemyIncome => (6f + enemyAge * 4.5f) * (0.5f + diff * 1.4f)
            * (longWar ? LongEnemyIncome * (boss ? LongBossIncome : 1f) * (1 + LongAngerPer10Min * t / 600f) : boss ? 0.78f : 1f);   // kısa boss savaşı biraz yumuşak
        /// Çağ atlamanın altın bedeli: "şimdi asker mi, biriktirip çağ mı?" kararı.
        public static readonly int[] EvolveGold = { 40, 150, 400 };
        public int EvolveCost => age >= Ages.Length - 1 ? 0 : EvolveGold[age];
        public bool XpReady => age < Ages.Length - 1 && xp >= EvolveNeed;
        public bool CanEvolve => XpReady && gold >= EvolveCost;
        public float EvolveProgress => age >= Ages.Length - 1 ? 1 : Math.Min(1f, xp / (float)EvolveNeed);
        public const float SpecialCooldown = 30;
        public bool SpecialReady => specialCd <= 0;
        public int Population(int side) { int n = 0; foreach (var u in units) if (!u.dead && u.side == side) n++; return n; }
        /// Nüfus sınırına sayılan askerler (efsaneler hariç).
        public int Army(int side) { int n = 0; foreach (var u in units) if (!u.dead && u.side == side && u.kind != 3) n++; return n; }
        public int Legends(int side) { int n = 0; foreach (var u in units) if (!u.dead && u.side == side && u.kind == 3) n++; return n; }
        public const int MaxPop = 14;

        public bool CanBuy(int kind) => BuyBlock(kind) == null;

        /// Alınamıyorsa nedeni (oyuncuya gösterilir), alınabiliyorsa null.
        public string BuyBlock(int kind)
        {
            if (state != WState.Play) return "Savaş bitti.";
            if (gold < Units[age][kind].cost) return "Altın yetmiyor: " + Units[age][kind].cost + " gerekli.";
            if (kind == 3) return Legends(0) < MaxLegends ? null : "Aynı anda en fazla " + MaxLegends + " efsane.";
            return Army(0) < MaxPop ? null : "Ordu dolu (" + MaxPop + "/" + MaxPop + "). Efsaneler sınıra sayılmaz.";
        }

        public bool Buy(int kind)
        {
            if (!CanBuy(kind)) return false;
            gold -= Units[age][kind].cost;
            SpawnUnit(0, kind, age);
            return true;
        }

        // ------------------------------------------------------------ kuleler

        public bool CanBuildTower(int slot) => state == WState.Play && slot >= 0 && slot < TowerSlots && gold >= TowerCostFor(slot);

        /// Yuvada kule varsa yeni çağın kulesiyle değiştirme bedeli (eskisinin iadesi düşülür), yoksa tam fiyat.
        public int TowerCostFor(int slot)
        {
            var old = towers[0][slot];
            if (old != null && old.age >= age) return int.MaxValue;   // zaten bu çağın kulesi
            return Towers[age].cost - (old == null ? 0 : Refund(old));
        }

        public static int Refund(Tower t) => (int)(t.paid * TowerRefund);

        /// Yuvaya bu çağın kulesini kurar; eski çağdan kalma kule varsa satılıp yenisiyle değiştirilir.
        public bool BuildTower(int slot)
        {
            if (!CanBuildTower(slot)) return false;
            gold -= TowerCostFor(slot);
            PlaceTower(0, slot, age);
            return true;
        }

        public int SellTower(int slot)
        {
            if (state != WState.Play || slot < 0 || slot >= TowerSlots || towers[0][slot] == null) return 0;
            int r = Refund(towers[0][slot]);
            gold += r;
            towers[0][slot] = null;
            TowerChanged?.Invoke(0, slot);
            return r;
        }

        void PlaceTower(int side, int slot, int a)
        {
            towers[side][slot] = new Tower { side = side, slot = slot, age = a, def = Towers[a], paid = Towers[a].cost, cd = 0.5f };
            TowerChanged?.Invoke(side, slot);
        }

        /// Yeni asker üssün içinden sırayla çıkar: önceki hâlâ kapıdaysa onun arkasında (üssün gerisinde) bekler.
        float SpawnX(int side, int kind)
        {
            float x = side == 0 ? BaseRange : Length - BaseRange;
            foreach (var o in units)
            {
                if (o.dead || o.side != side) continue;
                float need = (Body[o.kind] + Body[kind]) / 2f;
                if (side == 0 && o.x - need < x) x = o.x - need;
                if (side == 1 && o.x + need > x) x = o.x + need;
            }
            return x;
        }

        public static float TowerX(int side) => side == 0 ? BaseRange : Length - BaseRange;

        void StepTowers(float dt)
        {
            for (int side = 0; side < 2; side++)
            foreach (var tw in towers[side])
            {
                if (tw == null) continue;
                tw.cd -= dt;
                if (tw.cd > 0) continue;
                Unit target = null;
                float best = tw.def.range;
                foreach (var u in units)
                {
                    if (u.dead || u.side == side) continue;
                    float d = Math.Abs(u.x - TowerX(side));
                    if (d <= best) { best = d; target = u; }
                }
                if (target == null) continue;
                tw.cd = tw.def.rate;
                TowerShot?.Invoke(tw, target);
                Damage(null, target, tw.def.dmg);
            }
        }

        // ------------------------------------------------------------ düşman yapay zekası

        /// Hangi asker grubuna karşı ne yollanır: yakın dövüşçüye dev, nişancıya hızlı yakın dövüşçü, deve nişancı.
        public static int CounterOf(int group) => group == 0 ? 2 : group == 1 ? 0 : 1;

        public static readonly string[] Groups = { "yakın dövüşçü", "nişancı", "dev" };

        /// Bir tarafın sahadaki ordusunda en çok altın harcanan grup: 0 yakın, 1 nişancı, 2 ağır (dev ve efsane); asker yoksa -1.
        /// Düşmanın son 6 askerinde en çok hangi grup var (ipucu için; ölmüş eski askerler yanıltmasın). Yetersizse -1.
        public int RecentFocus()
        {
            if (recent.Count < 3) return -1;
            var n = new int[3];
            foreach (var k in recent) n[Math.Min(k, 2)]++;
            int best = 0;
            for (int i = 1; i < 3; i++) if (n[i] > n[best]) best = i;
            return n[best] * 2 > recent.Count ? best : -1;
        }

        void StepGuns(float dt)
        {
            // düşman üssünde: dibine dizilen nişancılar artık güvende değil. Uzun savaşta oyuncunun üssünde de top var
            // (son çağların dalgaları tek kuleyle durmuyor); kısa savaşta oyuncunun savunması yalnızca kulelerdir.
            if (level < GunFromLevel) return;
            for (int side = longWar ? 0 : 1; side < 2; side++)
            {
                gunCd[side] -= dt;
                if (gunCd[side] > 0) continue;
                Unit target = null;
                float best = GunRange;
                foreach (var u in units)
                {
                    if (u.dead || u.side == side) continue;
                    float d = Math.Abs(u.x - TowerX(side));
                    if (d <= best) { best = d; target = u; }
                }
                if (target == null) continue;
                gunCd[side] = GunRate;
                Hit?.Invoke(null, target);
                Damage(null, target, (int)(Units[side == 0 ? age : enemyAge][1].dmg * GunDmgMul));
            }
        }

        public int Focus(int side)
        {
            var w = new float[3];
            foreach (var u in units) if (!u.dead && u.side == side) w[Math.Min(u.kind, 2)] += u.def.cost;
            int best = -1;
            float bw = 0;
            for (int i = 0; i < 3; i++) if (w[i] > bw) { bw = w[i]; best = i; }
            return best;
        }

        int EnemyPick(out bool counter)
        {
            counter = false;
            if (level < 3) return 0;   // ilk savaşlarda düşman yalnızca yakın dövüşçü yollar
            int focus = Focus(0);
            int kind;
            // boss kaba kuvvetle gelir, karşı taktiği daha az kullanır
            if (focus >= 0 && R() < (0.3f + diff * 0.45f) * (boss ? 0.5f : 1f)) { kind = CounterOf(focus); counter = true; }
            else kind = R() < 0.55f ? 0 : R() < 0.75f ? 1 : 2;
            if (boss && R() < 0.15f) kind = 2;
            if (level >= 5 && enemyAge >= 1 && R() < 0.06f + diff * 0.08f) kind = 3;   // Taş Devri'nde efsane yok
            return kind;
        }

        void EnemyTowers()
        {
            // 6. savaştan sonra düşman da üssüne kule kurar ve çağ atladıkça yeniler
            if (level < 5 || enemyAge < 1) return;
            int slots = enemyAge >= 2 ? 2 : 1;
            for (int i = 0; i < slots; i++)
            {
                var old = towers[1][i];
                if (old != null && old.age >= enemyAge) continue;
                int cost = Towers[enemyAge].cost - (old == null ? 0 : Refund(old));
                if (enemyGold < cost * 1.6f) return;
                enemyGold -= cost;
                PlaceTower(1, i, enemyAge);
                return;
            }
        }

        void SpawnUnit(int side, int kind, int a)
        {
            var d = Units[a][kind];
            var u = new Unit { side = side, kind = kind, age = a, def = d, hp = d.hp, maxHp = d.hp, x = SpawnX(side, kind) };
            if (side == 1 && boss && kind >= 2) { u.hp = u.maxHp = d.hp * 2; }
            units.Add(u);
            if (side == 1) { recent.Add(kind); if (recent.Count > 6) recent.RemoveAt(0); }
            Spawned?.Invoke(u);
        }

        public bool Evolve()
        {
            if (!CanEvolve || state != WState.Play) return false;
            xp -= EvolveNeed;
            gold -= EvolveCost;
            age++;
            baseHp = Math.Min(baseMax, baseHp + 250 * (baseMax / BaseHp));   // çağ atlayınca üs biraz onarılır
            Evolved?.Invoke(0);
            return true;
        }

        /// Özel saldırı: düşman tarafının ön birliklerine, o çağın gücüyle alan hasarı.
        public bool UseSpecial()
        {
            if (!SpecialReady || state != WState.Play) return false;
            specialCd = SpecialCooldown;
            float front = Length - BaseRange;
            foreach (var u in units) if (!u.dead && u.side == 1 && u.x < front) front = u.x;
            int dmg = (int)(Units[age][0].hp * 1.3f);
            foreach (var u in units)
                if (!u.dead && u.side == 1 && Math.Abs(u.x - front) < 18) Damage(null, u, dmg);
            Special?.Invoke(age, front + 6);
            return true;
        }

        public void Step(float dt)
        {
            if (state != WState.Play) return;
            t += dt;
            gold += Income * dt;
            enemyGold += EnemyIncome * dt;
            specialCd = Math.Max(0, specialCd - dt);

            // düşman yapay zekası: zamanla çağ atlar, altın biriktirip karışık birlik yollar
            float evolveAt = ((100 - diff * 50) * (enemyAge + 1) + (level < 4 ? 200 : 0)) * 1.15f * (longWar ? LongEnemyAgeMul : 1f);   // ilk savaşlarda düşman geç çağ atlar
            if (enemyAge < Ages.Length - 1 && t > evolveAt) { enemyAge++; Evolved?.Invoke(1); }
            enemySpawnT -= dt;
            // dalga: düşman belli aralıklarla ek altınla birkaç askeri art arda yollar
            waveT -= dt;
            if (waveT <= 0 && level >= WaveFromLevel)
            {
                waves++;
                waveLeft = (int)(2 + diff * 3);
                enemyGold += EnemyIncome * WaveGold;
                waveT = WaveEvery * (longWar ? LongTimeMul : 1f);
                enemySpawnT = Math.Min(enemySpawnT, 0.3f);
                WaveStarted?.Invoke();
            }
            if (enemySpawnT <= 0 && Population(1) < MaxPop)
            {
                // oyuncunun ordusuna bakıp karşı asker seçer
                int kind = EnemyPick(out bool counter);
                var d = Units[enemyAge][kind];
                // parası yetmezse: karşı askere yaklaştıysa biriktirir, yoksa ucuz askerle idare eder; efsane için hep biriktirir
                if (enemyGold < d.cost && kind != 3 && (!counter || enemyGold < d.cost * 0.6f)) { kind = 0; d = Units[enemyAge][0]; counter = false; }
                if (enemyGold >= d.cost)
                {
                    enemyGold -= d.cost;
                    SpawnUnit(1, kind, enemyAge);
                    if (counter) counterSpawns++;
                }
                enemySpawnT = 1.6f + R() * 1.8f;
                if (waveLeft > 0) { waveLeft--; enemySpawnT = 0.45f; }
            }
            EnemyTowers();
            StepTowers(dt);
            StepGuns(dt);
            if (InOvertime)
            {
                // uzatma: savaş kilitlenmesin; iki üs de çöker, üssünü iyi koruyan kazanır
                if (!overtimeSaid) { overtimeSaid = true; Overtime?.Invoke(); }
                enemyBaseHp -= enemyBaseMax * OvertimeRate * dt;
                baseHp -= baseMax * OvertimeRate * dt;
                if (enemyBaseHp <= 0) { enemyBaseHp = 0; End(true); return; }
                if (baseHp <= 0) { baseHp = 0; End(false); return; }
            }

            foreach (var u in units)
            {
                if (u.dead) continue;
                u.cd -= dt;
                u.hit = Math.Max(0, u.hit - dt);
                int dir = u.side == 0 ? 1 : -1;
                // önündeki en yakın düşman ve önündeki dost (sıkışmasın diye)
                Unit target = null;
                float best = float.MaxValue, ally = float.MaxValue;   // ally: öndeki dostla gövde arası boşluk
                foreach (var o in units)
                {
                    if (o.dead || o == u) continue;
                    float dx = (o.x - u.x) * dir;
                    if (o.side != u.side)
                    {
                        if (dx >= -0.5f && dx < best) { best = dx; target = o; }
                    }
                    else if (dx > 0 && dx - Gap(u, o) < ally) ally = dx - Gap(u, o);
                }
                // yakın dövüşçü gövdeler değince vurur, içinden geçmez
                float reach = target != null ? Math.Max(u.def.range, Gap(u, target)) : u.def.range;
                float baseDist = u.side == 0 ? (Length - BaseRange) - u.x : u.x - BaseRange;
                bool inRange = target != null && best <= reach;
                bool baseInRange = baseDist <= Math.Max(u.def.range, Body[u.kind] / 2f) && (target == null || best > baseDist);
                if (inRange || baseInRange)
                {
                    if (u.cd <= 0)
                    {
                        u.cd = u.def.rate;
                        int dmg = (int)(u.def.dmg * (u.side == 1 && boss ? 1.15f : 1f));
                        if (inRange) Damage(u, target, dmg);
                        else DamageBase(u, dmg);
                    }
                }
                else if (ally > 0)
                {
                    u.x += dir * Math.Min(u.def.speed * dt, ally);
                    u.x = dir > 0 ? Math.Min(Length - BaseRange, u.x) : Math.Max(BaseRange, u.x);
                }
            }
            units.RemoveAll(u => u.dead);
        }

        void Damage(Unit from, Unit to, int dmg)
        {
            if (to.dead) return;
            to.hp -= dmg;
            to.hit = 0.15f;
            Hit?.Invoke(from, to);
            if (to.hp > 0) return;
            to.dead = true;
            Died?.Invoke(to);
            if (to.side == 1)
            {
                // öldürme ödülü: altın ve tecrübe
                gold += to.def.cost * 0.6f;
                xp += (int)(to.def.cost * 0.9f);
                kills++;
            }
            else enemyGold += to.def.cost * 0.5f;
        }

        void DamageBase(Unit from, int dmg)
        {
            Hit?.Invoke(from, null);
            if (from.side == 0) enemyBaseHp -= dmg;
            else baseHp -= dmg;
            if (enemyBaseHp <= 0) { enemyBaseHp = 0; End(true); }
            else if (baseHp <= 0) { baseHp = 0; End(false); }
        }

        void End(bool win)
        {
            if (state != WState.Play) return;
            state = win ? WState.Won : WState.Lost;
            Ended?.Invoke(win);
        }

        /// Kalan üs canına göre 1-3 yıldız.
        public int Stars => baseHp >= baseMax * 0.7f ? 3 : baseHp >= baseMax * 0.35f ? 2 : 1;

        public const int Levels = 20;
    }
}
