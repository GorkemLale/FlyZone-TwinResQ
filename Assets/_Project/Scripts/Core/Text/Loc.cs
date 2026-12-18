using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FlyZone.Core.Text
{
    public enum Language
    {
        English,
        Turkish,
    }

    /// <summary>
    /// The game's languages, gettext style: the English text is the key and <see cref="Turkish"/> holds its
    /// translation. Code that shows text passes its English wording through <see cref="T"/> or <see cref="F"/>.
    /// Plain C# apart from loading and saving the choice, so EditMode tests can switch languages freely
    /// (they start in English; the game starts in Turkish unless the player chose English before).
    /// </summary>
    public static class Loc
    {
        const string PrefKey = "FlyZone.Language";

        public static Language Current { get; private set; } = Language.English;
        public static bool IsEnglish => Current == Language.English;

        /// <summary>Raised after the language changes, so open panels can redraw.</summary>
        public static event Action Changed;

        /// <summary>English keys asked for in Turkish that have no translation (tests check it stays empty).</summary>
        public static readonly HashSet<string> Missing = new HashSet<string>();

        static readonly NumberFormatInfo TurkishNumbers = TurkishNumberFormat();

        /// <summary>Numbers: a decimal comma in Turkish, a point in English.</summary>
        public static IFormatProvider Culture => IsEnglish ? CultureInfo.InvariantCulture : (IFormatProvider)TurkishNumbers;

        public static void Set(Language language)
        {
            if (language == Current) return;
            Current = language;
            Changed?.Invoke();
        }

        public static void Toggle() => Set(IsEnglish ? Language.Turkish : Language.English);

        /// <summary>The text in the current language; the English text when no translation exists.</summary>
        public static string T(string english)
        {
            if (IsEnglish || string.IsNullOrEmpty(english)) return english;
            if (Turkish.Strings.TryGetValue(english, out var turkish)) return turkish;
            Missing.Add(english);
            return english;
        }

        /// <summary>A format string in the current language, filled with numbers in the current culture.</summary>
        public static string F(string englishFormat, params object[] args) => string.Format(Culture, T(englishFormat), args);

        public static string Number(double value, string format) => value.ToString(format, Culture);

        /// <summary>Upper case that knows the Turkish dotted İ ("Eğitim uçuşu" → "EĞİTİM UÇUŞU").</summary>
        public static string Upper(string text) =>
            IsEnglish ? text.ToUpperInvariant() : text.Replace('i', 'İ').ToUpperInvariant();

        /// <summary>The key hint for switching: it names the other language, in that language.</summary>
        public static string SwitchHint => IsEnglish ? "L  Türkçe" : "L  English";

        static NumberFormatInfo TurkishNumberFormat()
        {
            var format = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
            format.NumberDecimalSeparator = ",";
            format.NumberGroupSeparator = ".";
            format.PercentDecimalSeparator = ",";
            return format;
        }

        // ---- the player's choice, kept between sessions ----

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Load() => Current = PlayerPrefs.GetString(PrefKey, nameof(Language.Turkish)) == nameof(Language.English)
            ? Language.English
            : Language.Turkish;

        /// <summary>Switches language and remembers the choice (the in-game key calls this).</summary>
        public static void ToggleAndSave()
        {
            Toggle();
            PlayerPrefs.SetString(PrefKey, Current.ToString());
            PlayerPrefs.Save();
        }
    }
}
