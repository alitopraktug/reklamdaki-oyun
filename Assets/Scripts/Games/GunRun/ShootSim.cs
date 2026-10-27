using System;
using System.Collections.Generic;

namespace RO.Shoot
{
    public enum Stat { Rate, Damage, Range }
    public enum Kind { Gate, Crate, Barrel, Enemy }
    public enum ShootState { Ready, Run, Boss, End }

    public class Weapon
    {
        public string name;
        public float rate, range, spread;
        public int dmg, pellets;

        public static readonly Weapon[] All =
        {
            new Weapon { name = "TABANCA", rate = 4f, dmg = 1, range = 14, pellets = 1 },
            new Weapon { name = "TÜFEK", rate = 6f, dmg = 1, range = 18, pellets = 1 },
            new Weapon { name = "POMPALI", rate = 2.2f, dmg = 2, range = 11, pellets = 5, spread = 0.09f },
            new Weapon { name = "MAKİNELİ", rate = 11f, dmg = 1, range = 20, pellets = 1 },
        };
    }

    public class Ent
    {
        public Kind kind;
        public float x, z, w, speed;
        public int hp, maxHp, coins;
        public Stat stat;
        public int val, valMax, hits;
        public int weapon;
        public bool dead, passed;
        public float flash; // görünüm için: son vuruştan beri geçen süre

        public string StatName => stat == Stat.Rate ? "ATIŞ HIZI" : stat == Stat.Damage ? "HASAR" : "MENZİL";
        public string ValText => (val > 0 ? "+" : val < 0 ? "−" : "") + Math.Abs(val);
    }

    public class Bullet
    {
        public float x, z, vx, startZ, range;
        public int dmg;
        public bool dead;
    }

    /// Silahşör'ün kuralları. Görünümden bağımsız; editörde başsız test edilir.
    /// px: oyuncunun dünya x konumu (yol ±3). dist: koştuğu mesafe.
    public class ShootSim
    {
        public const float Speed = 8f, BulletSpeed = 30f, StopGap = 16f, MaxX = 2.4f;

        public readonly int level;
        public readonly float end;
        public readonly List<Ent> ents;
        public readonly List<Bullet> bullets = new List<Bullet>();
        public int hearts = 3, coins, weapon, rateLvl, dmgLvl, rangeLvl;
        public int bossHp, bossMax;
        public float bossZ, bossSpeed, dist, px;
        public ShootState state = ShootState.Ready;
        float fireT;

        public event Action<Bullet> Fired;
        public event Action<Ent> EntHit, EntDestroyed, PlayerHurt, GateTaken;
        public event Action<int> WeaponTaken;
        public event Action BossHit, Won;
        public event Action<string> Lost;
        /// Boss şerit saldırısı: önce uyarı (taraf), SlamWarn sn sonra o yarıya yumruk. Öbür şeride kaçan kurtulur.
        public const float SlamEvery = 4.2f, SlamWarn = 1.4f;
        public float slamT = 2.5f, slamWarn = -1;
        public int slamSide;
        public event Action<int> SlamWarned;
        public event Action<int, bool> Slammed;   // taraf, oyuncu vuruldu mu

        public ShootSim(int level, float end, int bossHp, float bossSpeed, List<Ent> ents)
        {
            this.level = level; this.end = end; this.ents = ents;
            this.bossHp = bossMax = bossHp; this.bossSpeed = bossSpeed;
            bossZ = end;
            dist = -6f; // ilk engellere ateş edecek kadar pay
        }

        public Weapon W => Weapon.All[weapon];
        public float Rate => Math.Max(W.rate * 0.4f, W.rate * (1 + 0.15f * rateLvl));
        /// Kalıcı silah gücü: kademe başına +%10 hasar (en çok 5 kademe = +%50). Toplamalı olsaydı bosslar önemsizleşirdi.
        public float gunMul = 1f;
        public int Dmg => Math.Max(1, (int)Math.Round((W.dmg + dmgLvl) * gunMul));
        public float Range => Math.Max(6f, W.range + rangeLvl * 1.5f);

