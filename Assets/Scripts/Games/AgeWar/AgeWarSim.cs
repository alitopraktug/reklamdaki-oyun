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

    /// Çağlar Boyu Savaş: tek şeritli üs savaşı. Oyuncu solda (x=0), düşman sağda (x=Length).
    /// Altın zamanla ve öldürmelerle gelir; asker üretilir; tecrübe dolunca çağ atlanır (4 çağ);
    /// her çağın bir özel saldırısı var. Düşman üssü yıkılınca kazanılır. Unity'den bağımsızdır.
    public class AgeWarSim
    {
        public const float Length = 100, BaseRange = 6, BaseHp = 1000;
        public static readonly string[] Ages = { "Taş Devri", "Orta Çağ", "Barut Çağı", "Gelecek" };
        public static readonly string[] Specials = { "Meteor Yağmuru", "Ok Yağmuru", "Top Ateşi", "Lazer" };
        public static readonly int[] EvolveXp = { 200, 600, 1400 };

        static UnitDef U(string n, int cost, int hp, int dmg, float range, float speed, float rate) =>
            new UnitDef { name = n, cost = cost, hp = hp, dmg = dmg, range = range, speed = speed, rate = rate };

        /// [çağ][tür]: 0 yakın dövüşçü, 1 nişancı, 2 zırhlı dev
        public static readonly UnitDef[][] Units =
        {
            new[] { U("Sopacı", 15, 55, 12, 2.2f, 5.5f, 1.0f), U("Sapancı", 25, 35, 9, 16, 5f, 1.2f), U("Mamut Binici", 90, 260, 30, 2.6f, 3.6f, 1.4f) },
            new[] { U("Kılıçlı", 40, 150, 30, 2.2f, 5.5f, 1.0f), U("Okçu", 60, 90, 22, 18, 5f, 1.2f), U("Şövalye", 200, 650, 70, 2.6f, 4.2f, 1.4f) },
            new[] { U("Süngülü", 90, 360, 70, 2.2f, 5.8f, 1.0f), U("Tüfekçi", 130, 210, 55, 20, 5.2f, 1.1f), U("Tank", 450, 1500, 160, 9, 3.4f, 1.6f) },
            new[] { U("Kalkanlı", 200, 850, 160, 2.2f, 6f, 0.9f), U("Lazerci", 300, 480, 130, 22, 5.5f, 1.0f), U("Robot Dev", 1000, 3600, 380, 10, 3.6f, 1.4f) },
        };

        public readonly int level;
        public readonly float diff;        // 0..1: düşman geliri ve çağ atlama hızı
        public readonly bool boss;
        public WState state = WState.Play;
        public float t, gold = 60, enemyGold, specialCd, enemySpawnT = 3, baseHp = BaseHp, enemyBaseHp, enemyBaseMax;
        public int age, enemyAge, xp, kills;
        public readonly List<Unit> units = new List<Unit>();
        readonly Random rnd;

        public event Action<Unit> Spawned, Died;
        public event Action<Unit, Unit> Hit;      // saldıran, vurulan (null: üs)
        public event Action<int> Evolved;          // taraf
        public event Action<int, float> Special;   // çağ, x merkezi
        public event Action<bool> Ended;

        public AgeWarSim(int level, int seed)
        {
            this.level = level;
            diff = Math.Min(1f, level / 19f);
            boss = level % 10 == 9;   // diğer oyunlardaki gibi 10. ve 20. savaş
            rnd = new Random(seed);
            enemyBaseMax = enemyBaseHp = BaseHp * (boss ? 1.5f : 1f) * (0.6f + diff * 0.9f);
        }

        float R() => (float)rnd.NextDouble();

        public float Income => 6 + age * 4;                       // altın/sn
        public float EnemyIncome => (6f + enemyAge * 4.5f) * (0.5f + diff * 1.4f) * (boss ? 1.15f : 1f);
        public bool CanEvolve => age < Ages.Length - 1 && xp >= EvolveXp[age];
        public float EvolveProgress => age >= Ages.Length - 1 ? 1 : Math.Min(1f, xp / (float)EvolveXp[age]);
        public const float SpecialCooldown = 30;
        public bool SpecialReady => specialCd <= 0;
        public int Population(int side) { int n = 0; foreach (var u in units) if (!u.dead && u.side == side) n++; return n; }
        public const int MaxPop = 14;

        public bool CanBuy(int kind) => state == WState.Play && gold >= Units[age][kind].cost && Population(0) < MaxPop;

        public bool Buy(int kind)
        {
            if (!CanBuy(kind)) return false;
            gold -= Units[age][kind].cost;
            SpawnUnit(0, kind, age);
            return true;
        }

        void SpawnUnit(int side, int kind, int a)
        {
            var d = Units[a][kind];
            var u = new Unit { side = side, kind = kind, age = a, def = d, hp = d.hp, maxHp = d.hp, x = side == 0 ? BaseRange : Length - BaseRange };
            if (side == 1 && boss && kind == 2) { u.hp = u.maxHp = d.hp * 2; }
            units.Add(u);
            Spawned?.Invoke(u);
        }

        public bool Evolve()
        {
            if (!CanEvolve || state != WState.Play) return false;
            xp -= EvolveXp[age];
            age++;
            baseHp = Math.Min(BaseHp, baseHp + 250);   // çağ atlayınca üs biraz onarılır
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
            float evolveAt = (100 - diff * 50) * (enemyAge + 1) + (level < 4 ? 200 : 0);   // ilk savaşlarda düşman geç çağ atlar
            if (enemyAge < Ages.Length - 1 && t > evolveAt) { enemyAge++; Evolved?.Invoke(1); }
            enemySpawnT -= dt;
            if (enemySpawnT <= 0 && Population(1) < MaxPop)
            {
                int kind = R() < 0.55f ? 0 : R() < 0.75f ? 1 : 2;
                if (level < 3) kind = 0;   // ilk savaşlarda düşman yalnızca yakın dövüşçü yollar
                if (boss && R() < 0.15f) kind = 2;
                var d = Units[enemyAge][kind];
                if (enemyGold >= d.cost) { enemyGold -= d.cost; SpawnUnit(1, kind, enemyAge); }
                enemySpawnT = 1.6f + R() * 1.8f;
            }

            foreach (var u in units)
            {
                if (u.dead) continue;
                u.cd -= dt;
                u.hit = Math.Max(0, u.hit - dt);
                int dir = u.side == 0 ? 1 : -1;
                // önündeki en yakın düşman ve önündeki dost (sıkışmasın diye)
                Unit target = null;
                float best = float.MaxValue, ally = float.MaxValue;
                foreach (var o in units)
                {
                    if (o.dead || o == u) continue;
                    float dx = (o.x - u.x) * dir;
                    if (dx < -0.5f) continue;
                    if (o.side != u.side && dx < best) { best = dx; target = o; }
                    if (o.side == u.side && dx > 0 && dx < ally) ally = dx;
                }
                float baseDist = u.side == 0 ? (Length - BaseRange) - u.x : u.x - BaseRange;
                bool inRange = target != null && best <= u.def.range;
                bool baseInRange = baseDist <= u.def.range && (target == null || best > baseDist);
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
                else if (ally > 2.2f || u.def.range > 6)
                {
                    u.x += dir * u.def.speed * dt;
                    u.x = Math.Max(BaseRange, Math.Min(Length - BaseRange, u.x));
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
        public int Stars => baseHp >= BaseHp * 0.7f ? 3 : baseHp >= BaseHp * 0.35f ? 2 : 1;

        public const int Levels = 20;
    }
}
