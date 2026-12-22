using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FlyZone.Core.Text
{
    public enum Language
    {
        English,
        Turkish,
        Arabic,
    }

    /// <summary>
    /// The game's languages, gettext style: the English text is the key; <see cref="Turkish"/> and <see cref="Arabic"/>
    /// hold its translations. Code that shows text passes its English wording through <see cref="T"/> or <see cref="F"/>.
    /// Plain C# apart from loading and saving the choice, so EditMode tests can switch languages freely
    /// (they start in English; the game starts in Turkish until the player chooses another language).
    /// </summary>
    public static class Loc
    {
        internal const string PrefKey = "FlyZone.Language";

        public static Language Current { get; private set; } = Language.English;
        public static bool IsEnglish => Current == Language.English;

        /// <summary>True while the language is written from right to left: panels mirror their contents.</summary>
        public static bool RightToLeft => Current == Language.Arabic;

        static readonly Language[] All = (Language[])Enum.GetValues(typeof(Language));
        static Language Next => All[((int)Current + 1) % All.Length];

        /// <summary>Raised after the language changes, so open panels can redraw.</summary>
        public static event Action Changed;

        /// <summary>English keys asked for in another language that have no translation (tests check it stays empty).</summary>
        public static readonly HashSet<string> Missing = new HashSet<string>();

        static readonly NumberFormatInfo TurkishNumbers = TurkishNumberFormat();

        /// <summary>Numbers: a decimal comma in Turkish, a point in English and Arabic (which keeps the digits 0-9).</summary>
        public static IFormatProvider Culture => Current == Language.Turkish ? TurkishNumbers : (IFormatProvider)CultureInfo.InvariantCulture;

        public static void Set(Language language)
        {
            if (language == Current) return;
            Current = language;
            Changed?.Invoke();
        }

        /// <summary>The next language, round and round.</summary>
        public static void Toggle() => Set(Next);

        /// <summary>The text in the current language; the English text when no translation exists.</summary>
        public static string T(string english)
        {
            if (IsEnglish || string.IsNullOrEmpty(english)) return english;
            var strings = Current == Language.Arabic ? Arabic.Strings : Turkish.Strings;
            if (strings.TryGetValue(english, out var translated)) return translated;
            Missing.Add(english);
            return english;
        }

        /// <summary>
        /// A line of key hints ("Home  Reset     Esc  Back"): a key and what it does stay on one line. They are two spaces
        /// apart, the pairs more.
        /// </summary>
        public static string Keys(string english) => Regex.Replace(T(english), "(?<! )  (?! )", "\u00A0\u00A0");

        /// <summary>A format string in the current language, filled with numbers in the current culture.</summary>
        public static string F(string englishFormat, params object[] args) => string.Format(RightToLeft ? Isolating : Culture, T(englishFormat), args);

        /// <summary>
        /// A piece of text with a direction of its own (a part's name, a signed number) inside a right-to-left sentence:
        /// wrapped in Unicode isolates, so that "−0.04 kg" does not come out as "kg 0.04−".
        /// </summary>
        public static string Isolate(string text) => RightToLeft && text.Length > 0 ? FirstStrongIsolate + text + PopIsolate : text;

        const char FirstStrongIsolate = '\u2068', PopIsolate = '\u2069', NoBreakSpace = '\u00A0';
        static readonly IsolatingFormat Isolating = new IsolatingFormat();

        // Isolates every value that is filled into an Arabic format string.
        sealed class IsolatingFormat : IFormatProvider, ICustomFormatter
        {
            public object GetFormat(Type type) => type == typeof(ICustomFormatter) ? this : CultureInfo.InvariantCulture.GetFormat(type);

            public string Format(string format, object arg, IFormatProvider provider) =>
                Isolate(arg is IFormattable value ? value.ToString(format, CultureInfo.InvariantCulture) : arg?.ToString() ?? "");
        }

        public static string Number(double value, string format) => value.ToString(format, Culture);

        /// <summary>Upper case that knows the Turkish i → İ and ı → I ("Alıcı seçimi" → "ALICI SEÇİMİ"); the invariant culture leaves ı as it is.</summary>
        public static string Upper(string text) =>
            (Current == Language.Turkish ? text.Replace('i', 'İ').Replace('ı', 'I') : text).ToUpperInvariant();

        /// <summary>The key hint for switching: it names the next language, in that language.</summary>
        public static string SwitchHint => Isolate("L  " + NameOf(Next)).Replace(' ', NoBreakSpace);

        /// <summary>A language's name in its own words, so whoever needs it can read it.</summary>
        public static string NameOf(Language language) => language switch
        {
            Language.Turkish => "Türkçe",
            Language.Arabic => "العربية",
            _ => "English",
        };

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
        static void Load() => Current = Parse(PlayerPrefs.GetString(PrefKey, ""));

        internal static Language Parse(string saved) =>
            Enum.TryParse(saved, out Language language) && Enum.IsDefined(typeof(Language), language) ? language : Language.Turkish;

        /// <summary>Switches to the next language and remembers the choice (the in-game key calls this).</summary>
        public static void ToggleAndSave() => SetAndSave(Next);

        /// <summary>Switches to a language and remembers the choice.</summary>
        public static void SetAndSave(Language language)
        {
            Set(language);
            PlayerPrefs.SetString(PrefKey, Current.ToString());
            PlayerPrefs.Save();
        }
    }
}