        public void Begin() { if (state == ShootState.Ready) state = ShootState.Run; }

        public void Step(float dt)
        {
            if (state == ShootState.Ready || state == ShootState.End) { StepBullets(dt); return; }

            if (state == ShootState.Run)
            {
                dist += Speed * dt;
                if (dist >= bossZ - StopGap) { dist = bossZ - StopGap; state = ShootState.Boss; }
            }
            else
            {
                bossZ -= bossSpeed * dt;
                if (slamWarn < 0) { slamT -= dt; if (slamT <= 0) { slamSide = px >= 0 ? 1 : -1; slamWarn = SlamWarn; SlamWarned?.Invoke(slamSide); } }
                else
                {
                    slamWarn -= dt;
                    if (slamWarn <= 0)
                    {
                        slamWarn = -1; slamT = SlamEvery;
                        bool hit = (px >= 0 ? 1 : -1) == slamSide;
                        Slammed?.Invoke(slamSide, hit);
                        if (hit)
                        {
                            hearts--;
                            if (hearts <= 0) { End(false, "Boss'un yumruğu seni ezdi. Kırmızı uyarıda öbür şeride kaç."); return; }
                        }
                    }
                }
            }

            // ateş
            fireT += dt;
            float interval = 1f / Rate;
            while (fireT >= interval)
            {
                fireT -= interval;
                var w = W;
                float gx = px + 0.35f, aim = Aim(gx);
                for (int k = 0; k < w.pellets; k++)
                {
                    float off = w.pellets > 1 ? (k - (w.pellets - 1) / 2f) * w.spread : 0;
                    var b = new Bullet { x = gx, z = dist + 0.8f, vx = aim + off * BulletSpeed, startZ = dist + 0.8f, range = Range, dmg = Dmg };
                    bullets.Add(b);
                    Fired?.Invoke(b);
                }
            }

            StepBullets(dt);
            if (state == ShootState.End) return;   // boss bu karede öldüyse aynı karede kaybetme gelmesin

            // düşmanlar ilerler, oyuncu engellere çarpar
            foreach (var e in ents)
            {
                if (e.dead || e.passed) continue;
                e.flash += dt;
                if (e.kind == Kind.Enemy && e.z - dist < 26) e.z -= e.speed * dt;
                float dz = e.z - dist;
                if (dz > 0.3f) continue;
                e.passed = true;
                if (e.kind == Kind.Gate)
                {
                    if ((e.x < 0) == (px < 0)) Apply(e); // kapı çifti yolu ikiye böler
                }
                else if (Math.Abs(px - e.x) < e.w + 0.2f)
                {
                    e.dead = true;
                    hearts--;
                    PlayerHurt?.Invoke(e);
                    if (hearts <= 0) { End(false, "Canın bitti. Engelleri vur ya da etrafından dolaş."); return; }
                }
            }

            if (state == ShootState.Boss && bossZ - dist < 2f) End(false, "Boss sana ulaştı. Daha güçlü bir silahla gel.");
        }

        /// Hafif otomatik nişan: önündeki en yakın hedefe (kapılar hariç) yan hız verir.
        float Aim(float gx)
        {
            if (state == ShootState.Boss) return -gx / Math.Max(0.1f, (bossZ - dist) / BulletSpeed) * 0.9f;
            Ent best = null;
            float bd = float.MaxValue;
            foreach (var e in ents)
            {
                if (e.dead || e.passed || e.kind == Kind.Gate) continue;
                float dz = e.z - dist;
                if (dz < 0.5f || dz > Range) continue;
                if (Math.Abs(e.x - gx) > 1.2f) continue;
                float d = dz + Math.Abs(e.x - gx) * 3;
                if (d < bd) { bd = d; best = e; }
            }
            if (best == null) return 0;
            float tHit = (best.z - dist) / BulletSpeed;
            return (best.x - gx) / Math.Max(0.05f, tHit);
        }

