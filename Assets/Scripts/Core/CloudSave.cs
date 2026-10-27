using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace RO
{
    /// Tüm ilerlemenin tek paketi: anahtar → değer, artı kaydedilme zamanı.
    /// Biçim: her satır "anahtar\tdeğer"; ilk satır "@savedAt\t<unix ms>". Değerlerde sekme/satır sonu olmaz.
    public class SaveSnapshot
    {
        public readonly Dictionary<string, string> values = new Dictionary<string, string>();
        public long savedAt;

        static readonly string[] GameIds = { "pin", "run", "shoot", "sort", "bee", "war" };
        public const int MaxLevels = 30;

        /// Anahtar bulutta "büyük olan kazanır" kuralıyla mı birleşir (ilerleme hiç geri gitmez)?
        public static bool IsMonotonic(string key) => key.StartsWith("prog_") || key.StartsWith("stars_") || key == "townWelcome" || key == "supporter" || key == "supThanks" || key == "shootGun" || key.StartsWith("chest_") || key.StartsWith("bossset_");

        public static IEnumerable<string> IntKeys()
        {
            yield return "coins";
            yield return "partyN";
            yield return "tabuN";
            yield return "warLong";
            yield return "shootGun";
            yield return "townWelcome";
            // destek satın alımı bir kez yapılır ve hiç geri alınmaz; teşekkür altını da yalnızca bir kez verilir
            yield return "supporter";
            yield return "supThanks";
            // giriş serisi (en yeni kayıt kazanır)
            yield return "dailyDay";
            yield return "dailyLast";
            for (int w = 0; w < 3; w++) yield return "bossset_" + w;
            foreach (var g in GameIds)
            {
                yield return "prog_" + g;
                yield return "chest_" + g;
                for (int i = 0; i < MaxLevels; i++) yield return "stars_" + g + "_" + i;
            }
        }

        public static IEnumerable<string> StringKeys() { yield return "village"; yield return "quests"; yield return "heroSkin"; }

        /// Yerel PlayerPrefs'ten paket oluşturur (yalnızca var olan anahtarlar).
        public static SaveSnapshot FromPrefs(long savedAt)
        {
            var s = new SaveSnapshot { savedAt = savedAt };
            foreach (var k in IntKeys()) if (PlayerPrefs.HasKey(k)) s.values[k] = PlayerPrefs.GetInt(k).ToString(CultureInfo.InvariantCulture);
            foreach (var k in StringKeys()) if (PlayerPrefs.HasKey(k)) s.values[k] = PlayerPrefs.GetString(k);
            return s;
        }

        public void ToPrefs()
        {
            foreach (var k in IntKeys())
                if (values.TryGetValue(k, out var v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)) PlayerPrefs.SetInt(k, n);
            foreach (var k in StringKeys())
                if (values.TryGetValue(k, out var v)) PlayerPrefs.SetString(k, v);
            PlayerPrefs.Save();
        }

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append("@savedAt\t").Append(savedAt.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var kv in values.OrderBy(k => k.Key, StringComparer.Ordinal))
                sb.Append(kv.Key).Append('\t').Append(kv.Value).Append('\n');
            return sb.ToString();
        }

        public static SaveSnapshot Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var s = new SaveSnapshot();
            foreach (var line in text.Split('\n'))
            {
                int tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                string k = line.Substring(0, tab), v = line.Substring(tab + 1);
                if (k == "@savedAt") long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out s.savedAt);
                else s.values[k] = v;
            }
            return s;
        }

        /// İki cihazın paketini birleştirir: ilerleme, yıldız ve destekte büyük olan, altın/kasabada en yeni kayıt kazanır.
        public static SaveSnapshot Merge(SaveSnapshot local, SaveSnapshot remote)
        {
            if (remote == null) return local;
            if (local == null) return remote;
            var newer = remote.savedAt > local.savedAt ? remote : local;
            var older = ReferenceEquals(newer, remote) ? local : remote;
            var m = new SaveSnapshot { savedAt = Math.Max(local.savedAt, remote.savedAt) };
            foreach (var k in local.values.Keys.Union(remote.values.Keys))
            {
                bool inL = local.values.TryGetValue(k, out var lv), inR = remote.values.TryGetValue(k, out var rv);
                if (IsMonotonic(k))
                {
                    int a = inL && int.TryParse(lv, out var x) ? x : 0, b = inR && int.TryParse(rv, out var y) ? y : 0;
                    m.values[k] = Math.Max(a, b).ToString(CultureInfo.InvariantCulture);
                }
                else if (newer.values.TryGetValue(k, out var nv)) m.values[k] = nv;
                else m.values[k] = older.values[k];
            }
            return m;
        }

        public bool SameAs(SaveSnapshot o) =>
            o != null && values.Count == o.values.Count && values.All(kv => o.values.TryGetValue(kv.Key, out var v) && v == kv.Value);
    }

    /// Bulut deposu: iPhone'da iCloud anahtar-değer deposu, editörde yerel bir dosya, diğer yerlerde kapalı.
    public interface ICloudStore
    {
        string Name { get; }
        bool Available { get; }
        string Get(string key);
        void Set(string key, string value);
    }

    public class NullCloud : ICloudStore
    {
        public string Name => "yok";
        public bool Available => false;
        public string Get(string key) => null;
        public void Set(string key, string value) { }
    }

    /// Editörde ve testlerde iCloud'un yerine geçer: bir dosyayı "bulut" gibi kullanır.
    public class FileCloud : ICloudStore
    {
        readonly string path;
        public FileCloud(string path) { this.path = path; }
        public string Name => "yerel dosya";
        public bool Available => true;
        public string Get(string key) => System.IO.File.Exists(path + "." + key) ? System.IO.File.ReadAllText(path + "." + key) : null;
        public void Set(string key, string value) => System.IO.File.WriteAllText(path + "." + key, value);
    }

