using System.Threading.Tasks;
using UnityEngine;

namespace RO
{
    /// Arka plan müziği: MusicSynth döngüsünü arka planda üretir, hazır olunca yavaşça açar.
    /// Ayardan kapatılınca sesi kısarak durur.
    public class Music : MonoBehaviour
    {
        static Music I;
        const float Volume = 0.3f;
        AudioSource src;
        Task<float[]> rendering;

        public static void Init(GameObject host)
        {
            I = host.AddComponent<Music>();
            I.src = host.AddComponent<AudioSource>();
            I.src.playOnAwake = false;
            I.src.loop = true;
            I.src.volume = 0;
            I.rendering = Task.Run(() => MusicSynth.Render());
        }

        static bool ducked;

        /// Reklam oynarken müziği kısar.
        public static void Duck(bool on) => ducked = on;

        /// Ayar değişince çağrılır; açma/kapama Update'te yumuşakça yapılır.
        public static void Apply()
        {
            if (I != null && I.src.clip != null && Settings.Music && !I.src.isPlaying) I.src.Play();
        }

        void Update()
        {
            if (rendering != null && rendering.IsCompleted)
            {
                if (rendering.Status == TaskStatus.RanToCompletion)
                {
                    var clip = AudioClip.Create("music", MusicSynth.Length, 1, MusicSynth.Rate, false);
                    clip.SetData(rendering.Result, 0);
                    src.clip = clip;
                    Apply();
                }
                rendering = null;
            }
            if (src.clip == null) return;
            float target = Settings.Music && !ducked ? Volume : 0;
            src.volume = Mathf.MoveTowards(src.volume, target, Time.unscaledDeltaTime * Volume * 2f);
            if (src.volume <= 0 && src.isPlaying && target <= 0) src.Stop();
        }
    }
}
