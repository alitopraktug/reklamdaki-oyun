using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using RO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Arka planda (pencere açmadan) oyunu oynatıp telefon boyutunda ekran görüntüleri alır: menü, paneller,
/// her oyunun her bölümünün başı, ortası, boss anı ve sonuç ekranı. Görüntüler StoreArt/raw/qa/ altına gider.
/// Komut satırı: -batchmode -executeMethod QaShots.Run   (-nographics olmadan; -quit vermeyin, kendisi kapanır)
/// İsteğe bağlı: -qaOnly pin,run  ile yalnızca bazı bölümler.
[InitializeOnLoad]
public static class QaShots
{
    public const int W = 1080, H = 2340;
    public const string Dir = "StoreArt/raw/qa";
    const string Flag = "qa_running";

    static QaShots()
    {
        if (!SessionState.GetBool(Flag, false)) return;
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredPlayMode)
                new GameObject("QaDriver").AddComponent<QaDriver>();
        };
    }

    /// Editördeki deneme kaydını temizler: ilerleme, altın, kasaba, garaj sıfırlanır; müzik ve ses açılır.
    [MenuItem("Reklamdaki Oyun/Oyuncu kaydını sıfırla")]
    public static void ResetPlayer()
    {
        foreach (var k in SaveSnapshot.IntKeys().Concat(SaveSnapshot.StringKeys()).Concat(Monetize.LocalKeys).Concat(new[] { "savedAt", "ed_bought", "partyN", "tabuN" }))
            PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt("set_music", 1);
        PlayerPrefs.SetInt("set_sfx", 1);
        PlayerPrefs.SetInt("set_vib", 1);
        PlayerPrefs.SetInt("guideSeen", 0);
        PlayerPrefs.Save();
        var cloud = System.IO.Path.Combine(Application.persistentDataPath, "cloud_mock." + CloudSync.Key);
        if (File.Exists(cloud)) File.Delete(cloud);
        Debug.Log("Oyuncu kaydı sıfırlandı; müzik ve ses açık.");
    }

    /// Yarıda kesilen eski turların kapattığı müziği ve sesi geri açar (başka hiçbir şeye dokunmaz).
    public static void SoundOn()
    {
        PlayerPrefs.SetInt("set_music", 1);
        PlayerPrefs.SetInt("set_sfx", 1);
        PlayerPrefs.Save();
    }

    [MenuItem("Reklamdaki Oyun/Ekran görüntüsü turu (arka plan)")]
    public static void Run()
    {
        Directory.CreateDirectory(Dir);
        foreach (var f in Directory.GetFiles(Dir, "*.png")) File.Delete(f);
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        SessionState.SetBool(Flag, true);
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-qaOnly");
        SessionState.SetString("qa_only", i >= 0 && i + 1 < args.Length ? args[i + 1] : "");
        EditorApplication.EnterPlaymode();
    }

    public static void Done(int failures)
    {
        SessionState.SetBool(Flag, false);
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.delayCall += () => EditorApplication.Exit(failures > 0 ? 3 : 0);
    }
}

public class QaDriver : MonoBehaviour
{
    RenderTexture rt;
    Texture2D tex;
    Dictionary<string, string> savedPrefs;
    readonly List<string> log = new List<string>();
    int errors;
    float maxFrameMs;

    void Awake()
    {
        // ses hiçbir zaman hoparlöre gitmesin: dinleyici sessiz ve duraklatılmış, müzik ve efekt ayarı kapalı
        AudioListener.volume = 0;
        AudioListener.pause = true;
        EditorUtility.audioMasterMute = true;
        Scr.Override = new Vector2Int(QaShots.W, QaShots.H);
        // çentikli telefon: üstte 132, altta 102 piksel güvenli alan payı
        Scr.SafeOverride = new Rect(0, 102, QaShots.W, QaShots.H - 102 - 132);
        Application.logMessageReceived += (msg, st, type) =>
        {
            if ((type == LogType.Exception || type == LogType.Error) && !st.Contains("UnityEditor.Search")) { errors++; log.Add("ERROR " + msg + "\n" + st); }
        };
        BackupPrefs();
        PlayerPrefs.SetInt("set_music", 0);
        PlayerPrefs.SetInt("set_sfx", 0);
        string only = SessionState.GetString("qa_only", "");
        // rehber yalnızca menü turunda görünsün; oyun turlarında hiç açılmasın
        PlayerPrefs.SetInt("guideSeen", only.Length == 0 || only.Split(',').Contains("menu") ? 0 : 1);
    }

