using System;
using System.Linq;
using System.Text;
using RO;
using UnityEditor;
using UnityEngine;

/// Ayarlar, arka plan müziği ve ilk açılış rehberi.
public static class SettingsVerify
{
    [MenuItem("Reklamdaki Oyun/Ayarları ve müziği doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0;
        void Check(string n, bool ok) { if (!ok) bad++; sb.AppendLine($"VERIFY settings {n}: {(ok ? "OK" : "FAIL")}"); }

        // müzik
        var t0 = DateTime.Now;
        var m = MusicSynth.Render();
        double ms = (DateTime.Now - t0).TotalMilliseconds;
        double secs = m.Length / (double)MusicSynth.Rate;
        Check($"music loop length {secs:0.00}s = 8 bars at {MusicSynth.Bpm} bpm", m.Length == MusicSynth.Length && Math.Abs(secs - 8 * 4 * 60 / MusicSynth.Bpm) < 0.01);
        float peak = m.Max(v => Math.Abs(v));
        double rms = Math.Sqrt(m.Average(v => (double)v * v));
        Check($"music not clipping and not silent (peak {peak:0.00}, rms {rms:0.000})", peak <= 0.86f && rms > 0.05);
        Check("music loops without a click", Math.Abs(m[0]) < 0.02f && Math.Abs(m[m.Length - 1]) < 0.02f);
        Check("music has no NaN", !m.Any(float.IsNaN));
        Check("music is the same every time", MusicSynth.Render().SequenceEqual(m));
        int[] scale = { 0, 2, 4, 5, 7, 9, 11 };
        Check("melody stays in C major", MusicSynth.Melody.Where(n => n >= 0).All(n => scale.Contains(n % 12)));
        Check("melody never holds into the next bar", Enumerable.Range(0, MusicSynth.Bars).All(b => MusicSynth.Melody[b * 8] != MusicSynth.Hold));
        Check($"music renders fast ({ms:0} ms)", ms < 1500);

        // ayarlar: kaydedilir, ilk açılışta hepsi açık, buluta gitmez
        var keep = RO.Settings.Keys.Select(k => (k, PlayerPrefs.HasKey(k), PlayerPrefs.GetInt(k))).ToArray();
        RO.Settings.Sound = false; RO.Settings.Vibration = false; RO.Settings.Music = false;
        bool off = !RO.Settings.Sound && !RO.Settings.Vibration && !RO.Settings.Music;
        RO.Settings.Sound = true; RO.Settings.Vibration = true; RO.Settings.Music = true;
        Check("toggles save and load", off && RO.Settings.Sound && RO.Settings.Vibration && RO.Settings.Music);
        foreach (var k in RO.Settings.Keys) PlayerPrefs.DeleteKey(k);
        Check("everything on and guide unseen on first launch", RO.Settings.Sound && RO.Settings.Music && RO.Settings.Vibration && !RO.Settings.GuideSeen);
        Check("settings stay on this device (not in cloud save)", !SaveSnapshot.IntKeys().Intersect(RO.Settings.Keys).Any());
        foreach (var (k, had, v) in keep) { if (had) PlayerPrefs.SetInt(k, v); else PlayerPrefs.DeleteKey(k); }
        PlayerPrefs.Save();

        // rehber
        Check($"guide has {Guide.Pages.Length} pages with text", Guide.Pages.Length == 4 && Guide.Pages.All(p => p.title.Length > 0 && p.text.Length > 20 && p.art.Length > 0));
        var missing = Guide.Pages.SelectMany(p => p.art).Select(a => a.sprite).Where(s => Resources.Load<Sprite>("Art/" + s) == null && Resources.Load<Texture2D>("Art/" + s) == null).ToArray();
        Check("guide pictures exist" + (missing.Length > 0 ? " (missing " + string.Join(", ", missing) + ")" : ""), missing.Length == 0);
        Check("guide text fits the screen", Guide.Pages.All(p => p.title.Split('\n').All(l => l.Length <= 18) && p.text.Length <= 110));

        // bosslar: her oyunun her dünyasında 10. bölüm boss bölümü, 3 kat ödül, resimleri var
        var bossLevels = Enumerable.Range(0, 30).Where(BossView.IsGiant).ToArray();
        Check($"boss levels are 10, 20, 30 ({string.Join(",", bossLevels.Select(l => l + 1))})", bossLevels.SequenceEqual(new[] { 9, 19, 29 }));
        Check("boss level pays 3x", BossView.RewardMul == 3);
        var kinds = Enumerable.Range(0, 30).Select(BossView.For).ToArray();
        bool spritesOk = kinds.All(k => Resources.Load<Sprite>("Art/Enemies/" + k.rest) != null && Resources.Load<Sprite>("Art/Enemies/" + k.a) != null && Resources.Load<Sprite>("Art/Enemies/" + k.b) != null);
        Check($"every boss has pictures and a name ({kinds.Select(k => k.name).Distinct().Count()} bosses)", spritesOk && kinds.All(k => k.name.Length > 2));
        Check("each world has its own boss family", kinds[9].name != kinds[19].name && kinds[19].name != kinds[29].name);
        // dev bosslar bir önceki bölümün bossundan belirgin güçlü (en az 1.4 kat)
        foreach (int lv in new[] { 9, 19, 29 })
        {
            int rp = RO.Run.RunLevels.Create(lv - 1).bossMax, rg = RO.Run.RunLevels.Create(lv).bossMax;
            int sp = RO.Shoot.ShootLevels.Create(lv - 1).bossMax, sg = RO.Shoot.ShootLevels.Create(lv).bossMax;
            Check($"giant boss {lv + 1} stronger: army {rp}->{rg}, gun {sp}->{sg}", rg >= rp * 1.4f && sg >= sp * 1.4f);
        }
        Check("car world: last race of each district is a boss", Enumerable.Range(0, RO.Cars.GarageSim.Events.Length).Where(RO.Cars.GarageSim.IsBoss).SequenceEqual(new[] { 4, 9, 14 }));

        // 7 günlük giriş serisi
        var dl = new DailySim(0, -1);
        int tot = 0;
        for (int d = 100; d < 107; d++) tot += dl.Claim(d);
        Check($"7 days in a row pay {tot}", tot == DailySim.Rewards.Sum() && dl.day == 0 && !dl.Ready(106) && dl.Claim(106) == 0);
        dl = new DailySim(0, -1); dl.Claim(200); dl.Claim(201); dl.Claim(202);
        Check("missing a day restarts the streak", dl.Broken(204) && dl.Slot(204) == 0 && dl.Claim(204) == DailySim.Rewards[0]);
        dl = new DailySim(0, -1); dl.Claim(300); dl.Claim(301);
        Check("streak can be saved once broken", dl.Save(303) && !dl.Broken(303) && dl.Claim(303) == DailySim.Rewards[2] && !dl.Save(303));
        Check("first launch is not a broken streak", !new DailySim(0, -1).Broken(5000));
        Check("daily keys go to the cloud", SaveSnapshot.IntKeys().Contains("dailyDay") && SaveSnapshot.IntKeys().Contains("dailyLast"));
        // yıldız sandığı
        Check("star chest every 15 stars", !StarChest.Ready(14, 0) && StarChest.Ready(15, 0) && !StarChest.Ready(29, 1) && StarChest.Ready(30, 1) && StarChest.Earned(90) == 6);
        Check("chest progress bar", Mathf.Approximately(StarChest.Progress(20, 1), 5 / 15f) && StarChest.Progress(15, 0) == 1);
        Check("opened chests never go back in the cloud", SaveSnapshot.IsMonotonic("chest_pin") && SaveSnapshot.IntKeys().Contains("chest_bee"));

        // günlük görevler
        var q = new QuestSim(900, "");
        Check($"3 quests a day ({string.Join(" / ", q.quests.Select(x => x.text))})", q.quests.Length == 3 && q.quests.Select(x => x.text).Distinct().Count() == 3);
        Check("same quests for everyone on a day", new QuestSim(900, "").quests.Select(x => x.text).SequenceEqual(q.quests.Select(x => x.text)));
        Check("quests change over a week", Enumerable.Range(900, 7).Select(d => string.Join("|", QuestSim.For(d).Select(x => x.text))).Distinct().Count() >= 4);
        for (int i = 0; i < 3; i++) for (int k = 0; k < 10; k++) q.Event(q.quests[i].kind, 1, q.quests[i].game);
        Check("quests complete and cap at goal", Enumerable.Range(0, 3).All(i => q.Done(i) && q.progress[i] == q.quests[i].goal));
        int qr = q.Claim(0) + q.Claim(0) + q.Claim(1) + q.Claim(2);
        Check($"each quest pays once ({qr})", qr == 3 * QuestSim.Reward && q.AllDone && q.ClaimBonus() == QuestSim.AllBonus && q.ClaimBonus() == 0);
        var q2 = new QuestSim(900, q.Serialize());
        Check("quest save roundtrip, resets next day", q2.AllDone && !new QuestSim(901, q.Serialize()).Done(0));
        var gq = new QuestSim(900, "");
        int gi = System.Array.FindIndex(gq.quests, x => x.kind == QuestSim.Kind.WinGame);
        if (gi >= 0) { gq.Event(QuestSim.Kind.WinGame, 1, "baska"); Check("game quest counts only its game", gq.progress[gi] == 0); }
        Check("reward show chest pictures", RewardShow.Chest(false) != null && RewardShow.Chest(true) != null);

        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }
}
