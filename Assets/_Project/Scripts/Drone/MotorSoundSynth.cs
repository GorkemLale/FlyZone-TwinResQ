using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>Tunables of the synthesised motor sound.</summary>
    public readonly struct MotorSoundSettings
    {
        /// <summary>Blade-pass frequency at the slowest spinning motor (Hz).</summary>
        public readonly float IdleHz;
        /// <summary>Blade-pass frequency at full motor output (Hz).</summary>
        public readonly float FullHz;
        /// <summary>Loudness of all four motors at full output, in [0, 1].</summary>
        public readonly float Volume;
        /// <summary>Air noise relative to the tones, in [0, 1].</summary>
        public readonly float Noise;

        public MotorSoundSettings(float idleHz, float fullHz, float volume, float noise)
        {
            IdleHz = idleHz;
            FullHz = fullHz;
            Volume = volume;
            Noise = noise;
        }
    }

    /// <summary>
    /// Mono motor sound from the four motor outputs: one buzzing tone per motor at the propeller blade-pass
    /// frequency, slightly detuned so the motors beat against each other, plus some air noise. Changes are
    /// ramped across each buffer, so a new throttle never clicks. Plain C# and deterministic for tests.
    /// </summary>
    public sealed class MotorSoundSynth
    {
        public const int MotorCount = 4;

        // Small per-motor detune: real motors never spin at exactly the same speed.
        private static readonly float[] Detune = { 0f, 0.013f, -0.009f, 0.021f };
        // Harmonic weights of the blade buzz (fundamental, 2nd, 3rd); they sum to 1, so a tone stays within ±1.
        private const float H1 = 0.6f, H2 = 0.27f, H3 = 0.13f;
        private const float NoiseCutoff = 0.08f; // one-pole low-pass coefficient: a soft rush, not a hiss

        private readonly float[] phase = new float[MotorCount];
        private readonly float[] level = new float[MotorCount];
        private readonly float[] frequency = new float[MotorCount];
        private uint noiseState = 0x9E3779B9u;
        private float noiseLow;
        private bool started;

        /// <summary>Blade-pass frequency of motor <paramref name="index"/> at <paramref name="output"/> (thrust ∝ rpm², so √output).</summary>
        public static float Frequency(float output, int index, MotorSoundSettings settings)
        {
            float speed = Mathf.Sqrt(Mathf.Clamp01(float.IsFinite(output) ? output : 0f));
            return Mathf.Lerp(settings.IdleHz, settings.FullHz, speed) * (1f + Detune[index & 3]);
        }

        /// <summary>Loudness of one motor at <paramref name="output"/>, in [0, 1]: it grows quickly from a stop.</summary>
        public static float Level(float output)
        {
            return Mathf.Pow(Mathf.Clamp01(float.IsFinite(output) ? output : 0f), 0.6f);
        }

        /// <summary>
        /// Fills <paramref name="data"/> (interleaved, <paramref name="channels"/> per frame) with the sound of
        /// motors whose outputs move from the last call's values to <paramref name="outputs"/> over the buffer.
        /// </summary>
        public void Fill(float[] data, int channels, int sampleRate, float[] outputs, MotorSoundSettings settings)
        {
            if (data == null || data.Length == 0) return;
            channels = Mathf.Max(1, channels);
            int frames = data.Length / channels;
            if (sampleRate <= 0 || frames == 0 || outputs == null)
            {
                System.Array.Clear(data, 0, data.Length);
                return;
            }

            var targetLevel = new float[MotorCount];
            var targetFrequency = new float[MotorCount];
            float meanTarget = 0f;
            for (int m = 0; m < MotorCount; m++)
            {
                float output = m < outputs.Length ? outputs[m] : 0f;
                targetLevel[m] = Level(output);
                targetFrequency[m] = Frequency(output, m, settings);
                meanTarget += targetLevel[m] / MotorCount;
            }

            if (!started)
            {
                // The first buffer starts from silence at the target pitch.
                System.Array.Copy(targetFrequency, frequency, MotorCount);
                started = true;
            }

            float volume = Mathf.Clamp01(settings.Volume);
            float noise = Mathf.Clamp01(settings.Noise);
            float meanStart = 0f;
            for (int m = 0; m < MotorCount; m++) meanStart += level[m] / MotorCount;

            float twoPiOverRate = 2f * Mathf.PI / sampleRate;
            for (int f = 0; f < frames; f++)
            {
                float k = (f + 1f) / frames;
                float sum = 0f;
                for (int m = 0; m < MotorCount; m++)
                {
                    float hz = Mathf.Lerp(frequency[m], targetFrequency[m], k);
                    float amp = Mathf.Lerp(level[m], targetLevel[m], k);
                    phase[m] += hz * twoPiOverRate;
                    if (phase[m] > 2f * Mathf.PI) phase[m] -= 2f * Mathf.PI;
                    float p = phase[m];
                    sum += amp * (H1 * Mathf.Sin(p) + H2 * Mathf.Sin(2f * p) + H3 * Mathf.Sin(3f * p));
                }

                noiseLow += NoiseCutoff * (NextNoise() - noiseLow);
                float air = noise * Mathf.Lerp(meanStart, meanTarget, k) * noiseLow * 2f;
                float sample = Mathf.Clamp(volume * (sum / MotorCount * (1f - noise * 0.5f) + air * 0.5f), -1f, 1f);
                for (int c = 0; c < channels; c++) data[f * channels + c] = sample;
            }

            System.Array.Copy(targetLevel, level, MotorCount);
            System.Array.Copy(targetFrequency, frequency, MotorCount);
        }

        // xorshift32 white noise in [-1, 1].
        private float NextNoise()
        {
            noiseState ^= noiseState << 13;
            noiseState ^= noiseState >> 17;
            noiseState ^= noiseState << 5;
            return noiseState / (float)uint.MaxValue * 2f - 1f;
        }
    }
}
