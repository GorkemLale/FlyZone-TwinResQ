using System;
using System.Collections.Generic;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.Tests.EditMode
{
    /// <summary>Issue #181: procedural UI and workshop sound effects, volume silence and repeat limiting.</summary>
    public sealed class SoundFxTests
    {
        const int Rate = SoundFxSynth.DefaultSampleRate;
        readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            SettingsInMemory.Fresh();
            Menus.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object o in created)
                if (o != null) UnityEngine.Object.DestroyImmediate(o);
            created.Clear();
            Menus.Reset();
            SettingsInMemory.Fresh();
        }

        static SoundFx[] AllSounds() => (SoundFx[])Enum.GetValues(typeof(SoundFx));

        [Test]
        public void EverySoundIsShortAudibleAndDoesNotClip()
        {
            foreach (SoundFx fx in AllSounds())
            {
                SoundFxSpec spec = SoundFxSynth.Spec(fx);
                Assert.That(spec.DurationSeconds, Is.InRange(0.01f, 0.45f), fx.ToString());
                Assert.That(spec.DefaultGain, Is.InRange(0.05f, 1f), fx.ToString());

                float[] samples = SoundFxSynth.Synthesize(fx, Rate, 1f);
                Assert.AreEqual(SoundFxSynth.SampleCount(fx, Rate), samples.Length, fx.ToString());
                Assert.Greater(samples.Length, 0, fx.ToString());

                float peak = 0f;
                for (int i = 0; i < samples.Length; i++)
                {
                    float s = samples[i];
                    Assert.IsTrue(float.IsFinite(s), $"{fx} sample {i} non-finite");
                    Assert.That(s, Is.InRange(-1f, 1f), $"{fx} sample {i} clipped");
                    float abs = Mathf.Abs(s);
                    if (abs > peak) peak = abs;
                }

                Assert.Greater(peak, 0.1f, $"{fx} is audible");
                Assert.Less(peak, 0.95f, $"{fx} keeps headroom without clipping");
                Assert.Less(Mathf.Abs(samples[samples.Length - 1]), 0.005f, $"{fx} fades out cleanly");
            }

            Assert.Less(SoundFxSynth.Spec(SoundFx.UiHover).DefaultGain, SoundFxSynth.Spec(SoundFx.UiClick).DefaultGain,
                "hover tick is quieter than a click");
            Assert.IsEmpty(SoundFxSynth.Synthesize(SoundFx.UiClick, 0, 1f));
        }

        [Test]
        public void VolumeZeroAndInvalidValuesProduceCompleteSilence()
        {
            foreach (SoundFx fx in AllSounds())
            {
                foreach (float muted in new[] { 0f, -0.5f, float.NaN })
                {
                    float[] samples = SoundFxSynth.Synthesize(fx, Rate, muted);
                    Assert.AreEqual(SoundFxSynth.SampleCount(fx, Rate), samples.Length, fx.ToString());
                    for (int i = 0; i < samples.Length; i++)
                        Assert.AreEqual(0f, samples[i], $"{fx} silent at volume {muted}");
                    Assert.AreEqual(0f, SoundFxSynth.EffectiveVolume(fx, muted), fx.ToString());
                }

                Assert.AreEqual(SoundFxSynth.EffectiveVolume(fx, 1f) * 0.5f,
                    SoundFxSynth.EffectiveVolume(fx, 0.5f), 1e-6f, fx.ToString());
            }

            var limiter = new SoundFxLimiter();
            Assert.IsFalse(limiter.TryAcquire(SoundFx.UiClick, 1.0, 0f, out float gain, out _));
            Assert.AreEqual(0f, gain);
            // A muted attempt must not trigger cooldown for an audible play right after.
            Assert.IsTrue(limiter.TryAcquire(SoundFx.UiClick, 1.0, 1f, out gain, out _));
            Assert.Greater(gain, 0f);
        }

        [Test]
        public void RepeatLimiterBlocksRapidRepeatsAndCapsSimultaneousStacking()
        {
            var limiter = new SoundFxLimiter(12345u);
            foreach (SoundFx fx in AllSounds())
            {
                limiter.Reset();
                SoundFxSpec spec = SoundFxSynth.Spec(fx);
                Assert.IsTrue(limiter.TryAcquire(fx, 10.0, 1f, out _, out _), $"{fx} first play");
                Assert.IsFalse(limiter.TryAcquire(fx, 10.0 + spec.MinIntervalSeconds * 0.5, 1f, out _, out _),
                    $"{fx} blocked inside cooldown");
                Assert.IsTrue(limiter.TryAcquire(fx, 10.0 + spec.MinIntervalSeconds + 0.001, 1f, out _, out _),
                    $"{fx} allowed after cooldown");
            }

            // Simultaneous voice cap: UiSuccess lasts 0.40s with 0.14s min interval and max 2 voices.
            limiter.Reset();
            Assert.IsTrue(limiter.TryAcquire(SoundFx.UiSuccess, 0.0, 1f, out _, out _));
            Assert.IsTrue(limiter.TryAcquire(SoundFx.UiSuccess, 0.15, 1f, out _, out _));
            Assert.IsFalse(limiter.TryAcquire(SoundFx.UiSuccess, 0.30, 1f, out _, out _),
                "third overlapping play blocked until the first finishes");
            // Another sound is unaffected by UiSuccess's cap.
            Assert.IsTrue(limiter.TryAcquire(SoundFx.UiClick, 0.30, 1f, out _, out _));
            // Once the first UiSuccess finishes, another can play.
            Assert.IsTrue(limiter.TryAcquire(SoundFx.UiSuccess, 0.46, 1f, out _, out _));
        }

        [Test]
        public void RepeatedPlaysVaryPitchWithinConfiguredSpread()
        {
            var limiter = new SoundFxLimiter(42u);
            SoundFxSpec spec = SoundFxSynth.Spec(SoundFx.FastenerTurn);
            var pitches = new HashSet<float>();
            double now = 0.0;
            for (int i = 0; i < 12; i++)
            {
                Assert.IsTrue(limiter.TryAcquire(SoundFx.FastenerTurn, now, 1f, out _, out float pitch));
                Assert.That(pitch, Is.InRange(1f - spec.PitchSpread - 1e-5f, 1f + spec.PitchSpread + 1e-5f));
                pitches.Add(pitch);
                now += spec.DurationSeconds + spec.MinIntervalSeconds + 0.01;
            }
            Assert.Greater(pitches.Count, 4, "repeats vary in pitch instead of sounding identical");
        }

        [Test]
        public void GameSettingsVolumeScalesOutputAndSilencesAtZero()
        {
            var go = new GameObject("SoundFxPlayer");
            created.Add(go);
            var player = go.AddComponent<SoundFxPlayer>();
            var limiter = new SoundFxLimiter(7u);

            GameSettings.SetVolume(0f);
            Assert.IsFalse(player.PlayAt(SoundFx.UiClick, 1.0, GameSettings.Volume));
            Assert.IsFalse(limiter.TryAcquire(SoundFx.UiClick, 1.0, GameSettings.Volume, out float mutedGain, out _));
            Assert.AreEqual(0f, mutedGain);
            Assert.IsNull(go.GetComponent<AudioSource>(), "volume 0 returns before allocating AudioSources");

            GameSettings.SetVolume(0.5f);
            Assert.IsTrue(limiter.TryAcquire(SoundFx.UiClick, 1.0, GameSettings.Volume, out float halfGain, out _));
            Assert.AreEqual(SoundFxSynth.Spec(SoundFx.UiClick).DefaultGain * 0.5f, halfGain, 1e-6f);

            GameSettings.SetVolume(1f);
            Assert.IsTrue(limiter.TryAcquire(SoundFx.UiClick, 2.0, GameSettings.Volume, out float fullGain, out _));
            Assert.AreEqual(SoundFxSynth.Spec(SoundFx.UiClick).DefaultGain, fullGain, 1e-6f);
        }

        [Test]
        public void WorkshopMappingsPickDistinctSoundsForEveryFixingType()
        {
            var motor = new MountingJob(AssemblyGuide.Step("motor", false), 4);
            motor.Tick(MountingJob.BringSeconds + 0.01f, false);
            motor.Tick(0.1f, true);
            Assert.AreEqual(SoundFx.FastenerTurn, WorkshopSound.TickSound(motor));
            Assert.AreEqual(SoundFx.FastenerSeat, WorkshopSound.SeatSound(motor));
            Assert.AreEqual(SoundFx.PartPlace, WorkshopSound.PlaceSound(motor));

            var prop = new MountingJob(AssemblyGuide.Step("propeller", false), 4, _ => true);
            prop.Tick(MountingJob.BringSeconds + 0.01f, false);
            prop.Choose(true);
            prop.Tick(0.1f, true);
            Assert.AreEqual(SoundFx.PropPress, WorkshopSound.PlaceSound(prop));
            Assert.AreEqual(SoundFx.FastenerTurn, WorkshopSound.TickSound(prop));
            Assert.AreEqual(SoundFx.FastenerSeat, WorkshopSound.SeatSound(prop));

            var esc = new MountingJob(AssemblyGuide.Step("esc", false), 4);
            esc.Tick(MountingJob.BringSeconds + 0.01f, false);
            esc.Tick(0.1f, true);
            Assert.IsNull(WorkshopSound.TickSound(esc), "plugs snap when seated rather than ratcheting");
            Assert.AreEqual(SoundFx.ConnectorSnap, WorkshopSound.SeatSound(esc));

            var battery = new MountingJob(AssemblyGuide.Step("battery", false), 1);
            battery.Tick(MountingJob.BringSeconds + 0.01f, false);
            battery.Tick(0.1f, true);
            Assert.AreEqual(SoundFx.StrapTighten, WorkshopSound.TickSound(battery));
            Assert.AreEqual(SoundFx.StrapTighten, WorkshopSound.SeatSound(battery));

            var receiver = new MountingJob(AssemblyGuide.Step("receiver", false), 1);
            Assert.AreEqual(SoundFx.PropPress, WorkshopSound.SeatSound(receiver));
            Assert.AreEqual(SoundFx.PropPress, WorkshopSound.PlaceSound(receiver));
        }

        [Test]
        public void UiControlFiltersAndBuildSoundTrackerBehaveCleanly()
        {
            var button = new Button();
            var childLabel = new Label("Row");
            button.Add(childLabel);
            Assert.IsTrue(UiSoundHooks.ShouldClick(button));
            Assert.IsTrue(UiSoundHooks.ShouldClick(childLabel), "clicking a label inside a button clicks the button");
            Assert.IsTrue(UiSoundHooks.ShouldHover(button));
            Assert.IsFalse(UiSoundHooks.ShouldHover(childLabel), "hover tick only fires once on entering the button");

            button.SetEnabled(false);
            Assert.IsFalse(UiSoundHooks.ShouldClick(button));
            Assert.IsFalse(UiSoundHooks.ShouldHover(button));

            var hold = new Button { name = "hold" };
            Assert.IsFalse(UiSoundHooks.ShouldClick(hold));
            Assert.IsFalse(UiSoundHooks.ShouldHover(hold));

            var tracker = new BuildSoundTracker();
            var missing = new Finding("missing-slot", "error", "Choose a part for the motor slot.", Array.Empty<object>());
            var voltage = new Finding("battery-cells-vs-motor", "error", "Cell mismatch.", Array.Empty<object>());
            tracker.Sync(new[] { missing }, ready: false);

            Assert.IsNull(tracker.Evaluate(new[] { missing }, ready: false), "missing-slot alone is not an error buzz");
            Assert.AreEqual(SoundFx.UiError, tracker.Evaluate(new[] { missing, voltage }, ready: false));
            Assert.IsNull(tracker.Evaluate(new[] { missing, voltage }, ready: false), "same error does not buzz again");
            Assert.AreEqual(SoundFx.UiSuccess, tracker.Evaluate(Array.Empty<Finding>(), ready: true));
            Assert.IsNull(tracker.Evaluate(Array.Empty<Finding>(), ready: true), "staying ready does not chime again");
        }

        [Test]
        public void MenusRaisesOpenedAndClosedEventsOncePerTransition()
        {
            int opened = 0, closed = 0;
            void OnOpen() => opened++;
            void OnClose() => closed++;
            Menus.Opened += OnOpen;
            Menus.Closed += OnClose;
            try
            {
                var menu = new object();
                Menus.Open(menu);
                Menus.Open(menu);
                Assert.AreEqual((1, 0), (opened, closed));
                Menus.Close(menu);
                Menus.Close(menu);
                Assert.AreEqual((1, 1), (opened, closed));
            }
            finally
            {
                Menus.Opened -= OnOpen;
                Menus.Closed -= OnClose;
            }
        }
    }
}
