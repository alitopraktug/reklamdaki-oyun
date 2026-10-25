using System;
using System.Linq;
using System.Text;
using RO;
using RO.Bee;
using RO.Run;
using RO.Shoot;
using UnityEditor;
using UnityEngine;

/// Para kazanma: her şey ücretsiz, ödüllü reklam isteğe bağlı, tek seferlik destek satın alımı;
/// izin (KVKK/GDPR, iOS ATT) kuralları, bulut kaydı ve reklamla "kaldığın yerden devam".
public static class SupportVerify
{
    [MenuItem("Reklamdaki Oyun/Destek ve reklamları doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0;
        void Check(string n, bool ok) { if (!ok) bad++; sb.AppendLine($"VERIFY support {n}: {(ok ? "OK" : "FAIL")}"); }
        const int day = 2000;

        // izin
        var s = new SupportSim();
        Check("first launch: consent unknown, ads SDK not started", s.NeedsConsent && !s.CanInitAds && s.NeedsAd);
        Check("reward button shown before consent (tap opens consent)", s.CanOffer(Reward.Bonus, day, true, false));
        Check("no reward button where ads are not set up", !s.CanOffer(Reward.Bonus, day, false, true));
        s.ChooseConsent(false);
        Check("non-personalized: SDK may start, not personalized", s.CanInitAds && !s.Personalized && !s.ShouldAskAtt);
        Check("after consent the button waits for a loaded ad", !s.CanOffer(Reward.Bonus, day, true, false) && s.CanOffer(Reward.Bonus, day, true, true));
        s.ChooseConsent(true);
        s.att = Att.NotNeeded;
        Check("personalized on Android", s.Personalized && !s.ShouldAskAtt);
        s.att = Att.NotDetermined;
        Check("iOS: ask ATT before personalizing", s.ShouldAskAtt && !s.Personalized);
        s.att = Att.Denied;
        Check("iOS: ATT denied means non-personalized", !s.Personalized && !s.ShouldAskAtt);
        s.att = Att.Authorized;
        Check("iOS: ATT allowed means personalized", s.Personalized);
        Check("ATT status mapping", AttBridge.FromIos(0) == Att.NotDetermined && AttBridge.FromIos(1) == Att.Denied && AttBridge.FromIos(2) == Att.Denied && AttBridge.FromIos(3) == Att.Authorized);

        // ödüller
        s = new SupportSim { consent = Consent.NonPersonalized };
        Check("double coins gives the win reward once", s.Grant(Reward.DoubleCoins, day, 55) == 55 && s.Grant(Reward.DoubleCoins, day, 55) == 0 && !s.CanOffer(Reward.DoubleCoins, day, true, true));
        Check("continue once per attempt", s.CanOffer(Reward.Continue, day, true, true) && s.Grant(Reward.Continue, day) == 0 && s.continueUsed && !s.CanOffer(Reward.Continue, day, true, true));
        s.LevelStarted();
        Check("new attempt gives continue and double back", s.CanOffer(Reward.Continue, day, true, true) && s.CanOffer(Reward.DoubleCoins, day, true, true));
        int got = 0;
        for (int i = 0; i < 8; i++) got += s.Grant(Reward.Bonus, day);
        Check($"daily bonus capped ({got} coins from 8 taps)", got == SupportSim.BonusCoins * SupportSim.BonusPerDay && s.BonusLeft(day) == 0 && !s.CanOffer(Reward.Bonus, day, true, true));
        Check("bonus comes back the next day", s.BonusLeft(day + 1) == SupportSim.BonusPerDay && s.Grant(Reward.Bonus, day + 1) == SupportSim.BonusCoins && s.BonusLeft(day + 1) == SupportSim.BonusPerDay - 1);
        Check("day number changes at local midnight", SupportSim.Day(new DateTime(2026, 10, 25, 23, 59, 0)) + 1 == SupportSim.Day(new DateTime(2026, 10, 26, 0, 1, 0)));

        // destek satın alımı
        s = new SupportSim();
        Check("wrong product does nothing", s.Purchased("baska.urun") == 0 && !s.supporter);
        Check($"purchase makes supporter and gives {SupportSim.ThanksCoins} coins", s.Purchased(SupportSim.ProductId) == SupportSim.ThanksCoins && s.supporter);
        Check("restore does not give the thank-you coins again", s.Purchased(SupportSim.ProductId) == 0 && s.supporter);
        Check("supporter: no ads, no consent prompt, SDK never started", !s.NeedsAd && !s.NeedsConsent && !s.CanInitAds);
        Check("supporter gets rewards even without an ad network", s.CanOffer(Reward.Bonus, day, false, false) && s.CanOffer(Reward.Continue, day, false, false));
        Check("supporter rewards still follow the limits", s.Grant(Reward.Continue, day) == 0 && !s.CanOffer(Reward.Continue, day, false, false));

        // bulut: destek hiç geri gitmez, izin ve bonus sayacı cihazda kalır
        SaveSnapshot Snap(long at, params (string k, string v)[] kv)
        {
            var x = new SaveSnapshot { savedAt = at };
            foreach (var (k, v) in kv) x.values[k] = v;
            return x;
        }
        var oldPhone = Snap(1000, ("supporter", "1"), ("supThanks", "1"), ("coins", "500"));
        var newPhone = Snap(2000, ("supporter", "0"), ("coins", "20"));
        var m = SaveSnapshot.Merge(oldPhone, newPhone);
        Check("purchase syncs to the other phone", m.values["supporter"] == "1" && m.values["supThanks"] == "1" && m.values["coins"] == "20");
        Check("purchase keys are in the cloud save", SaveSnapshot.IntKeys().Contains("supporter") && SaveSnapshot.IntKeys().Contains("supThanks"));
        Check("consent and bonus counter stay on this device", !SaveSnapshot.IntKeys().Intersect(Monetize.LocalKeys).Any() && !RO.Settings.Keys.Intersect(Monetize.LocalKeys).Any());

        // metinler: hiçbir yerde "kilit" ya da "tam sürüm" yok, izin ekranında ret kabul kadar kolay
        string all = SupportPanel.Pitch + SupportPanel.Perks + ConsentPanel.Explain;
        Check("texts say everything is free", SupportPanel.Pitch.Contains("ücretsiz") && !all.Contains("kilit") && !all.ToLowerInvariant().Contains("tam sürüm"));
        Check("consent text names the ad partner and the data", ConsentPanel.Explain.Contains("LevelPlay") && ConsentPanel.Explain.Contains("IP"));
        Check("editor uses fake ads and store", AdsConfig.Create() is EditorAds && StoreFactory.Create() is EditorStore);

        // reklamla kaldığın yerden devam. Oyuncu iyi oynuyor ama bölümün bir yerinde bir süre yanlış oynayıp
        // kaybediyor; devam edince yine iyi oynuyor. Devam en az yarısını kurtarmalı, yıldız en çok 2 olmalı.
        float[] windows = { 0.15f, 0.4f, 0.65f };

        int runLost = 0, runRevived = 0, runWins = 0, runStars = 0;
        for (int l = 0; l < RunLevels.Count; l++)
        foreach (var w0 in windows)
        {
            var sim = RunLevels.Create(l);
            bool won = false;
            sim.Won += () => won = true;
            sim.Begin();
            Step(() => sim.state == RunState.End, () =>
            {
                float f = sim.dist / sim.end;
                bool mistake = f >= w0 && f < w0 + 0.25f;
                sim.px = mistake ? -sim.AutoSteer() : sim.AutoSteer();
                sim.Step(1f / 60f);
            });
            if (won) continue;
            runLost++;
            var at = sim.lostAt;
            float dist = sim.dist;
            if (!sim.CanRevive) continue;
            sim.Revive();
            if (sim.state == at && sim.count >= sim.start && sim.dist == dist && !sim.CanRevive) runRevived++;
            Step(() => sim.state == RunState.End, () => { sim.px = sim.AutoSteer(); sim.Step(1f / 60f); });
            if (won) { runWins++; runStars = Math.Max(runStars, sim.Stars); }
        }
        Check($"army run: {runRevived}/{runLost} losses continue where they stopped", runLost > 0 && runRevived == runLost);
        Check($"army run: {runWins}/{runLost} win after continuing, best {runStars} stars", runWins * 2 >= runLost && runStars <= 2);

        int shootLost = 0, shootRevived = 0, shootWins = 0, shootStars = 0, againHearts = 0, againBoss = 0;
        for (int l = 0; l < ShootLevels.Count; l++)
        foreach (var w0 in windows)
        {
            var sim = ShootLevels.Create(l);
            bool won = false;
            sim.Won += () => won = true;
            sim.Begin();
            float px = 0;
            void Play(bool canErr) => Step(() => sim.state == ShootState.End, () =>
            {
                float f = sim.dist / (sim.end - ShootSim.StopGap);
                bool mistake = canErr && f >= w0 && f < w0 + 0.25f;
                float aim = sim.AutoSteer();
                px += ((mistake ? -aim : aim) - px) * 0.2f;
                sim.px = Mathf.Clamp(px, -ShootSim.MaxX, ShootSim.MaxX);
                sim.Step(1f / 60f);
            });
            Play(true);
            if (won) continue;
            shootLost++;
            var at = sim.lostAt;
            if (!sim.CanRevive) continue;
            sim.Revive();
            if (sim.state == at && sim.hearts == 2 && (at != ShootState.Boss || sim.bossZ - sim.dist >= ShootSim.StopGap - 0.01f)) shootRevived++;
            Play(false);
            if (won) { shootWins++; shootStars = Math.Max(shootStars, sim.hearts); }
            else if (sim.lostAt == ShootState.Boss) againBoss++;
            else againHearts++;
        }
        Check($"gun run: {shootRevived}/{shootLost} losses continue with 2 hearts", shootLost > 0 && shootRevived == shootLost);
        Check($"gun run: {shootWins}/{shootLost} win after continuing, best {shootStars} stars (lost again: {againHearts} hearts, {againBoss} boss)", shootWins * 2 >= shootLost && shootStars <= 2);

        // arı: kubbe eksik çizilmiş (sağ ya da sol ayağı açık, ya da iki ayağı da kısa)
        int beeLost = 0, beeRevived = 0, beeWins = 0, beeStars = 0;
        for (int l = 0; l < BeeLevels.Count; l++)
        foreach (var (i0, i1) in new[] { (9, 40), (0, 31), (5, 35) })
        {
            var L = BeeLevels.All[l];
            var sim = new BeeSim(l, L, 7 + l * 3 + i0);
            bool won = false;
            sim.Won += () => won = true;
            for (int i = i0; i <= i1; i++)
            {
                float a2 = Mathf.PI * i / 40f;
                sim.AddPoint(new Vector2(L.hero.x + 62 * Mathf.Cos(a2), L.hero.y - 62 * Mathf.Sin(a2)));
            }
            sim.StartDefense();
            Step(() => sim.state == BeeState.End, () => sim.Step(1f / 60f));
            if (won) continue;
            beeLost++;
            float timer = sim.timer;
            if (!sim.CanRevive) continue;
            sim.Revive();
            if (sim.state == BeeState.Defend && sim.bees.Count == 0 && sim.timer == timer) beeRevived++;
            Step(() => sim.state == BeeState.End, () => sim.Step(1f / 60f));
            if (won) { beeWins++; beeStars = Math.Max(beeStars, sim.Stars); }
        }
        Check($"bee shield: {beeRevived}/{beeLost} losses continue with the bees sent home", beeLost > 0 && beeRevived == beeLost);
        Check($"bee shield: {beeWins}/{beeLost} win after continuing, best {beeStars} stars", beeWins * 2 >= beeLost && beeStars <= 2);

        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }

    static void Step(Func<bool> done, Action step)
    {
        for (int i = 0; i < 60 * 120 && !done(); i++) step();
    }

    [MenuItem("Reklamdaki Oyun/Destekçiliği ve reklam iznini sıfırla")]
    public static void ResetSupport()
    {
        foreach (var k in new[] { "supporter", "supThanks", "ed_bought" }.Concat(Monetize.LocalKeys)) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.Save();
        Debug.Log("Destekçilik, reklam izni ve günlük bonus sıfırlandı.");
    }
}
