using System.IO;
using System.Text;
using RO;
using UnityEditor;
using UnityEngine;

/// Bulut kaydı: paket biçimi, birleştirme kuralları ve iki cihazlı eşitleme senaryosu (iCloud yerine dosya).
public static class CloudVerify
{
    [MenuItem("Reklamdaki Oyun/Bulut kaydını doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0;
        void Check(string n, bool ok) { if (!ok) bad++; sb.AppendLine($"VERIFY cloud {n}: {(ok ? "OK" : "FAIL")}"); }

        SaveSnapshot Snap(long at, params (string k, string v)[] kv)
        {
            var s = new SaveSnapshot { savedAt = at };
            foreach (var (k, v) in kv) s.values[k] = v;
            return s;
        }

        // biçim
        var a = Snap(1700000000123, ("coins", "120"), ("prog_pin", "5"), ("town", "QUJD+/=|first,door"));
        var p = SaveSnapshot.Parse(a.Serialize());
        Check("serialize roundtrip (base64 '=' and '|' kept)", p.savedAt == a.savedAt && p.SameAs(a));
        Check("garbage parses to empty", SaveSnapshot.Parse("asdf\n\n\tx").values.Count == 0);

        // birleştirme: telefon A eski ama 8. bölümde, telefon B yeni ama 5. bölümde
        var phoneA = Snap(1000, ("coins", "300"), ("prog_pin", "8"), ("stars_pin_3", "3"), ("town", "A"));
        var phoneB = Snap(2000, ("coins", "90"), ("prog_pin", "5"), ("stars_pin_3", "1"), ("stars_run_0", "2"), ("town", "B"));
        var m = SaveSnapshot.Merge(phoneA, phoneB);
        Check("progress never goes back", m.values["prog_pin"] == "8" && m.values["stars_pin_3"] == "3");
        Check("keys from both phones kept", m.values["stars_run_0"] == "2");
        Check("coins and town from newest save", m.values["coins"] == "90" && m.values["town"] == "B" && m.savedAt == 2000);
        Check("merge is symmetric", SaveSnapshot.Merge(phoneB, phoneA).SameAs(m));
        Check("merge with no cloud keeps local", SaveSnapshot.Merge(phoneA, null).SameAs(phoneA));

        // iki cihaz senaryosu: ortak "bulut" dosyası
        string dir = Path.Combine(Path.GetTempPath(), "ro_cloud_test");
        Directory.CreateDirectory(dir);
        var cloud = new FileCloud(Path.Combine(dir, "c"));
        File.Delete(Path.Combine(dir, "c." + CloudSync.Key));
        cloud.Set(CloudSync.Key, phoneA.Serialize());
        var back = SaveSnapshot.Parse(cloud.Get(CloudSync.Key));
        cloud.Set(CloudSync.Key, SaveSnapshot.Merge(back, phoneB).Serialize());
        var final = SaveSnapshot.Parse(cloud.Get(CloudSync.Key));
        Check("two devices converge", final.values["prog_pin"] == "8" && final.values["stars_run_0"] == "2" && final.values["coins"] == "90");

        // gerçek oyun anahtarları paketin içinde mi
        int keys = 0;
        foreach (var _ in SaveSnapshot.IntKeys()) keys++;
        Check($"all game keys tracked ({keys} int keys + town)", keys == 10 + 6 * (SaveSnapshot.MaxLevels + 2));

        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }
}
