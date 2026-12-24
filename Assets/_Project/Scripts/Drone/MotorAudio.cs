using System;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Plays the synthesised motor sound from the drone as a 3D source, following each motor's output. Sound does not run on
    /// the game's clock, so it is held here while the game is paused.
    /// </summary>
    [RequireComponent(typeof(QuadBody), typeof(AudioSource))]
    public sealed class MotorAudio : MonoBehaviour
    {
        public const float DefaultIdleHz = 70f; // TODO(human): tune
        public const float DefaultFullHz = 230f; // TODO(human): tune (14" two-blade props near 6,900 rpm)
        public const float DefaultVolume = 0.8f; // TODO(human): tune
        public const float DefaultNoise = 0.3f; // TODO(human): tune

        /// <summary>Seconds in which the sound fades out when the game pauses, and in again: short, but without a click.</summary>
        internal const float FadeSeconds = 0.08f;

        /// <summary>True while the game's clock stands still (the settings menu in flight). Tests swap it.</summary>
        internal static Func<bool> Paused = () => Time.timeScale == 0f;

        [SerializeField, Min(10f), Tooltip("Blade-pass frequency of a slowly spinning motor (Hz).")]
        private float idleHz = DefaultIdleHz;

        [SerializeField, Min(10f), Tooltip("Blade-pass frequency at full motor output (Hz).")]
        private float fullHz = DefaultFullHz;

        [SerializeField, Range(0f, 1f), Tooltip("Loudness at full output.")]
        private float volume = DefaultVolume;

        [SerializeField, Range(0f, 1f), Tooltip("Air noise relative to the motor tones.")]
        private float noise = DefaultNoise;

        private readonly MotorSoundSynth synth = new MotorSoundSynth();
        private readonly float[] outputs = new float[MotorSoundSynth.MotorCount];
        private readonly float[] shared = new float[MotorSoundSynth.MotorCount];
        private readonly object gate = new object();
        private QuadBody quad;
        private AudioSource source;
        private float fullVolume = 1f, fade = 1f;
        private int sampleRate;

        internal MotorSoundSettings Settings => new MotorSoundSettings(idleHz, fullHz, volume, noise);

        private void Awake() => Init();

        internal void Init()
        {
            quad = GetComponent<QuadBody>();
            source = GetComponent<AudioSource>();
            fullVolume = source.volume;
        }

        private void OnEnable()
        {
            if (source == null) return;
            sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            // A one-second streamed clip that loops forever; the reader callback writes the sound as it plays.
            source.clip = AudioClip.Create("Motors", sampleRate, 1, sampleRate, true, Read);
            source.loop = true;
            source.Play();
        }

        private void OnDisable()
        {
            if (source == null) return;
            source.Stop();
            if (source.clip != null) Destroy(source.clip);
            source.clip = null;
        }

        private void Update()
        {
            lock (gate)
            {
                for (int i = 0; i < shared.Length; i++) shared[i] = quad.MotorOutput(i);
            }

            FollowTheClock(Time.unscaledDeltaTime);
        }

        /// <summary>Fades the sound out and holds it while the game is paused; it goes on where it was.</summary>
        internal void FollowTheClock(float seconds)
        {
            bool paused = Paused();
            if (!paused && fade <= 0f) source.UnPause();
            float before = fade;
            fade = Mathf.MoveTowards(fade, paused ? 0f : 1f, seconds / FadeSeconds);
            if (fade == before) return;
            source.volume = fullVolume * fade;
            if (fade <= 0f) source.Pause();
        }

        // Called by the audio system, off the main thread.
        private void Read(float[] data)
        {
            lock (gate)
            {
                Array.Copy(shared, outputs, outputs.Length);
            }

            synth.Fill(data, 1, sampleRate, outputs, Settings);
        }
    }
}