        void StepBullets(float dt)
        {
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                var b = bullets[i];
                float z0 = b.z;
                b.z += BulletSpeed * dt;
                b.x += b.vx * dt;
                if (state != ShootState.End) HitTest(b, z0);
                if (b.dead || b.z - b.startZ > b.range) bullets.RemoveAt(i);
            }
        }

        void HitTest(Bullet b, float z0)
        {
            Ent best = null;
            foreach (var e in ents)
            {
                if (e.dead || e.passed) continue;
                if (e.z < z0 - 0.4f || e.z > b.z + 0.4f) continue;
                if (Math.Abs(b.x - e.x) > e.w) continue;
                if (best == null || e.z < best.z) best = e;
            }
            if (best != null)
            {
                b.dead = true;
                best.flash = 0;
                if (best.kind == Kind.Gate)
                {
                    best.hits++;
                    if (best.hits % 2 == 0 && best.val < best.valMax) best.val++;
                    EntHit?.Invoke(best);
                    return;
                }
                best.hp -= b.dmg;
                EntHit?.Invoke(best);
                if (best.hp <= 0)
                {
                    best.dead = true;
                    coins += best.coins;
                    EntDestroyed?.Invoke(best);
                    if (best.kind == Kind.Crate && best.weapon > weapon) { weapon = best.weapon; WeaponTaken?.Invoke(weapon); }
                }
                return;
            }
            if (state == ShootState.Boss || bossZ - b.z < 2f)
            {
                if (b.z >= bossZ - 0.5f && z0 <= bossZ + 0.5f && Math.Abs(b.x) < 2.4f && bossHp > 0)
                {
                    b.dead = true;
                    bossHp -= b.dmg;
                    BossHit?.Invoke();
                    if (bossHp <= 0) { bossHp = 0; End(true, null); }
                }
            }
        }

        void Apply(Ent g)
        {
            if (g.stat == Stat.Rate) rateLvl += g.val;
            else if (g.stat == Stat.Damage) dmgLvl += g.val;
            else rangeLvl += g.val;
            GateTaken?.Invoke(g);
        }

        /// Kaybedilen an: koşuda mı, boss'un karşısında mı? Reklamla devam bunu kullanır.
        public ShootState lostAt = ShootState.Ready;

        void End(bool win, string msg)
        {
            if (!win) lostAt = state;
            state = ShootState.End;
            if (win) Won?.Invoke(); else Lost?.Invoke(msg);
        }

        public bool CanRevive => state == ShootState.End && lostAt != ShootState.Ready;

        /// Reklamla kaldığın yerden devam: iki canla sürer (en çok 2 yıldız), hemen öndeki engeller zararsız geçer,
        /// boss geldiyse ilk duruş mesafesine geri itilir. Boss'un kaybettiği can geri gelmez.
        public void Revive()
        {
            if (!CanRevive) return;
            hearts = 2;
            foreach (var e in ents)
                if (!e.dead && !e.passed && e.kind != Kind.Gate && e.z - dist < 4f) e.passed = true;
            slamWarn = -1; slamT = SlamEvery;
            if (lostAt == ShootState.Boss) bossZ = dist + StopGap;
            state = lostAt;
            lostAt = ShootState.Ready;
        }

