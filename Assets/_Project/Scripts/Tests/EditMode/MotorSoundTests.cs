using FlyZone.Drone;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    /// <summary>Issue #97: procedural motor sound.</summary>
    public sealed class MotorSoundTests
    {
        const int Rate = 48000;
        static readonly MotorSoundSettings Settings = new MotorSoundSettings(MotorAudio.DefaultIdleHz, MotorAudio.DefaultFullHz,
            MotorAudio.DefaultVolume, MotorAudio.DefaultNoise);

        static float[] All(float output) => new[] { output, output, output, output };

        // Steady sound at one output: a warm-up buffer, then the measured one.
        static float[] Steady(float output, int samples = Rate / 2, MotorSoundSettings? settings = null)
        {
            var synth = new MotorSoundSynth();
            synth.Fill(new float[1024], 1, Rate, All(output), settings ?? Settings);
            var data = new float[samples];
            synth.Fill(data, 1, Rate, All(output), settings ?? Settings);
            return data;
        }

        static float Rms(float[] data)
        {
            double sum = 0;
            foreach (float s in data) sum += s * s;
            return (float)System.Math.Sqrt(sum / data.Length);
        }

        static int UpwardCrossings(float[] data)
        {
            int n = 0;
            for (int i = 1; i < data.Length; i++)
                if (data[i - 1] < 0f && data[i] >= 0f) n++;
            return n;
        }

        [Test]
        public void StoppedMotorsAreSilent()
        {
            foreach (float s in Steady(0f)) Assert.AreEqual(0f, s);
            var synth = new MotorSoundSynth();
            var data = new float[64];
            synth.Fill(data, 1, Rate, null, Settings);
            foreach (float s in data) Assert.AreEqual(0f, s);
        }

        [Test]
        public void PitchAndLoudnessRiseWithOutputAndSamplesStayInRange()
        {
            float previousRms = 0f;
            foreach (float output in new[] { .1f, .4f, .7f, 1f })
            {
                float[] data = Steady(output);
                foreach (float s in data) Assert.That(s, Is.InRange(-1f, 1f));
                float rms = Rms(data);
                Assert.Greater(rms, previousRms, $"louder at {output}");
                previousRms = rms;
            }

            // Without the noise, the crossings count the buzz: more per second as the motors speed up.
            var tones = new MotorSoundSettings(Settings.IdleHz, Settings.FullHz, Settings.Volume, 0f);
            Assert.Greater(UpwardCrossings(Steady(.9f, settings: tones)), UpwardCrossings(Steady(.15f, settings: tones)) * 1.4f);

            Assert.AreEqual(Settings.IdleHz, MotorSoundSynth.Frequency(0f, 0, Settings), 1e-3f);
            Assert.AreEqual(Settings.FullHz, MotorSoundSynth.Frequency(1f, 0, Settings), 1e-3f);
            Assert.Greater(MotorSoundSynth.Frequency(.5f, 0, Settings), MotorSoundSynth.Frequency(.25f, 0, Settings));
            Assert.AreNotEqual(MotorSoundSynth.Frequency(.5f, 0, Settings), MotorSoundSynth.Frequency(.5f, 1, Settings),
                "the motors are slightly detuned, so they beat");
            Assert.AreEqual(0f, MotorSoundSynth.Level(float.NaN));
        }

        [Test]
        public void BuffersJoinSeamlessly()
        {
            float[] outputs = { .5f, .55f, .45f, .6f };
            var whole = new MotorSoundSynth();
            var halves = new MotorSoundSynth();
            whole.Fill(new float[512], 1, Rate, outputs, Settings);
            halves.Fill(new float[512], 1, Rate, outputs, Settings);

            var once = new float[1024];
            whole.Fill(once, 1, Rate, outputs, Settings);
            var first = new float[512];
            var second = new float[512];
            halves.Fill(first, 1, Rate, outputs, Settings);
            halves.Fill(second, 1, Rate, outputs, Settings);
            for (int i = 0; i < 512; i++)
            {
                Assert.AreEqual(once[i], first[i], 1e-5f);
                Assert.AreEqual(once[512 + i], second[i], 1e-5f);
            }
        }

        [Test]
        public void AThrottleStepRampsInWithoutAClick()
        {
            var synth = new MotorSoundSynth();
            synth.Fill(new float[1024], 1, Rate, All(0f), Settings);
            var data = new float[1024];
            synth.Fill(data, 1, Rate, All(1f), Settings);
            Assert.Less(Mathf.Abs(data[0]), .01f, "the first sample after the step is still near silence");
            float largest = 0f;
            for (int i = 1; i < data.Length; i++) largest = Mathf.Max(largest, Mathf.Abs(data[i] - data[i - 1]));
            Assert.Less(largest, .1f, "no jump between samples");
        }

        // Play-test of 2026-12-24: the motors went on humming behind the settings menu.
        [Test]
        public void TheMotorsFallSilentWhileTheGameIsPausedAndComeBack()
        {
            var paused = MotorAudio.Paused;
            var go = new GameObject("Drone", typeof(Rigidbody), typeof(QuadBody), typeof(AudioSource));
            try
            {
                var source = go.GetComponent<AudioSource>();
                source.volume = .7f;
                var motors = go.AddComponent<MotorAudio>();
                motors.Init();
                bool stopped = false;
                MotorAudio.Paused = () => stopped;
                motors.FollowTheClock(.02f);
                Assert.AreEqual(.7f, source.volume, 1e-5f, "flying: as loud as before");

                stopped = true;
                motors.FollowTheClock(MotorAudio.FadeSeconds / 2);
                Assert.That(source.volume, Is.GreaterThan(0f).And.LessThan(.7f), "a short fade, not a click");
                motors.FollowTheClock(MotorAudio.FadeSeconds / 2 + .001f);
                Assert.AreEqual(0f, source.volume);
                motors.FollowTheClock(10f);
                Assert.AreEqual(0f, source.volume, "however long the menu is open");

                stopped = false;
                motors.FollowTheClock(MotorAudio.FadeSeconds + .001f);
                Assert.AreEqual(.7f, source.volume, 1e-5f);
            }
            finally
            {
                MotorAudio.Paused = paused;
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void StereoFramesCarryTheSameSample()
        {
            var synth = new MotorSoundSynth();
            var data = new float[256];
            synth.Fill(data, 2, Rate, All(.6f), Settings);
            for (int i = 0; i < data.Length; i += 2) Assert.AreEqual(data[i], data[i + 1]);
        }
    }
}
