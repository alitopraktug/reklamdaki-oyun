using UnityEngine;

namespace RO
{
    /// Cihaza özel ayarlar: müzik, ses efektleri, titreşim ve rehberin görülüp görülmediği.
    /// Bunlar bilerek buluta gitmez; her telefon kendi ses tercihini korur.
    public static class Settings
    {
        public static readonly string[] Keys = { "set_music", "set_sfx", "set_vib", "guideSeen" };

        public static bool Music
        {
            get => PlayerPrefs.GetInt("set_music", 1) == 1;
            set { Set("set_music", value); RO.Music.Apply(); }
        }

        public static bool Sound
        {
            get => PlayerPrefs.GetInt("set_sfx", 1) == 1;
            set => Set("set_sfx", value);
        }

        public static bool Vibration
        {
            get => PlayerPrefs.GetInt("set_vib", 1) == 1;
            set => Set("set_vib", value);
        }

        public static bool GuideSeen
        {
            get => PlayerPrefs.GetInt("guideSeen", 0) == 1;
            set => Set("guideSeen", value);
        }

        static void Set(string key, bool on)
        {
            PlayerPrefs.SetInt(key, on ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    /// Kısa titreşim; ayardan kapatılabilir, masaüstünde hiçbir şey yapmaz.
    public static class Haptics
    {
        public static void Buzz()
        {
            if (!Settings.Vibration) return;
#if UNITY_IOS || UNITY_ANDROID
            Handheld.Vibrate();
#endif
        }
    }
}
