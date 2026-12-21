using UnityEngine;

namespace FlyZone.Hangar.Cameras
{
    /// <summary>The bench's small noises, synthesised, so no audio files are needed: ratchet, click, thud and a "no".</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class WorkshopSound : MonoBehaviour
    {
        const int Rate = 44100;
        AudioSource source;
        AudioClip tick, click, thud, wrong;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            tick = Clip("Ratchet", Tick());
            click = Clip("Click", Click());
            thud = Clip("Thud", Thud());
            wrong = Clip("Wrong", Wrong());
        }

        public void PlayTick() => Play(tick, .35f);
        public void PlayClick() => Play(click, .8f);
        public void PlayThud() => Play(thud, .7f);
        public void PlayWrong() => Play(wrong, .5f);

        void Play(AudioClip clip, float volume)
        {
            if (source != null && clip != null) source.PlayOneShot(clip, volume);
        }

        static AudioClip Clip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // Decaying tones (Hz, seconds to fade to a third, level) with a little noise at the start.
        internal static float[] Strike(float seconds, float noise, params (float hz, float fade, float level)[] tones)
        {
            var samples = new float[(int)(seconds * Rate)];
            uint seed = 2463534242;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate, value = 0;
                foreach (var (hz, fade, level) in tones) value += Mathf.Sin(2 * Mathf.PI * hz * t) * Mathf.Exp(-t / fade) * level;
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                value += (seed / (float)uint.MaxValue * 2 - 1) * noise * Mathf.Exp(-t / .004f);
                // Fades out fully, so the clip does not end in a click of its own.
                samples[i] = Mathf.Clamp(value * Mathf.Min(1, (samples.Length - i) / (.005f * Rate)), -1, 1);
            }
            return samples;
        }

        internal static float[] Tick() => Strike(.03f, .5f, (2600, .004f, .3f));
        internal static float[] Click() => Strike(.12f, .5f, (1900, .012f, .4f), (3400, .008f, .25f), (420, .02f, .3f));
        internal static float[] Thud() => Strike(.2f, .15f, (120, .05f, .6f), (190, .03f, .25f));
        internal static float[] Wrong() => Strike(.3f, 0, (180, .12f, .4f), (191, .12f, .4f));
    }
}
