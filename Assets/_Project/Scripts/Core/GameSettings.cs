using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlyZone.Core
{
    /// <summary>How hard the wind blows, as a multiple of the drone config's wind.</summary>
    public enum WindStrength
    {
        Off,
        Light,
        Strong,
    }

    /// <summary>The missions a learner can choose in the Hangar.</summary>
    public enum MissionChoice
    {
        Training,
        SearchRescue,
    }

    /// <summary>Where <see cref="GameSettings"/> keeps its values.</summary>
    public interface ISettingsStore
    {
        bool HasKey(string key);
        int GetInt(string key, int fallback);
        float GetFloat(string key, float fallback);
        string GetString(string key, string fallback);
        void SetInt(string key, int value);
        void SetFloat(string key, float value);
        void SetString(string key, string value);
        void DeleteKey(string key);
        void Save();
    }

    /// <summary>The real store: Unity's PlayerPrefs, kept between sessions.</summary>
    public sealed class PlayerPrefsStore : ISettingsStore
    {
        public bool HasKey(string key) => PlayerPrefs.HasKey(key);
        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
        public float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
        public string GetString(string key, string fallback) => PlayerPrefs.GetString(key, fallback);
        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        public void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);
        public void SetString(string key, string value) => PlayerPrefs.SetString(key, value);
        public void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
        public void Save() => PlayerPrefs.Save();
    }

    /// <summary>A store in memory, for tests.</summary>
    public sealed class MemorySettingsStore : ISettingsStore
    {
        readonly Dictionary<string, float> values = new Dictionary<string, float>();
        readonly Dictionary<string, string> strings = new Dictionary<string, string>();
        public bool HasKey(string key) => values.ContainsKey(key) || strings.ContainsKey(key);
        public int GetInt(string key, int fallback) => values.TryGetValue(key, out float v) ? (int)v : fallback;
        public float GetFloat(string key, float fallback) => values.TryGetValue(key, out float v) ? v : fallback;
        public string GetString(string key, string fallback) => strings.TryGetValue(key, out string v) ? v : fallback;
        public void SetInt(string key, int value) => values[key] = value;
        public void SetFloat(string key, float value) => values[key] = value;
        public void SetString(string key, string value) => strings[key] = value;
        public void DeleteKey(string key)
        {
            values.Remove(key);
            strings.Remove(key);
        }
        public void Save() { }
    }

    /// <summary>
    /// The player's settings (settings menu, Esc), saved between sessions. Hangar, UI and the drone all read them here,
    /// so the UI never needs the drone's assembly. Changing one saves it and raises <see cref="Changed"/>.
    /// </summary>
    public static class GameSettings
    {
        public const WindStrength DefaultWind = WindStrength.Light;
        public const float DefaultVolume = 1f;
        // Same as the keyboard tuning's default deflection (FlyZone.Drone.Input.KeyboardTuning.DefaultAxisScale).
        public const float DefaultSensitivity = 0.6f;
        public const float MinSensitivity = 0.2f;
        public const float MaxSensitivity = 1f;
        public const bool DefaultAcroAllowed = true;

        /// <summary>What suits this computer's graphics.</summary>
        public static PictureQuality DefaultQuality => Picture.Suggested;

        const string AcroKey = "FlyZone.AcroAllowed";
        const string WindKey = "FlyZone.Wind";
        const string VolumeKey = "FlyZone.Volume";
        const string SensitivityKey = "FlyZone.Sensitivity";
        const string QualityKey = "FlyZone.Quality";
        const string LookKey = "FlyZone.Look.";
        const string MissionKey = "FlyZone.Mission";

        static ISettingsStore store = new PlayerPrefsStore();

        /// <summary>Shared store for sibling settings classes in FlyZone.Core.</summary>
        internal static ISettingsStore Store => store;

        /// <summary>Raised after any setting changes.</summary>
        public static event Action Changed;

        /// <summary>Swaps the store (tests). Returns the previous one.</summary>
        public static ISettingsStore UseStore(ISettingsStore next)
        {
            ISettingsStore previous = store;
            store = next ?? new PlayerPrefsStore();
            AltitudeHoldChoice = null;
            return previous;
        }

        /// <summary>
        /// Whether the player switched the hover assist on or off for this flight, or null if they did neither. Not saved:
        /// it is on again for the next flight, also for the next learner at the same computer.
        /// </summary>
        public static bool? AltitudeHoldChoice { get; private set; }

        /// <summary>The drone config's assist default, set by the drone when it starts (not saved).</summary>
        public static bool AltitudeHoldDefault { get; set; } = true;

        /// <summary>Whether the assist is on: the player's choice, else <see cref="AltitudeHoldDefault"/>.</summary>
        public static bool AltitudeHoldOn => AltitudeHoldChoice ?? AltitudeHoldDefault;

        /// <summary>Whether the assist is on: the player's choice, else <paramref name="fallback"/> (the drone config's default).</summary>
        public static bool AltitudeHold(bool fallback) => AltitudeHoldChoice ?? fallback;

        public static void SetAltitudeHold(bool on)
        {
            if (AltitudeHoldChoice == on) return;
            AltitudeHoldChoice = on;
            Changed?.Invoke();
        }

        /// <summary>The flight is over: the next one starts with the drone's default. Quiet, because nobody flies any more.</summary>
        public static void ForgetAltitudeHold() => AltitudeHoldChoice = null;

        public static bool AcroAllowed => store.GetInt(AcroKey, DefaultAcroAllowed ? 1 : 0) != 0;

        public static void SetAcroAllowed(bool allowed)
        {
            if (AcroAllowed == allowed && store.HasKey(AcroKey)) return;
            store.SetInt(AcroKey, allowed ? 1 : 0);
            Commit();
        }

        public static WindStrength Wind
        {
            get
            {
                int value = store.GetInt(WindKey, (int)DefaultWind);
                return Enum.IsDefined(typeof(WindStrength), value) ? (WindStrength)value : DefaultWind;
            }
        }

        public static void SetWind(WindStrength wind)
        {
            if (!Enum.IsDefined(typeof(WindStrength), wind)) wind = DefaultWind;
            if (Wind == wind && store.HasKey(WindKey)) return;
            store.SetInt(WindKey, (int)wind);
            Commit();
        }

        /// <summary>Multiple of the config wind for a strength: still air, as configured, or 2.5 times stronger.</summary>
        public static float WindScale(WindStrength wind) => wind switch
        {
            WindStrength.Off => 0f,
            WindStrength.Strong => 2.5f,
            _ => 1f,
        };

        public static float Volume => ClampVolume(store.GetFloat(VolumeKey, DefaultVolume));

        public static void SetVolume(float volume)
        {
            volume = ClampVolume(volume);
            if (Mathf.Approximately(Volume, volume) && store.HasKey(VolumeKey)) return;
            store.SetFloat(VolumeKey, volume);
            Commit();
        }

        /// <summary>Stick deflection a held arrow key gives, in [<see cref="MinSensitivity"/>, <see cref="MaxSensitivity"/>].</summary>
        public static float Sensitivity => ClampSensitivity(store.GetFloat(SensitivityKey, DefaultSensitivity));

        public static void SetSensitivity(float sensitivity)
        {
            sensitivity = ClampSensitivity(sensitivity);
            if (Mathf.Approximately(Sensitivity, sensitivity) && store.HasKey(SensitivityKey)) return;
            store.SetFloat(SensitivityKey, sensitivity);
            Commit();
        }

        public static PictureQuality Quality
        {
            get
            {
                int value = store.GetInt(QualityKey, (int)DefaultQuality);
                return Enum.IsDefined(typeof(PictureQuality), value) ? (PictureQuality)value : DefaultQuality;
            }
        }

        public static void SetQuality(PictureQuality quality)
        {
            if (!Enum.IsDefined(typeof(PictureQuality), quality)) quality = DefaultQuality;
            if (Quality == quality && store.HasKey(QualityKey)) return;
            store.SetInt(QualityKey, (int)quality);
            Commit();
        }

        /// <summary>Whether the game fills the screen (kept by Unity between sessions).</summary>
        public static bool FullScreen => Picture.IsFullScreen();

        public static void SetFullScreen(bool full)
        {
            if (FullScreen == full) return;
            Picture.MakeFullScreen(full);
            Changed?.Invoke();
        }

        /// <summary>The mission the next flight flies.</summary>
        public static MissionChoice Mission
        {
            get
            {
                int value = store.GetInt(MissionKey, 0);
                return Enum.IsDefined(typeof(MissionChoice), value) ? (MissionChoice)value : MissionChoice.Training;
            }
        }

        public static void SetMission(MissionChoice mission)
        {
            if (!Enum.IsDefined(typeof(MissionChoice), mission) || mission == Mission) return;
            store.SetInt(MissionKey, (int)mission);
            Commit();
        }

        /// <summary>The next mission of the list, round and round.</summary>
        public static void NextMission() => SetMission((MissionChoice)(((int)Mission + 1) % Enum.GetValues(typeof(MissionChoice)).Length));

        /// <summary>The colour chosen for a part of the drone: an index into <see cref="DroneLook.Choices"/>, 0 until one was chosen.</summary>
        public static int Look(LookPart part)
        {
            int index = store.GetInt(LookKey + part, 0);
            return index >= 0 && index < DroneLook.Choices(part).Length ? index : 0;
        }

        public static void SetLook(LookPart part, int index)
        {
            if (index < 0 || index >= DroneLook.Choices(part).Length || index == Look(part)) return;
            store.SetInt(LookKey + part, index);
            Commit();
        }

        /// <summary>Puts every setting of the settings menu back to its default, not the drone's colours or the mission (the assist goes back to the drone config's choice).</summary>
        public static void ResetToDefaults()
        {
            store.SetInt(AcroKey, DefaultAcroAllowed ? 1 : 0);
            store.SetInt(WindKey, (int)DefaultWind);
            store.SetFloat(VolumeKey, DefaultVolume);
            store.SetFloat(SensitivityKey, DefaultSensitivity);
            store.DeleteKey(QualityKey);
            AltitudeHoldChoice = null;
            SetFullScreen(true);
            Commit();
        }

        static float ClampVolume(float v) => float.IsFinite(v) ? Mathf.Clamp01(v) : DefaultVolume;

        static float ClampSensitivity(float v) =>
            float.IsFinite(v) ? Mathf.Clamp(v, MinSensitivity, MaxSensitivity) : DefaultSensitivity;

        static void Commit()
        {
            store.Save();
            Apply();
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply()
        {
            AudioListener.volume = Volume;
            Picture.Apply(Quality);
        }
    }
}
