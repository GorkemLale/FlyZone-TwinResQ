using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlyZone.Core
{
    /// <summary>Every procedural UI and workshop sound effect in the game.</summary>
    public enum SoundFx
    {
        UiClick,
        UiHover,
        UiOpen,
        UiClose,
        UiError,
        UiSuccess,
        PartPick,
        PartPlace,
        PartRemove,
        FastenerTurn,
        FastenerSeat,
        ConnectorSnap,
        StrapTighten,
        PropPress,
        TapePull,
        ScissorSnip,
    }

    /// <summary>Timing, relative level, pitch variation and repeat limits of one <see cref="SoundFx"/>.</summary>
    public readonly struct SoundFxSpec
    {
        public readonly float DurationSeconds;
        public readonly float DefaultGain;
        public readonly float PitchSpread;
        public readonly float MinIntervalSeconds;
        public readonly int MaxSimultaneous;

        public SoundFxSpec(float durationSeconds, float defaultGain, float pitchSpread, float minIntervalSeconds, int maxSimultaneous)
        {
            DurationSeconds = durationSeconds;
            DefaultGain = defaultGain;
            PitchSpread = pitchSpread;
            MinIntervalSeconds = minIntervalSeconds;
            MaxSimultaneous = maxSimultaneous;
        }
    }

    /// <summary>
    /// Pure procedural synthesiser for UI and assembly sound effects: short, tactile, zero third-party files,
    /// deterministic and EditMode-testable.
    /// </summary>
    public static class SoundFxSynth
    {
        public const int DefaultSampleRate = 44100;
        const float TwoPi = 2f * Mathf.PI;
        const float TargetPeak = 0.82f;

        /// <summary>Mix, length, pitch spread and repeat-limiting spec of each sound.</summary>
        public static SoundFxSpec Spec(SoundFx fx) => fx switch
        {
            SoundFx.UiClick       => new SoundFxSpec(0.038f, 0.34f, 0.035f, 0.030f, 2),
            SoundFx.UiHover       => new SoundFxSpec(0.018f, 0.12f, 0.040f, 0.045f, 2),
            SoundFx.UiOpen        => new SoundFxSpec(0.115f, 0.30f, 0.025f, 0.055f, 2),
            SoundFx.UiClose       => new SoundFxSpec(0.100f, 0.26f, 0.025f, 0.055f, 2),
            SoundFx.UiError       => new SoundFxSpec(0.210f, 0.38f, 0.020f, 0.095f, 2),
            SoundFx.UiSuccess     => new SoundFxSpec(0.400f, 0.38f, 0.015f, 0.140f, 2),
            SoundFx.PartPick      => new SoundFxSpec(0.085f, 0.48f, 0.060f, 0.045f, 2),
            SoundFx.PartPlace     => new SoundFxSpec(0.145f, 0.62f, 0.055f, 0.060f, 2),
            SoundFx.PartRemove    => new SoundFxSpec(0.115f, 0.50f, 0.055f, 0.055f, 2),
            SoundFx.FastenerTurn  => new SoundFxSpec(0.034f, 0.44f, 0.080f, 0.050f, 2),
            SoundFx.FastenerSeat  => new SoundFxSpec(0.120f, 0.64f, 0.045f, 0.055f, 2),
            SoundFx.ConnectorSnap => new SoundFxSpec(0.095f, 0.58f, 0.050f, 0.045f, 2),
            SoundFx.StrapTighten  => new SoundFxSpec(0.165f, 0.52f, 0.060f, 0.080f, 2),
            SoundFx.PropPress     => new SoundFxSpec(0.135f, 0.60f, 0.050f, 0.060f, 2),
            SoundFx.TapePull      => new SoundFxSpec(0.300f, 0.50f, 0.080f, 0.150f, 2),
            SoundFx.ScissorSnip   => new SoundFxSpec(0.110f, 0.55f, 0.060f, 0.060f, 2),
            _                     => new SoundFxSpec(0.040f, 0.30f, 0.030f, 0.050f, 2),
        };

        /// <summary>Output level for <paramref name="fx"/> at <paramref name="masterVolume"/>; 0 when muted or invalid.</summary>
        public static float EffectiveVolume(SoundFx fx, float masterVolume)
        {
            if (!float.IsFinite(masterVolume) || masterVolume <= 0f) return 0f;
            return Spec(fx).DefaultGain * Mathf.Clamp01(masterVolume);
        }

        /// <summary>Number of mono samples for <paramref name="fx"/> at <paramref name="sampleRate"/>.</summary>
        public static int SampleCount(SoundFx fx, int sampleRate = DefaultSampleRate)
        {
            if (sampleRate <= 0) return 0;
            return Mathf.Max(1, Mathf.RoundToInt(Spec(fx).DurationSeconds * sampleRate));
        }

        /// <summary>
        /// Synthesises a mono PCM buffer in [-1, 1] for <paramref name="fx"/>.
        /// At <paramref name="volume"/> &lt;= 0 (or non-finite) returns silence of the same length.
        /// </summary>
        public static float[] Synthesize(SoundFx fx, int sampleRate = DefaultSampleRate, float volume = 1f)
        {
            int count = SampleCount(fx, sampleRate);
            if (count == 0) return Array.Empty<float>();
            var samples = new float[count];
            if (!float.IsFinite(volume) || volume <= 0f) return samples;

            switch (fx)
            {
                case SoundFx.UiClick:       RenderUiClick(samples, sampleRate); break;
                case SoundFx.UiHover:       RenderUiHover(samples, sampleRate); break;
                case SoundFx.UiOpen:        RenderUiOpen(samples, sampleRate); break;
                case SoundFx.UiClose:       RenderUiClose(samples, sampleRate); break;
                case SoundFx.UiError:       RenderUiError(samples, sampleRate); break;
                case SoundFx.UiSuccess:     RenderUiSuccess(samples, sampleRate); break;
                case SoundFx.PartPick:      RenderPartPick(samples, sampleRate); break;
                case SoundFx.PartPlace:     RenderPartPlace(samples, sampleRate); break;
                case SoundFx.PartRemove:    RenderPartRemove(samples, sampleRate); break;
                case SoundFx.FastenerTurn:  RenderFastenerTurn(samples, sampleRate); break;
                case SoundFx.FastenerSeat:  RenderFastenerSeat(samples, sampleRate); break;
                case SoundFx.ConnectorSnap: RenderConnectorSnap(samples, sampleRate); break;
                case SoundFx.StrapTighten:  RenderStrapTighten(samples, sampleRate); break;
                case SoundFx.PropPress:     RenderPropPress(samples, sampleRate); break;
                case SoundFx.TapePull:      RenderTapePull(samples, sampleRate); break;
                case SoundFx.ScissorSnip:   RenderScissorSnip(samples, sampleRate); break;
                default:                    RenderUiClick(samples, sampleRate); break;
            }

            Finish(samples, sampleRate, Mathf.Clamp01(volume));
            return samples;
        }

        // ---- UI sounds ----

        // Soft matte hardware click: quick downward pitch drop + tiny filtered woody tap.
        static void RenderUiClick(float[] s, int sr)
        {
            var rng = new Rng(0x13579BDFu);
            var bp = new Svf();
            float p1 = 0f, p2 = 0f;
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float f1 = Mathf.Lerp(360f, 920f, Mathf.Exp(-t / 0.006f));
                p1 += TwoPi * f1 * invSr;
                p2 += TwoPi * 1450f * invSr;
                float body = Mathf.Sin(p1) * Env(t, 0.0008f, 0.009f) * 0.65f;
                float crisp = Mathf.Sin(p2) * Env(t, 0.0005f, 0.0045f) * 0.28f;
                float click = bp.Band(rng.Next(), 2200f, 1.1f, sr) * Mathf.Exp(-t / 0.003f) * 0.35f;
                s[i] = body + crisp + click;
            }
        }

        // Very short, soft high-mid tick so sweeping across lists never tires the ear.
        static void RenderUiHover(float[] s, int sr)
        {
            var rng = new Rng(0x2468ACE1u);
            var bp = new Svf();
            float p = 0f;
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float f = Mathf.Lerp(950f, 1380f, Mathf.Exp(-t / 0.004f));
                p += TwoPi * f * invSr;
                float tone = Mathf.Sin(p) * Env(t, 0.0012f, 0.0045f) * 0.8f;
                float air = bp.Band(rng.Next(), 1900f, 1.2f, sr) * Mathf.Exp(-t / 0.002f) * 0.25f;
                s[i] = tone + air;
            }
        }

        // Gentle rising two-note bloom (A4 -> D5) with a soft breath of air.
        static void RenderUiOpen(float[] s, int sr)
        {
            var rng = new Rng(0x31415927u);
            var lp = new Svf();
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float n1 = WarmTone(t, 440f, 0.007f, 0.038f) * 0.55f;
                float n2 = WarmTone(t - 0.028f, 587.33f, 0.008f, 0.044f) * 0.65f;
                float air = lp.Low(rng.Next(), 850f, 1.0f, sr) * Env(t, 0.012f, 0.028f) * 0.12f;
                s[i] = n1 + n2 + air;
            }
        }

        // Gentle falling mirror of open (C5 -> G4), slightly darker.
        static void RenderUiClose(float[] s, int sr)
        {
            var rng = new Rng(0x27182819u);
            var lp = new Svf();
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float n1 = WarmTone(t, 523.25f, 0.006f, 0.032f) * 0.55f;
                float n2 = WarmTone(t - 0.024f, 392f, 0.006f, 0.038f) * 0.60f;
                float air = lp.Low(rng.Next(), 650f, 1.0f, sr) * Env(t, 0.010f, 0.022f) * 0.10f;
                s[i] = n1 + n2 + air;
            }
        }

        // Muted low double-thump ("no"): clear without being harsh or shrill.
        static void RenderUiError(float[] s, int sr)
        {
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float a = BeatPulse(t, 205f, 219f, 0.004f, 0.038f) * 0.65f;
                float b = BeatPulse(t - 0.082f, 162f, 173f, 0.004f, 0.052f) * 0.75f;
                s[i] = a + b;
            }
        }

        // Warm ascending major triad chime (C5 -> E5 -> G5 + soft C6 shimmer).
        static void RenderUiSuccess(float[] s, int sr)
        {
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float n1 = WarmTone(t, 523.25f, 0.005f, 0.110f) * 0.48f;
                float n2 = WarmTone(t - 0.072f, 659.25f, 0.005f, 0.125f) * 0.52f;
                float n3 = WarmTone(t - 0.145f, 783.99f, 0.006f, 0.155f) * 0.58f;
                float shimmer = WarmTone(t - 0.148f, 1046.5f, 0.010f, 0.115f) * 0.18f;
                s[i] = n1 + n2 + n3 + shimmer;
            }
        }

        // ---- Assembly sounds ----

        // Lifting a part from the shelf: slight upward resonance + handling brush.
        static void RenderPartPick(float[] s, int sr)
        {
            var rng = new Rng(0x5A17C3E9u);
            var bp = new Svf();
            float p = 0f, pTap = 0f;
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float f = Mathf.Lerp(410f, 250f, Mathf.Exp(-t / 0.015f));
                p += TwoPi * f * invSr;
                pTap += TwoPi * 1120f * invSr;
                float lift = Mathf.Sin(p) * Env(t, 0.002f, 0.018f) * 0.62f;
                float tap = Mathf.Sin(pTap) * Env(t, 0.0006f, 0.006f) * 0.30f;
                float brush = bp.Band(rng.Next(), 1450f, 1.0f, sr) * Env(t, 0.004f, 0.020f) * 0.42f;
                s[i] = lift + tap + brush;
            }
        }

        // Setting a part down on the bench: weighty low body thud + wood resonance + matte settle.
        static void RenderPartPlace(float[] s, int sr)
        {
            var rng = new Rng(0x7B3D91A5u);
            var lp = new Svf();
            float p1 = 0f, p2 = 0f, pSettle = 0f;
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float f1 = Mathf.Lerp(78f, 152f, Mathf.Exp(-t / 0.018f));
                p1 += TwoPi * f1 * invSr;
                p2 += TwoPi * 235f * invSr;
                float thud = Mathf.Sin(p1) * Env(t, 0.0012f, 0.042f) * 0.78f;
                float wood = Mathf.Sin(p2) * Env(t, 0.0010f, 0.022f) * 0.32f;
                float contact = lp.Low(rng.Next(), 700f, 0.9f, sr) * Mathf.Exp(-t / 0.011f) * 0.48f;
                float settle = 0f;
                float t2 = t - 0.028f;
                if (t2 > 0f)
                {
                    pSettle += TwoPi * 170f * invSr;
                    settle = Mathf.Sin(pSettle) * Env(t2, 0.001f, 0.014f) * 0.22f;
                }
                s[i] = thud + wood + contact + settle;
            }
        }

        // Removing a part: hollow downward pop + quick release clack.
        static void RenderPartRemove(float[] s, int sr)
        {
            var rng = new Rng(0x9C4E12B7u);
            var bp = new Svf();
            float p1 = 0f, p2 = 0f;
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float f1 = Mathf.Lerp(175f, 345f, Mathf.Exp(-t / 0.018f));
                p1 += TwoPi * f1 * invSr;
                float pull = Mathf.Sin(p1) * Env(t, 0.0015f, 0.024f) * 0.65f;
                float clack = 0f;
                float t2 = t - 0.024f;
                if (t2 > 0f)
                {
                    p2 += TwoPi * 610f * invSr;
                    clack = Mathf.Sin(p2) * Env(t2, 0.0008f, 0.014f) * 0.35f
                          + bp.Band(rng.Next(), 1250f, 1.0f, sr) * Mathf.Exp(-t2 / 0.009f) * 0.38f;
                }
                s[i] = pull + clack;
            }
        }

        // Ratchet / hex driver tick while turning a screw or nut: crisp pawl snap + solid body.
        static void RenderFastenerTurn(float[] s, int sr)
        {
            var rng = new Rng(0xA5A5F0F1u);
            var bp = new Svf();
            float pBody = 0f, pClick1 = 0f, pClick2 = 0f;
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float fBody = Mathf.Lerp(300f, 490f, Mathf.Exp(-t / 0.006f));
                pBody += TwoPi * fBody * invSr;
                pClick1 += TwoPi * 2250f * invSr;
                pClick2 += TwoPi * 3650f * invSr;
                float body = Mathf.Sin(pBody) * Env(t, 0.0005f, 0.009f) * 0.45f;
                float metal = (Mathf.Sin(pClick1) * 0.55f + Mathf.Sin(pClick2) * 0.35f) * Mathf.Exp(-t / 0.0045f);
                float pawl = bp.Band(rng.Next(), 3100f, 1.1f, sr) * Mathf.Exp(-t / 0.0032f) * 0.55f;
                s[i] = body + metal + pawl;
            }
        }

        // Final torque-click when a screw or nut seats: firm compression thud + decisive metallic lock snap.
        static void RenderFastenerSeat(float[] s, int sr)
        {
            var rng = new Rng(0xC0FFEE17u);
            var bp = new Svf();
            float pLow = 0f, pMid = 0f, pLock1 = 0f, pLock2 = 0f, pRing = 0f;
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float fLow = Mathf.Lerp(115f, 220f, Mathf.Exp(-t / 0.015f));
                pLow += TwoPi * fLow * invSr;
                pMid += TwoPi * 1650f * invSr;
                float seat = Mathf.Sin(pLow) * Env(t, 0.0008f, 0.025f) * 0.65f
                           + Mathf.Sin(pMid) * Mathf.Exp(-t / 0.009f) * 0.35f;
                float snap = 0f;
                float t2 = t - 0.014f;
                if (t2 > 0f)
                {
                    pLock1 += TwoPi * 2550f * invSr;
                    pLock2 += TwoPi * 4050f * invSr;
                    pRing += TwoPi * 880f * invSr;
                    snap = (Mathf.Sin(pLock1) * 0.52f + Mathf.Sin(pLock2) * 0.32f) * Mathf.Exp(-t2 / 0.012f)
                         + Mathf.Sin(pRing) * Env(t2, 0.0008f, 0.026f) * 0.28f
                         + bp.Band(rng.Next(), 3400f, 1.0f, sr) * Mathf.Exp(-t2 / 0.0055f) * 0.58f;
                }
                s[i] = seat + snap;
            }
        }

        // Bullet / XT connector sliding in and snapping past its detent.
        static void RenderConnectorSnap(float[] s, int sr)
        {
            var rng = new Rng(0xD15EA5E3u);
            var bpSlide = new Svf();
            var bpSnap = new Svf();
            float pDetent = 0f, pHigh = 0f, pHousing = 0f;
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float slide = 0f;
                if (t < 0.032f)
                {
                    float u = t / 0.032f;
                    float cutoff = Mathf.Lerp(1800f, 2700f, u);
                    float env = Mathf.Sin(u * Mathf.PI);
                    slide = bpSlide.Band(rng.Next(), cutoff, 1.2f, sr) * env * 0.32f;
                }
                float snap = 0f;
                float t2 = t - 0.026f;
                if (t2 > 0f)
                {
                    float fDet = Mathf.Lerp(860f, 1480f, Mathf.Exp(-t2 / 0.008f));
                    pDetent += TwoPi * fDet * invSr;
                    pHigh += TwoPi * 2950f * invSr;
                    pHousing += TwoPi * 255f * invSr;
                    snap = Mathf.Sin(pDetent) * Env(t2, 0.0005f, 0.012f) * 0.58f
                         + Mathf.Sin(pHigh) * Mathf.Exp(-t2 / 0.006f) * 0.36f
                         + Mathf.Sin(pHousing) * Env(t2, 0.0008f, 0.017f) * 0.48f
                         + bpSnap.Band(rng.Next(), 2600f, 1.0f, sr) * Mathf.Exp(-t2 / 0.0045f) * 0.52f;
                }
                s[i] = slide + snap;
            }
        }

        // Nylon battery strap pulling tight through a buckle with hook-and-loop texture + grab.
        static void RenderStrapTighten(float[] s, int sr)
        {
            var rng = new Rng(0xF00DCAFEu);
            var bp = new Svf();
            float pGrab = 0f;
            float invSr = 1f / sr;
            float dur = s.Length * invSr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float u = Mathf.Clamp01(t / dur);
                float cutoff = Mathf.Lerp(1050f, 2350f, u);
                float weave = 0.72f + 0.28f * Mathf.Sin(TwoPi * 58f * t);
                float pullEnv = Env(t, 0.015f, 0.075f) * (1f - u * 0.55f);
                float pull = bp.Band(rng.Next(), cutoff, 0.9f, sr) * weave * pullEnv * 0.85f;
                float grab = 0f;
                float t2 = t - 0.105f;
                if (t2 > 0f)
                {
                    pGrab += TwoPi * 185f * invSr;
                    grab = Mathf.Sin(pGrab) * Env(t2, 0.002f, 0.018f) * 0.42f;
                }
                s[i] = pull + grab;
            }
        }

        // Pressing a propeller hub onto a motor shaft (or press-fit part): compression rise + seated pop.
        static void RenderPropPress(float[] s, int sr)
        {
            var rng = new Rng(0xB16B00B5u);
            var lp = new Svf();
            float pPress = 0f, pSeat = 0f, pHub = 0f;
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float press = 0f;
                if (t < 0.048f)
                {
                    float u = t / 0.048f;
                    float f = Mathf.Lerp(150f, 245f, u);
                    pPress += TwoPi * f * invSr;
                    float env = Mathf.Sin(u * Mathf.PI);
                    press = (Mathf.Sin(pPress) * 0.32f + lp.Low(rng.Next(), 900f, 1.0f, sr) * 0.28f) * env;
                }
                float seat = 0f;
                float t2 = t - 0.040f;
                if (t2 > 0f)
                {
                    float fSeat = Mathf.Lerp(112f, 205f, Mathf.Exp(-t2 / 0.016f));
                    pSeat += TwoPi * fSeat * invSr;
                    pHub += TwoPi * 940f * invSr;
                    seat = Mathf.Sin(pSeat) * Env(t2, 0.0012f, 0.032f) * 0.78f
                         + Mathf.Sin(pHub) * Env(t2, 0.0008f, 0.012f) * 0.34f;
                }
                s[i] = press + seat;
            }
        }

        // Tape pulled off its roll, the long "cirt": the glue lets go in tiny stick-slip bursts that come faster as the pull
        // speeds up, a dry rasp with a little film flutter under it.
        static void RenderTapePull(float[] s, int sr)
        {
            var rng = new Rng(0x7A9E5EEDu);
            var bp = new Svf();
            var body = new Svf();
            float invSr = 1f / sr;
            float dur = s.Length * invSr;
            float burst = 0f;
            int left = 0;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float u = Mathf.Clamp01(t / dur);
                if (--left <= 0)
                {
                    // Each burst is one patch of glue coming loose.
                    burst = .3f + .7f * (rng.Next() * .5f + .5f);
                    left = Mathf.Max(1, Mathf.RoundToInt(sr * Mathf.Lerp(.006f, .0025f, u) * (.6f + .8f * (rng.Next() * .5f + .5f))));
                }
                float noise = rng.Next();
                float rasp = bp.Band(noise, Mathf.Lerp(1500f, 2900f, u), 1.2f, sr) * burst;
                float flutter = body.Low(noise, 420f, 1f, sr) * (.5f + .5f * Mathf.Sin(TwoPi * 34f * t)) * .5f;
                float env = Mathf.Clamp01(t / .012f) * Mathf.Pow(1f - u, .7f);
                s[i] = (rasp + flutter) * env;
            }
        }

        // Scissors closing on the tape: a short metallic slide of the blades and the snip as they meet.
        static void RenderScissorSnip(float[] s, int sr)
        {
            var rng = new Rng(0x5C155025u);
            var bp = new Svf();
            float pRing = 0f;
            float invSr = 1f / sr;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i * invSr;
                float slide = bp.Band(rng.Next(), Mathf.Lerp(3200f, 4800f, Mathf.Clamp01(t / .05f)), 1.6f, sr) * Env(t, .004f, .03f) * .5f;
                float snip = 0f;
                float t2 = t - .045f;
                if (t2 > 0f)
                {
                    pRing += TwoPi * 2650f * invSr;
                    snip = (Mathf.Sin(pRing) * .6f + rng.Next() * .4f) * Env(t2, .0008f, .016f);
                }
                s[i] = slide + snip;
            }
        }

        // ---- DSP helpers ----

        static float Env(float t, float attack, float decay)
        {
            if (t < 0f) return 0f;
            float a = attack > 0f ? 1f - Mathf.Exp(-t / attack) : 1f;
            return a * Mathf.Exp(-t / decay);
        }

        static float WarmTone(float t, float hz, float attack, float decay)
        {
            if (t < 0f) return 0f;
            float p = TwoPi * hz * t;
            return (Mathf.Sin(p) * 0.84f + Mathf.Sin(2f * p) * 0.16f) * Env(t, attack, decay);
        }

        static float BeatPulse(float t, float hzA, float hzB, float attack, float decay)
        {
            if (t < 0f) return 0f;
            float wave = Mathf.Sin(TwoPi * hzA * t) * 0.55f + Mathf.Sin(TwoPi * hzB * t) * 0.45f
                       + Mathf.Sin(TwoPi * 2f * hzA * t) * 0.12f;
            return wave * Env(t, attack, decay);
        }

        static void Finish(float[] s, int sr, float volume)
        {
            int fadeSamples = Mathf.Clamp(Mathf.RoundToInt(0.005f * sr), 1, s.Length);
            int fadeStart = s.Length - fadeSamples;
            for (int i = fadeStart; i < s.Length; i++)
            {
                float k = fadeSamples > 1 ? (float)(s.Length - 1 - i) / (fadeSamples - 1) : 0f;
                s[i] *= k;
            }

            float peak = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float a = Mathf.Abs(s[i]);
                if (a > peak) peak = a;
            }
            float scale = peak > 1e-5f ? (TargetPeak / peak) * volume : 0f;
            for (int i = 0; i < s.Length; i++)
                s[i] = Mathf.Clamp(s[i] * scale, -1f, 1f);
        }

        struct Rng
        {
            uint state;
            public Rng(uint seed) => state = seed == 0 ? 0x9E3779B9u : seed;

            public float Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return state / (float)uint.MaxValue * 2f - 1f;
            }
        }

        // Two-pole Chamberlin state-variable filter, unconditionally stable for cutoff <= 0.2 * sr.
        struct Svf
        {
            float low, band;

            void Step(float input, float cutoffHz, float q, int sr)
            {
                float safeHz = Mathf.Clamp(cutoffHz, 20f, sr * 0.2f);
                float f = Mathf.Clamp(2f * Mathf.Sin(Mathf.PI * safeHz / sr), 0.001f, 0.8f);
                float damp = Mathf.Max(0.75f, q);
                low += f * band;
                float high = input - low - damp * band;
                band += f * high;
            }

            public float Low(float input, float cutoffHz, float q, int sr)
            {
                Step(input, cutoffHz, q, sr);
                return low;
            }

            public float Band(float input, float cutoffHz, float q, int sr)
            {
                Step(input, cutoffHz, q, sr);
                return band;
            }
        }
    }

    /// <summary>
    /// Pure playback gate: enforces volume silence at 0, per-sound cooldown, simultaneous voice cap,
    /// and slight random pitch variation so repeated sounds do not stack or sound mechanical.
    /// </summary>
    public sealed class SoundFxLimiter
    {
        static readonly int KindCount = Enum.GetValues(typeof(SoundFx)).Length;
        readonly double[] lastPlayed = new double[KindCount];
        readonly List<double>[] activeEnds = new List<double>[KindCount];
        uint rngState;

        public SoundFxLimiter(uint seed = 0x6D2B79F5u)
        {
            rngState = seed == 0 ? 0x6D2B79F5u : seed;
            for (int i = 0; i < KindCount; i++)
            {
                lastPlayed[i] = double.NegativeInfinity;
                activeEnds[i] = new List<double>(4);
            }
        }

        /// <summary>Clears all cooldown and active-voice history.</summary>
        public void Reset()
        {
            for (int i = 0; i < KindCount; i++)
            {
                lastPlayed[i] = double.NegativeInfinity;
                activeEnds[i].Clear();
            }
        }

        /// <summary>
        /// Decides whether <paramref name="fx"/> may play at <paramref name="nowSeconds"/> with
        /// <paramref name="masterVolume"/>. On success, outputs the scaled <paramref name="gain"/> and varied <paramref name="pitch"/>.
        /// </summary>
        public bool TryAcquire(SoundFx fx, double nowSeconds, float masterVolume, out float gain, out float pitch)
        {
            gain = SoundFxSynth.EffectiveVolume(fx, masterVolume);
            pitch = 1f;
            if (gain <= 0f || double.IsNaN(nowSeconds) || double.IsInfinity(nowSeconds))
            {
                gain = 0f;
                return false;
            }

            int index = (int)fx;
            if (index < 0 || index >= KindCount)
            {
                gain = 0f;
                return false;
            }

            SoundFxSpec spec = SoundFxSynth.Spec(fx);
            if (nowSeconds - lastPlayed[index] < spec.MinIntervalSeconds)
            {
                gain = 0f;
                return false;
            }

            List<double> ends = activeEnds[index];
            for (int i = ends.Count - 1; i >= 0; i--)
                if (ends[i] <= nowSeconds) ends.RemoveAt(i);

            if (ends.Count >= spec.MaxSimultaneous)
            {
                gain = 0f;
                return false;
            }

            pitch = Mathf.Clamp(1f + NextSigned() * spec.PitchSpread, 0.5f, 2f);
            lastPlayed[index] = nowSeconds;
            ends.Add(nowSeconds + spec.DurationSeconds / pitch);
            return true;
        }

        float NextSigned()
        {
            rngState ^= rngState << 13;
            rngState ^= rngState >> 17;
            rngState ^= rngState << 5;
            return rngState / (float)uint.MaxValue * 2f - 1f;
        }
    }
}