        /// Basit otomatik pilot: önündeki şeyleri şeritlere göre puanlar ve en iyi şeridi seçer.
        public float AutoSteer()
        {
            // boss uyarısı varken öbür yarıya kaç
            if (state == ShootState.Boss && slamWarn >= 0) return -slamSide * 1.4f;
            float bestX = 0, bestS = float.MinValue;
            float dps = Rate * Dmg * W.pellets * 0.8f;
            for (float x = -2.2f; x <= 2.21f; x += 0.55f)
            {
                float s = -Math.Abs(x - px) * 0.3f;
                foreach (var e in ents)
                {
                    if (e.dead || e.passed) continue;
                    float dz = e.z - dist;
                    if (dz < 0 || dz > 24) continue;
                    bool inLane = Math.Abs(x - e.x) < e.w + (e.kind == Kind.Gate ? 0 : 0.45f);
                    if (!inLane) continue;
                    float near = 1 + (24 - dz) / 12f;
                    if (e.kind == Kind.Gate) s += (e.val + (e.valMax - e.val) * 0.5f) * 6 * near;
                    else if (e.kind == Kind.Crate) s += (e.weapon > weapon ? 30 : 2) * near;
                    else
                    {
                        float t = dz / (Speed + e.speed);
                        bool killable = e.hp <= dps * t && dz < Range + 2;
                        s += killable ? 3 : -40 * near;
                    }
                }
                if (s > bestS) { bestS = s; bestX = x; }
            }
            return bestX;
        }
    }

    public static class ShootLevels
    {
        static Ent Gate(float z, float x, Stat st, int v, int vmax) => new Ent { kind = Kind.Gate, z = z, x = x, w = 1.5f, stat = st, val = v, valMax = vmax };
        static IEnumerable<Ent> Gates(float z, Stat ls, int lv, Stat rs, int rv)
        {
            yield return Gate(z, -1.5f, ls, lv, Math.Max(lv, 0) + 4);
            yield return Gate(z, 1.5f, rs, rv, Math.Max(rv, 0) + 4);
        }
        static Ent Crate(float z, float x, int hp, int weapon) => new Ent { kind = Kind.Crate, z = z, x = x, w = 0.75f, hp = hp, maxHp = hp, weapon = weapon, coins = 5 };
        static Ent Barrel(float z, float x, int hp) => new Ent { kind = Kind.Barrel, z = z, x = x, w = 0.7f, hp = hp, maxHp = hp, coins = 2 };
        static Ent Enemy(float z, float x, int hp, float speed = 1.2f) => new Ent { kind = Kind.Enemy, z = z, x = x, w = 0.45f, hp = hp, maxHp = hp, speed = speed, coins = 1 };
        static IEnumerable<Ent> Wave(float z, int n, int hp)
        {
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0 : -2.2f + 4.4f * i / (n - 1);
                yield return Enemy(z + (i % 2) * 0.8f, x, hp);
            }
        }

        static ShootSim Make(int level, float end, int boss, float bossSpeed, params object[] parts)
        {
            var l = new List<Ent>();
            foreach (var p in parts)
            {
                if (p is Ent e) l.Add(e);
                else if (p is IEnumerable<Ent> many) l.AddRange(many);
            }
            return new ShootSim(level, end, boss, bossSpeed, l);
        }

        static readonly Func<ShootSim>[] Defs =
        {
            () => Make(0, 78, 45, 1.2f,
                Gates(10, Stat.Rate, 2, Stat.Range, -2),
                Barrel(18, -2f, 4), Barrel(18, 2f, 4),
                Crate(27, 0, 5, 1),
                Enemy(36, -1.5f, 3), Enemy(37, 1.5f, 3),
                Gates(46, Stat.Damage, 1, Stat.Rate, -3),
                Wave(55, 3, 4)),
            () => Make(1, 92, 130, 1.5f,
                Gates(10, Stat.Damage, -1, Stat.Rate, 1),
                Wave(18, 2, 3),
                Crate(27, -1.8f, 6, 2), Barrel(27, 1.8f, 10),
                Gates(37, Stat.Range, 3, Stat.Damage, -2),
                Enemy(45, 0, 8),
                Wave(53, 3, 5),
                Gates(62, Stat.Rate, 2, Stat.Damage, 1),
                Barrel(70, -2f, 12), Barrel(70, 2f, 12)),
            () => Make(2, 104, 220, 1.6f,
                Crate(10, 0, 4, 1),
                Gates(18, Stat.Rate, 2, Stat.Range, 2),
                Wave(27, 4, 4),
                Barrel(35, -2f, 15), Crate(35, 2f, 8, 3),
                Gates(45, Stat.Damage, -2, Stat.Rate, -1),
                Wave(53, 5, 6),
                Enemy(61, 0, 20),
                Gates(69, Stat.Damage, 1, Stat.Rate, 2),
                Wave(79, 5, 8)),
            () => Make(3, 110, 300, 1.7f,
                Gates(10, Stat.Damage, -1, Stat.Rate, -2),
                Crate(19, -1.8f, 6, 1), Crate(19, 1.8f, 8, 2),
                Wave(28, 5, 4),
                Gates(37, Stat.Rate, 3, Stat.Range, -3),
                Barrel(45, -2f, 20), Barrel(45, 0, 20), Barrel(45, 2f, 20),
                Gates(54, Stat.Damage, 2, Stat.Rate, -2),
                Wave(62, 5, 7),
                Enemy(70, -1.5f, 18), Enemy(70, 1.5f, 18),
                Gates(79, Stat.Rate, 2, Stat.Damage, 1),
                Wave(88, 5, 9)),
            () => Make(4, 116, 520, 1.8f,
                Crate(10, 0, 5, 1),
                Gates(18, Stat.Rate, -2, Stat.Damage, -2),
                Wave(26, 5, 6),
                Crate(34, -1.8f, 9, 3), Barrel(34, 1.8f, 25),
                Gates(43, Stat.Damage, 1, Stat.Range, 2),
                Wave(51, 5, 9),
                Gates(60, Stat.Rate, -3, Stat.Damage, -3),
                Barrel(47, 0, 60), Barrel(72, 0, 60), Barrel(90, 0, 60),
                Enemy(68, 0, 40, 1.2f),
                Wave(76, 5, 10),
                Gates(85, Stat.Damage, 2, Stat.Rate, 3),
                Wave(94, 5, 12)),
            () => Make(5, 126, 750, 1.9f,
                Gates(10, Stat.Rate, 1, Stat.Damage, -1),
                Crate(18, 0, 6, 1),
                Wave(26, 5, 6),
                Crate(34, -1.8f, 9, 2), Crate(34, 1.8f, 14, 3),
                Gates(43, Stat.Damage, -3, Stat.Rate, -3),
                Wave(51, 5, 8),
                Barrel(59, -2f, 30), Barrel(59, 0, 30), Barrel(59, 2f, 30),
                Barrel(48, 0, 60), Barrel(72, 0, 60), Barrel(98, 0, 60),
                Gates(68, Stat.Rate, 2, Stat.Damage, 2),
                Wave(76, 5, 12),
                Enemy(84, -1.5f, 30, 1.2f), Enemy(84, 1.5f, 30, 1.2f),
                Gates(93, Stat.Damage, 3, Stat.Range, 3),
                Wave(102, 5, 14)),
        };

        public const int Total = 30;
        public static int Count => Total;
        public static ShootSim Create(int level)
        {
            if (level < Defs.Length) return Defs[level]();
            if (level % 10 != 9) return Generate(level, 0);
            // dev boss bölümü: bir önceki bölümün bossundan en az 1.4 kat güçlü olan ilk düzen seçilir
            int prev = Create(level - 1).bossMax;
            ShootSim best = null;
            for (int salt = 0; salt < 40; salt++)
            {
                var g = Generate(level, salt);
                if (g.bossMax >= prev * 1.4f) return g;
                if (best == null || g.bossMax > best.bossMax) best = g;
            }
            return best;
        }

        /// 7-20. bölümler: tohumdan üretilir. Engellerin canı ölçeklenir; boss'un canı, otomatik pilotun
        /// boss'a verebildiği hasarın bir oranına ayarlanır. Pilot canlı çıkamazsa engeller yumuşatılıp yeniden denenir.
        static ShootSim Generate(int level, int salt)
        {
            int k = level - Defs.Length;          // 0..13
            float hpScale = 1f;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                var probe = Layout(level, k, hpScale, 1_000_000, salt);
                probe.Begin();
                float px = 0;
                int startHp = probe.bossHp;
                for (int i = 0; i < 60 * 150 && probe.state != ShootState.End; i++)
                {
                    px += (probe.AutoSteer() - px) * 0.2f;
                    probe.px = Math.Max(-ShootSim.MaxX, Math.Min(ShootSim.MaxX, px));
                    probe.Step(1f / 60f);
                }
                if (probe.hearts >= 2)
                {
                    int dealt = startHp - probe.bossHp;
                    float ratio = 0.55f + 0.27f * k / (Total - Defs.Length - 1f) + (level % 10 == 9 ? 0.05f : 0);   // 0.55 → 0.82 (+0.05 devde)
                    return Layout(level, k, hpScale, Math.Max(40, (int)(dealt * ratio)), salt);
                }
                hpScale *= 0.8f;
            }
            return Layout(level, k, hpScale, 200, salt);
        }

        static ShootSim Layout(int level, int k, float hpScale, int bossHp, int salt)
        {
            var r = new Random(level * 9173 + 5 + salt * 104729);
            var l = new List<Ent>();
            int H(float v) => Math.Max(2, (int)Math.Round(v * hpScale));
            float end = (104 + Math.Min(k, 16) * 4) * (level % 10 == 9 ? 1.35f : 1f);   // dev boss bölümü daha uzun
            int weaponsGiven = 0;
            Stat RandStat() => (Stat)r.Next(3);
            float z = 10;
            int step = 0;
            while (z < end - 22)
            {
                int kind = step % 6;
                switch (kind)
                {
                    case 0:
                    case 3:
                    {
                        // kapı çifti: biri eksiden başlayan (vurarak düzeltilebilir), diğeri artı
                        int bad = -(1 + r.Next(2 + k / 4)), good = 1 + r.Next(2 + k / 5);
                        bool leftGood = r.Next(2) == 0;
                        foreach (var g in Gates(z, RandStat(), leftGood ? good : bad, RandStat(), leftGood ? bad : good)) l.Add(g);
                        break;
                    }
                    case 1:
                    {
                        if (weaponsGiven < 3 && (step < 6 || r.NextDouble() < 0.5))
                        {
                            weaponsGiven++;
                            int w = Math.Min(3, weaponsGiven + (k > 6 ? 1 : 0));
                            float x = r.Next(2) == 0 ? -1.8f : 1.8f;
                            l.Add(Crate(z, x, H(5 + w * 3 + k * 0.5f), w));
                            l.Add(Barrel(z, -x, H(10 + k * 1.2f)));
                        }
                        else foreach (var e in Wave(z, 4, H(5 + k * 0.9f))) l.Add(e);
                        break;
                    }
                    case 2:
                        foreach (var e in Wave(z, 3 + r.Next(3), H(4 + k * 0.8f))) l.Add(e);
                        break;
                    case 4:
                        if (k >= 2 && r.NextDouble() < 0.6) { l.Add(Barrel(z, 0, 60)); l.Add(Barrel(z, -2f, H(12 + k))); }
                        else { l.Add(Enemy(z, -1.5f, H(12 + k * 2), 1.2f)); l.Add(Enemy(z, 1.5f, H(12 + k * 2), 1.2f)); }
                        break;
                    case 5:
                        foreach (var e in Wave(z, 5, H(6 + k))) l.Add(e);
                        break;
                }
                // ortaya düzenli çelik variller: yerinde duran oyuncu kazanamaz, hareket şart
                if (step % 3 == 2) l.Add(Barrel(z + 4.2f, 0, 70 + k * 12));
                step++;
                z += 8 + (float)r.NextDouble() * 2;
            }
            return new ShootSim(level, end, bossHp, 1.6f + k * 0.03f, l);
        }
    }
}