    IEnumerator Start()
    {
        yield return null; // App.Awake bitsin
        var app = App.I;
        rt = new RenderTexture(QaShots.W, QaShots.H, 24);
        tex = new Texture2D(QaShots.W, QaShots.H, TextureFormat.RGB24, false);
        app.Cam.targetTexture = rt;
        app.Canvas.renderMode = RenderMode.ScreenSpaceCamera;
        app.Canvas.worldCamera = app.Cam;
        app.Canvas.planeDistance = 1f;
        App.LandscapeChanged += on =>
        {
            int w = on ? QaShots.H : QaShots.W, h = on ? QaShots.W : QaShots.H;
            Scr.Override = new Vector2Int(w, h);
            Scr.SafeOverride = new Rect(0, 0, w, h);
            rt = new RenderTexture(w, h, 24);
            tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            app.Cam.targetTexture = rt;
        };

        string only = SessionState.GetString("qa_only", "");
        bool Want(string k) => only.Length == 0 || only.Split(',').Contains(k);

        if (Want("menu")) yield return Menu(app);
        else { var g = FindAnyObjectByType<Guide>(); if (g != null) g.Close(); yield return Wait(1.5f); }
        foreach (var d in app.Games.ToList())
            if (Want(d.id)) yield return Game(app, d);

        RestorePrefs();
        File.WriteAllLines(Path.Combine(QaShots.Dir, "_log.txt"), log.Append($"errors={errors} maxFrameMs={maxFrameMs:0.0}"));
        Debug.Log($"QA DONE errors={errors} maxFrameMs={maxFrameMs:0.0}");
        QaShots.Done(errors);
    }

    void Update()
    {
        AudioListener.volume = 0;
        float ms = Time.unscaledDeltaTime * 1000f;
        if (Time.frameCount > 30 && Time.timeScale == 1) maxFrameMs = Mathf.Max(maxFrameMs, ms);
    }

    void Shot(string name)
    {
        var cam = App.I.Cam;
        cam.targetTexture = rt;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(Path.Combine(QaShots.Dir, name + ".png"), tex.EncodeToPNG());
        log.Add("shot " + name);
    }

    static IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

    static object Field(object o, string name) =>
        o?.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(o);

    IEnumerator Menu(App app)
    {
        yield return Wait(0.4f); Shot("menu_00_splash");
        yield return Wait(2.2f); Shot("menu_01_guide");
        var g = FindAnyObjectByType<Guide>();
        if (g != null) { g.Close(); yield return Wait(0.6f); }
        Shot("menu_02_top");
        var sr = app.Canvas.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
        for (int i = 1; i <= 4; i++)
        {
            sr.verticalNormalizedPosition = 1 - i / 4f;
            yield return Wait(0.3f);
            Shot("menu_03_scroll" + i);
        }
        sr.verticalNormalizedPosition = 1;
        SettingsPanel.Show(app.Canvas.transform); yield return Wait(0.6f); Shot("menu_04_settings");
        SettingsPanel.Open.Close(); yield return Wait(0.5f);
        SupportPanel.Show(app.Canvas.transform); yield return Wait(0.6f); Shot("menu_05_support");
        foreach (var m in FindObjectsByType<Modal>(FindObjectsSortMode.None)) m.Close();
        yield return Wait(0.5f);
        ConsentPanel.Show(app.Canvas.transform, null); yield return Wait(0.6f); Shot("menu_06_consent");
        foreach (var m in FindObjectsByType<Modal>(FindObjectsSortMode.None)) m.Close();
        yield return Wait(0.5f);
        var rs = RewardShow.Play("7. GÜN BÜYÜK ÖDÜL!", 500, true, null);
        yield return Wait(0.8f); Shot("menu_07_reward_a");
        rs.OnPointerDown(null);
        yield return Wait(0.9f); Shot("menu_08_reward_b");
        yield return Wait(2.5f);
    }

