using System;
using UnityEngine;

namespace FlyZone.Core
{
    /// <summary>
    /// Pooled 2D player for procedural <see cref="SoundFx"/> clips. Follows <see cref="GameSettings.Volume"/>
    /// live, stays silent at 0, applies slight random pitch per play and prevents the same sound from stacking.
    /// </summary>
    public sealed class SoundFxPlayer : MonoBehaviour
    {
        public const int PoolSize = 8;

        static readonly int KindCount = Enum.GetValues(typeof(SoundFx)).Length;

        readonly SoundFxLimiter limiter = new SoundFxLimiter();
        readonly AudioClip[] clips = new AudioClip[KindCount];
        AudioSource[] sources;
        SoundFx[] slotFx;
        int nextSlot;

        /// <summary>Active scene player, if any.</summary>
        public static SoundFxPlayer Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCurrent() => Current = null;

        /// <summary>Plays <paramref name="fx"/> on <see cref="Current"/>, if one is active.</summary>
        public static bool PlayGlobal(SoundFx fx) => Current != null && Current.Play(fx);

        void OnEnable()
        {
            Current = this;
            GameSettings.Changed += OnVolumeChanged;
        }

        void OnDisable()
        {
            GameSettings.Changed -= OnVolumeChanged;
            if (Current == this) Current = null;
            StopAll();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] == null) continue;
                if (Application.isPlaying) Destroy(clips[i]);
                else DestroyImmediate(clips[i]);
                clips[i] = null;
            }
        }

        /// <summary>Plays <paramref name="fx"/> using <see cref="GameSettings.Volume"/> and unscaled time.</summary>
        public bool Play(SoundFx fx) =>
            isActiveAndEnabled && PlayAt(fx, Time.unscaledTimeAsDouble, GameSettings.Volume);

        internal bool PlayAt(SoundFx fx, double nowSeconds, float masterVolume)
        {
            if (!limiter.TryAcquire(fx, nowSeconds, masterVolume, out float gain, out float pitch))
                return false;

            EnsureSources();
            AudioClip clip = GetClip(fx);
            if (clip == null) return false;

            int slot = PickSlot();
            AudioSource source = sources[slot];
            slotFx[slot] = fx;
            source.clip = clip;
            source.pitch = pitch;
            source.volume = gain;
            source.Play();
            return true;
        }

        internal void StopAll()
        {
            if (sources == null) return;
            for (int i = 0; i < sources.Length; i++)
                if (sources[i] != null) sources[i].Stop();
        }

        void OnVolumeChanged()
        {
            if (sources == null) return;
            float master = GameSettings.Volume;
            for (int i = 0; i < sources.Length; i++)
            {
                AudioSource source = sources[i];
                if (source == null) continue;
                if (master <= 0f)
                {
                    source.volume = 0f;
                    source.Stop();
                }
                else if (source.isPlaying)
                {
                    source.volume = SoundFxSynth.EffectiveVolume(slotFx[i], master);
                }
            }
        }

        void EnsureSources()
        {
            if (sources != null) return;
            sources = new AudioSource[PoolSize];
            slotFx = new SoundFx[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.ignoreListenerVolume = true;
                source.hideFlags = HideFlags.DontSave;
                sources[i] = source;
            }
        }

        int PickSlot()
        {
            for (int i = 0; i < sources.Length; i++)
            {
                int idx = (nextSlot + i) % sources.Length;
                if (!sources[idx].isPlaying)
                {
                    nextSlot = (idx + 1) % sources.Length;
                    return idx;
                }
            }
            int chosen = nextSlot;
            nextSlot = (nextSlot + 1) % sources.Length;
            return chosen;
        }

        AudioClip GetClip(SoundFx fx)
        {
            int idx = (int)fx;
            if (idx < 0 || idx >= clips.Length) return null;
            if (clips[idx] != null) return clips[idx];
            float[] data = SoundFxSynth.Synthesize(fx, SoundFxSynth.DefaultSampleRate, 1f);
            if (data.Length == 0) return null;
            var clip = AudioClip.Create("SFX_" + fx, data.Length, 1, SoundFxSynth.DefaultSampleRate, false);
            clip.SetData(data, 0);
            clips[idx] = clip;
            return clip;
        }
    }
}