#if UNITY_IOS && !UNITY_EDITOR
    /// NSUbiquitousKeyValueStore köprüsü (Assets/Plugins/iOS/CloudKVS.mm).
    public class ICloudStoreIos : ICloudStore
    {
        [DllImport("__Internal")] static extern void _RO_KVS_Set(string key, string value);
        [DllImport("__Internal")] static extern string _RO_KVS_Get(string key);
        [DllImport("__Internal")] static extern bool _RO_KVS_Available();
        public string Name => "iCloud";
        public bool Available => _RO_KVS_Available();
        public string Get(string key) => _RO_KVS_Get(key);
        public void Set(string key, string value) => _RO_KVS_Set(key, value);
    }
#endif

    /// Otomatik eşitleme: açılışta ve öne gelişte buluttan çeker ve birleştirir; değişiklik olunca birkaç saniyede bir,
    /// arka plana geçerken de hemen gönderir.
    public class CloudSync : MonoBehaviour
    {
        public const string Key = "save_v1";
        public static CloudSync I;
        public ICloudStore store;
        public string Status { get; private set; } = "";
        public event Action Pulled;

        SaveSnapshot lastPushed;
        float checkT;

        public static ICloudStore DefaultStore()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return new ICloudStoreIos();
#elif UNITY_EDITOR
            return new FileCloud(System.IO.Path.Combine(Application.persistentDataPath, "cloud_mock"));
#else
            return new NullCloud();
#endif
        }

        void Awake()
        {
            I = this;
            if (store == null) store = DefaultStore();
            Pull();
        }

        long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        /// Buluttaki paketi yerelle birleştirip PlayerPrefs'e yazar. İlerleme değiştiyse Pulled olayı tetiklenir.
        public void Pull()
        {
            if (!store.Available) { Status = "Bulut kapalı"; return; }
            var local = SaveSnapshot.FromPrefs(PlayerPrefs.GetString("savedAt", "0") is var s && long.TryParse(s, out var t) ? t : 0);
            var remote = SaveSnapshot.Parse(store.Get(Key));
            var merged = SaveSnapshot.Merge(local, remote);
            bool changed = !merged.SameAs(local);
            if (changed) { merged.ToPrefs(); PlayerPrefs.SetString("savedAt", merged.savedAt.ToString(CultureInfo.InvariantCulture)); PlayerPrefs.Save(); }
            if (remote == null || !merged.SameAs(remote)) Push(merged);
            lastPushed = merged;
            Status = store.Name + " ile eşitlendi";
            if (changed) Pulled?.Invoke();
        }

        void Push(SaveSnapshot s)
        {
            store.Set(Key, s.Serialize());
            lastPushed = s;
        }

        /// Yerelde değişiklik varsa zaman damgasıyla buluta gönderir.
        public void PushIfChanged()
        {
            if (!store.Available) return;
            var cur = SaveSnapshot.FromPrefs(0);
            if (lastPushed != null && cur.SameAs(lastPushed)) return;
            cur.savedAt = Now;
            PlayerPrefs.SetString("savedAt", cur.savedAt.ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
            Push(cur);
        }

        void Update()
        {
            checkT += Time.unscaledDeltaTime;
            if (checkT >= 4f) { checkT = 0; PushIfChanged(); }
        }

        void OnApplicationPause(bool paused) { if (paused) PushIfChanged(); else Pull(); }
        void OnApplicationQuit() => PushIfChanged();
    }
}
