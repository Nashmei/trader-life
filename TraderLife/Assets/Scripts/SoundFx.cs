// TRADER LIFE - tiny generated sound effects (no audio assets needed).
// Clips are synthesized sine blips created once at runtime.
using UnityEngine;

namespace TraderLife
{
    public static class SoundFx
    {
        private static AudioSource _source;
        private static AudioClip _tap, _coin, _error, _pop;

        private static AudioClip Tone(string name, float freqA, float freqB, float seconds, float volume = 0.35f)
        {
            const int rate = 44100;
            int samples = Mathf.Max(1, (int)(rate * seconds));
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / rate;
                float freq = Mathf.Lerp(freqA, freqB, (float)i / samples);
                float envelope = 1f - (float)i / samples;
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * envelope * volume;
            }
            var clip = AudioClip.Create(name, samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void Ensure()
        {
            if (_source != null) return;
            var go = new GameObject("SoundFx");
            Object.DontDestroyOnLoad(go);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _tap = Tone("tap", 620f, 880f, 0.07f, 0.25f);
            _pop = Tone("pop", 420f, 640f, 0.10f, 0.30f);
            _coin = Tone("coin", 990f, 1560f, 0.18f, 0.32f);
            _error = Tone("error", 220f, 160f, 0.20f, 0.30f);
        }

        private static void Play(AudioClip clip)
        {
            try
            {
                Ensure();
                if (clip != null) _source.PlayOneShot(clip);
            }
            catch (System.Exception) { /* audio must never break gameplay */ }
        }

        public static void Tap() { Ensure(); Play(_tap); }
        public static void Pop() { Ensure(); Play(_pop); }
        public static void Coin() { Ensure(); Play(_coin); }
        public static void Error() { Ensure(); Play(_error); }
    }
}
