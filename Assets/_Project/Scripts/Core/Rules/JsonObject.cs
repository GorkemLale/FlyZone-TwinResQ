using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace FlyZone.Core.Rules
{
    // Reader for the schema-validated catalog and fixtures. JsonUtility would
    // lose the distinction between a missing rating and a measured zero.
    internal sealed class JsonObject : Dictionary<string, object>
    {
        public string Text(string key) => (string)this[key];
        public JsonObject Object(string key) => (JsonObject)this[key];
        public IEnumerable<JsonObject> Objects(string key) => ((List<object>)this[key]).Cast<JsonObject>();
        public double? Number(string key) => TryGetValue(key, out var value) ? (double?)value : null;
        public string[] Strings(string key) => TryGetValue(key, out var value)
            ? ((List<object>)value).Cast<string>().ToArray() : Array.Empty<string>();

        private static readonly Regex Token = new Regex(
            @"\G\s*(""(?:[^""\\]|\\.)*""|[{}\[\],:]|null|true|false|-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)");

        public static JsonObject Parse(string json)
        {
            int offset = 0;
            string Next()
            {
                var match = Token.Match(json, offset);
                if (!match.Success) throw new FormatException($"Invalid JSON at {offset}");
                offset += match.Length;
                return match.Groups[1].Value;
            }

            object Read(string token)
            {
                switch (token)
                {
                    case "{":
                        var obj = new JsonObject();
                        var key = Next();
                        if (key == "}") return obj;
                        while (true)
                        {
                            var name = (string)Read(key);
                            if (Next() != ":") throw new FormatException("Expected colon");
                            obj.Add(name, Read(Next()));
                            var separator = Next();
                            if (separator == "}") return obj;
                            if (separator != ",") throw new FormatException("Expected comma");
                            key = Next();
                        }
                    case "[":
                        var items = new List<object>();
                        var item = Next();
                        if (item == "]") return items;
                        while (true)
                        {
                            items.Add(Read(item));
                            var separator = Next();
                            if (separator == "]") return items;
                            if (separator != ",") throw new FormatException("Expected comma");
                            item = Next();
                        }
                    case "null": return null;
                    case "true": return true;
                    case "false": return false;
                    default:
                        return token[0] == '"'
                            ? (object)Regex.Unescape(token.Substring(1, token.Length - 2))
                            : double.Parse(token, CultureInfo.InvariantCulture);
                }
            }

            var root = (JsonObject)Read(Next());
            if (json.Substring(offset).Trim().Length != 0) throw new FormatException("Trailing JSON");
            return root;
        }
    }
}