    IEnumerator Game(App app, GameDef d)
    {
        if (d.id == "town")
        {
            app.StartGame(d, 0); yield return Wait(1.5f); Shot("town_00");
            var tg = FindAnyObjectByType<RO.Town.TownGame>();
            var ts = (RO.Town.VillageSim)Field(tg, "sim");
            ts.coins = 100000; ts.stars = 999;
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            for (int i = 0; i < 8; i++) for (int l = 0; l < 1 + i % 5; l++) ts.Upgrade(i, now);
            typeof(RO.Town.TownGame).GetMethod("RefreshAll", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(tg, null);
            yield return Wait(0.8f); Shot("town_01_built");
            typeof(RO.Town.TownGame).GetMethod("ShowSkins", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(tg, null);
            yield return Wait(0.6f); Shot("town_02_skins");
            foreach (var mm in FindObjectsByType<Modal>(FindObjectsSortMode.None)) mm.Close();
            yield return Wait(0.4f);
            app.ShowMenu(); yield return Wait(0.8f); yield break;
        }
        if (d.id == "party")
        {
            RO.Party.PartyHub.Show(app.Canvas.transform, d);
            yield return Wait(0.8f); Shot("party_hub");
            RO.Party.PartyHub.CloseOpen();
            yield return Wait(0.4f);
            foreach (var e in RO.Party.PartyCatalog.All)
            foreach (int n in new[] { 2, 4 })
            {
                int g = e.index;
                app.StartGame(d, g * 10 + n);
                yield return Wait(1.2f); Shot($"party_{g}_{n}p_a");
                yield return Wait(3.2f); Shot($"party_{g}_{n}p_b");
                if (g >= 17) { yield return Wait(3.5f); Shot($"party_{g}_{n}p_c_play"); }   // yeni oyunlar: oynanış karesi
            }
            // Tabu: hazır ekranı, kart, tur sonu
            app.StartGame(d, RO.Party.TabuGame.Index * 10 + 6);
            yield return Wait(1.2f); Shot("party_tabu_a_ready");
            var tg = FindAnyObjectByType<RO.Party.TabuGame>();
            var ts = (RO.Party.TabuSim)Field(tg, "sim");
            ts.StartTurn(); yield return Wait(0.6f); Shot("party_tabu_b_card");
            ts.Correct(); ts.Taboo(); ts.FinishTurnNow(); yield return Wait(0.6f); Shot("party_tabu_c_turnend");
            app.ShowMenu(); yield return Wait(0.8f);
            yield break;
        }

        for (int l = 0; l < d.levels; l++)
        {
            string tag = $"{d.id}_{l + 1:00}";
            app.StartGame(d, l);
            yield return Wait(0.75f);
            Shot(tag + "_a_intro");
            yield return Wait(1.6f);
            var cur = Field(app, "current");
            Shot(tag + "_b_start");
            yield return Play(d.id, cur, tag);
        }
        app.ShowMenu();
        yield return Wait(0.8f);
    }

    IEnumerator Play(string id, object cur, string tag)
    {
        var mb = cur as MonoBehaviour;
        float t0 = Time.realtimeSinceStartup;
        bool Timeout(float s) => Time.realtimeSinceStartup - t0 > s;

        if (id == "run" || id == "shoot")
        {
            cur.GetType().GetField("AutoPlay").SetValue(cur, true);
            Time.timeScale = 2.5f;
            var sim = Field(cur, "sim");
            string State() => Field(sim, "state")?.ToString();
            yield return Wait(2.2f); Shot(tag + "_c_mid");
            while (State() != "Boss" && State() != "End" && !Timeout(40)) yield return null;
            if (State() == "Boss") { Time.timeScale = 1; yield return Wait(0.5f); Shot(tag + "_d_boss"); Time.timeScale = 2.5f; }
            while (State() != "End" && !Timeout(60)) yield return null;
            Time.timeScale = 1;
            yield return Wait(1.6f); Shot(tag + "_e_result");
        }
        else if (id == "war")
        {
            // bot: çağ atlar, karışık birlik gönderir, kalabalığa özel saldırı
            // savaş kısa/uzun seçimini bekler: görüntü için kısa savaşı seç
            if (Field(cur, "sim") == null)
                cur.GetType().GetMethod("StartWar", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(cur, new object[] { false });
            var sim = (RO.War.AgeWarSim)Field(cur, "sim");
            Time.timeScale = 3f;
            int n = 0;
            for (float w = 0; w < 9f && sim.state == RO.War.WState.Play; w += Time.unscaledDeltaTime)
            {
                if (sim.CanEvolve) sim.Evolve();
                if (sim.SpecialReady && sim.Population(1) >= 3) sim.UseSpecial();
                if (sim.towers[0][0] == null && sim.gold >= RO.War.AgeWarSim.Towers[sim.age].cost + 40) sim.BuildTower(0);   // görüntüde kule de olsun
                if (sim.Buy(n % 6 < 3 ? 0 : n % 6 < 5 ? 1 : 2)) n++;
                yield return null;
            }
            Time.timeScale = 1;
            yield return Wait(0.3f); Shot(tag + "_c_mid");
        }
        else if (id == "bee")
        {
            var sim = (RO.Bee.BeeSim)Field(cur, "sim");
            var L = sim.L;
            for (int i = 0; i <= 40; i++)
            {
                float a = Mathf.PI * i / 40f;
                sim.AddPoint(new Vector2(L.hero.x + 62 * Mathf.Cos(a), L.hero.y - 62 * Mathf.Sin(a)));
            }
            sim.StartDefense();
            yield return Wait(2.5f); Shot(tag + "_c_mid");
            while (sim.state != RO.Bee.BeeState.End && !Timeout(20)) yield return null;
            yield return Wait(1.6f); Shot(tag + "_e_result");
        }
        else
        {
            yield return Wait(1.5f); Shot(tag + "_c_mid");
        }
    }

    // ------------------------------------------------------------ kullanıcının kaydını koru

    static IEnumerable<string> Keys() =>
        SaveSnapshot.IntKeys().Concat(RO.Settings.Keys).Concat(Monetize.LocalKeys).Concat(new[] { "savedAt", "ed_bought" });

    static string CloudFile => Path.Combine(Application.persistentDataPath, "cloud_mock." + CloudSync.Key);
    string savedCloud;

    // yedek dosyaya da yazılır: tur yarıda kesilirse bir sonraki tur önce bu yedeği geri yükler
    const string BackupFile = "Library/qa_prefs_backup.txt", CloudBackupFile = "Library/qa_cloud_backup.txt";

    void BackupPrefs()
    {
        if (File.Exists(BackupFile))
        {
            savedPrefs = new Dictionary<string, string>();
            foreach (var l in File.ReadAllLines(BackupFile))
            {
                int tab = l.IndexOf('\t');
                if (tab > 0) savedPrefs[l.Substring(0, tab)] = l.Substring(tab + 1);
            }
            savedCloud = File.Exists(CloudBackupFile) ? File.ReadAllText(CloudBackupFile) : null;
            RestorePrefs();
        }
        savedCloud = File.Exists(CloudFile) ? File.ReadAllText(CloudFile) : null;
        savedPrefs = new Dictionary<string, string>();
        foreach (var k in Keys()) if (PlayerPrefs.HasKey(k)) savedPrefs[k] = PlayerPrefs.GetInt(k).ToString();
        foreach (var k in SaveSnapshot.StringKeys().Append("savedAt")) if (PlayerPrefs.HasKey(k)) savedPrefs["s:" + k] = PlayerPrefs.GetString(k);
        File.WriteAllLines(BackupFile, savedPrefs.Select(kv => kv.Key + "\t" + kv.Value));
        if (savedCloud != null) File.WriteAllText(CloudBackupFile, savedCloud);
        else if (File.Exists(CloudBackupFile)) File.Delete(CloudBackupFile);
    }

    void RestorePrefs()
    {
        if (savedCloud != null) File.WriteAllText(CloudFile, savedCloud); else if (File.Exists(CloudFile)) File.Delete(CloudFile);
        foreach (var k in Keys().Concat(SaveSnapshot.StringKeys())) PlayerPrefs.DeleteKey(k);
        foreach (var kv in savedPrefs)
        {
            if (kv.Key.StartsWith("s:")) PlayerPrefs.SetString(kv.Key.Substring(2), kv.Value);
            else if (kv.Key != "savedAt") PlayerPrefs.SetInt(kv.Key, int.Parse(kv.Value));
        }
        PlayerPrefs.Save();
        if (File.Exists(BackupFile)) File.Delete(BackupFile);
        if (File.Exists(CloudBackupFile)) File.Delete(CloudBackupFile);
    }
}
