using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DropFetch.Core
{
    public static class JsonHelper
    {
        public static string EscapeString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            int len = value.Length;
            int firstSpecial = -1;
            for (int i = 0; i < len; i++)
            {
                char c = value[i];
                if (NeedsEscaping(value, i, c))
                {
                    firstSpecial = i;
                    break;
                }
            }

            if (firstSpecial < 0)
            {
                return value;
            }

            StringBuilder sb = new StringBuilder(len + 16);
            if (firstSpecial > 0)
            {
                sb.Append(value, 0, firstSpecial);
            }

            AppendEscapedRange(sb, value, firstSpecial, len);
            return sb.ToString();
        }

        public static object Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new FormatException("JSON input cannot be null or empty.");
            }

            JsonParser parser = new JsonParser(json);
            return parser.ParseRoot();
        }

        public static string Serialize(object value, bool indented)
        {
            StringBuilder sb = new StringBuilder(256);
            Stack<SerializeFrame> stack = new Stack<SerializeFrame>();
            HashSet<object> activeContainers = new HashSet<object>(ReferenceEqualityComparer.Instance);

            WriteValueOrPush(value, 0, sb, stack, activeContainers);

            while (stack.Count > 0)
            {
                SerializeFrame frame = stack.Peek();
                if (frame.IsObject)
                {
                    if (frame.Index >= frame.Entries.Count)
                    {
                        stack.Pop();
                        activeContainers.Remove(frame.SourceObject);
                        if (indented)
                        {
                            sb.Append('\n');
                            AppendIndent(sb, frame.Depth - 1);
                        }
                        sb.Append('}');
                        continue;
                    }

                    if (frame.Index > 0)
                    {
                        sb.Append(',');
                    }

                    if (indented)
                    {
                        sb.Append('\n');
                        AppendIndent(sb, frame.Depth);
                    }

                    KeyValuePair<string, object> kv = frame.Entries[frame.Index];
                    frame.Index++;

                    sb.Append('"');
                    AppendEscaped(sb, kv.Key != null ? kv.Key : string.Empty);
                    sb.Append('"');
                    sb.Append(indented ? ": " : ":");

                    WriteValueOrPush(kv.Value, frame.Depth, sb, stack, activeContainers);
                }
                else
                {
                    if (frame.Index >= frame.Items.Count)
                    {
                        stack.Pop();
                        activeContainers.Remove(frame.SourceObject);
                        if (indented)
                        {
                            sb.Append('\n');
                            AppendIndent(sb, frame.Depth - 1);
                        }
                        sb.Append(']');
                        continue;
                    }

                    if (frame.Index > 0)
                    {
                        sb.Append(',');
                    }

                    if (indented)
                    {
                        sb.Append('\n');
                        AppendIndent(sb, frame.Depth);
                    }

                    object item = frame.Items[frame.Index];
                    frame.Index++;

                    WriteValueOrPush(item, frame.Depth, sb, stack, activeContainers);
                }
            }

            return sb.ToString();
        }

        public static string GetString(Dictionary<string, object> dict, string key, string fallback)
        {
            if (dict == null || key == null)
            {
                return fallback;
            }

            object value;
            if (!dict.TryGetValue(key, out value) || value == null)
            {
                return fallback;
            }

            string str = value as string;
            if (str != null)
            {
                return str;
            }

            if (value is bool)
            {
                return (bool)value ? "true" : "false";
            }

            if (value is long || value is int || value is short || value is byte ||
                value is sbyte || value is ushort || value is uint || value is ulong ||
                value is double || value is float || value is decimal)
            {
                return Convert.ToString(value, CultureInfo.InvariantCulture);
            }

            return fallback;
        }

        public static long GetLong(Dictionary<string, object> dict, string key, long fallback)
        {
            if (dict == null || key == null)
            {
                return fallback;
            }

            object value;
            if (!dict.TryGetValue(key, out value) || value == null)
            {
                return fallback;
            }

            if (value is long)
            {
                return (long)value;
            }
            if (value is int)
            {
                return (int)value;
            }
            if (value is short)
            {
                return (short)value;
            }
            if (value is byte)
            {
                return (byte)value;
            }
            if (value is sbyte)
            {
                return (sbyte)value;
            }
            if (value is ushort)
            {
                return (ushort)value;
            }
            if (value is uint)
            {
                return (uint)value;
            }
            if (value is ulong)
            {
                ulong ul = (ulong)value;
                return ul <= (ulong)long.MaxValue ? (long)ul : fallback;
            }
            if (value is double)
            {
                return TryConvertDoubleToLong((double)value, fallback);
            }
            if (value is float)
            {
                return TryConvertDoubleToLong((float)value, fallback);
            }
            if (value is decimal)
            {
                decimal dec = (decimal)value;
                if (dec >= long.MinValue && dec <= long.MaxValue)
                {
                    return (long)Math.Round(dec);
                }
                return fallback;
            }

            string str = value as string;
            if (str != null)
            {
                string trimmed = str.Trim();
                long parsedLong;
                if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedLong))
                {
                    return parsedLong;
                }

                double parsedDouble;
                if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out parsedDouble))
                {
                    return TryConvertDoubleToLong(parsedDouble, fallback);
                }
            }

            return fallback;
        }

        public static double GetDouble(Dictionary<string, object> dict, string key, double fallback)
        {
            if (dict == null || key == null)
            {
                return fallback;
            }

            object value;
            if (!dict.TryGetValue(key, out value) || value == null)
            {
                return fallback;
            }

            if (value is double)
            {
                double d = (double)value;
                return (double.IsNaN(d) || double.IsInfinity(d)) ? fallback : d;
            }
            if (value is long)
            {
                return (double)(long)value;
            }
            if (value is int)
            {
                return (double)(int)value;
            }
            if (value is float)
            {
                float f = (float)value;
                return (float.IsNaN(f) || float.IsInfinity(f)) ? fallback : (double)f;
            }
            if (value is decimal)
            {
                return (double)(decimal)value;
            }
            if (value is short || value is byte || value is sbyte || value is ushort || value is uint || value is ulong)
            {
                return Convert.ToDouble(value, CultureInfo.InvariantCulture);
            }

            string str = value as string;
            if (str != null)
            {
                double parsed;
                if (double.TryParse(str.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) &&
                    !double.IsNaN(parsed) && !double.IsInfinity(parsed))
                {
                    return parsed;
                }
            }

            return fallback;
        }

        public static bool GetBool(Dictionary<string, object> dict, string key, bool fallback)
        {
            if (dict == null || key == null)
            {
                return fallback;
            }

            object value;
            if (!dict.TryGetValue(key, out value) || value == null)
            {
                return fallback;
            }

            if (value is bool)
            {
                return (bool)value;
            }
            if (value is long)
            {
                return (long)value != 0L;
            }
            if (value is int)
            {
                return (int)value != 0;
            }
            if (value is double)
            {
                double d = (double)value;
                return !double.IsNaN(d) && Math.Abs(d) > double.Epsilon;
            }

            string str = value as string;
            if (str != null)
            {
                string trimmed = str.Trim();
                if (string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(trimmed, "1", StringComparison.Ordinal))
                {
                    return true;
                }
                if (string.Equals(trimmed, "false", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(trimmed, "0", StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return fallback;
        }

        private static long TryConvertDoubleToLong(double d, long fallback)
        {
            if (double.IsNaN(d) || double.IsInfinity(d))
            {
                return fallback;
            }

            double rounded = Math.Round(d);
            if (rounded < -9223372036854775808.0 || rounded >= 9223372036854775808.0)
            {
                return fallback;
            }

            try
            {
                return Convert.ToInt64(rounded);
            }
            catch (OverflowException)
            {
                return fallback;
            }
        }

        private static bool NeedsEscaping(string value, int index, char c)
        {
            if (c == '"' || c == '\\' || c < 0x20)
            {
                return true;
            }

            if (char.IsHighSurrogate(c))
            {
                return (index + 1 >= value.Length) || !char.IsLowSurrogate(value[index + 1]);
            }

            if (char.IsLowSurrogate(c))
            {
                return (index == 0) || !char.IsHighSurrogate(value[index - 1]);
            }

            return false;
        }

        private static void AppendEscaped(StringBuilder sb, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            AppendEscapedRange(sb, value, 0, value.Length);
        }

        private static void AppendEscapedRange(StringBuilder sb, string value, int startIndex, int length)
        {
            for (int i = startIndex; i < length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"':
                        sb.Append("\\\"");
                        break;
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    case '\b':
                        sb.Append("\\b");
                        break;
                    case '\f':
                        sb.Append("\\f");
                        break;
                    case '\n':
                        sb.Append("\\n");
                        break;
                    case '\r':
                        sb.Append("\\r");
                        break;
                    case '\t':
                        sb.Append("\\t");
                        break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else if (char.IsHighSurrogate(c))
                        {
                            if (i + 1 < length && char.IsLowSurrogate(value[i + 1]))
                            {
                                sb.Append(c);
                                sb.Append(value[i + 1]);
                                i++;
                            }
                            else
                            {
                                sb.Append("\\u");
                                sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            }
                        }
                        else if (char.IsLowSurrogate(c))
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
        }

        private static void AppendIndent(StringBuilder sb, int depth)
        {
            for (int i = 0; i < depth; i++)
            {
                sb.Append("  ");
            }
        }

        private static void WriteValueOrPush(
            object value,
            int depth,
            StringBuilder sb,
            Stack<SerializeFrame> stack,
            HashSet<object> activeContainers)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }

            string str = value as string;
            if (str != null)
            {
                sb.Append('"');
                AppendEscaped(sb, str);
                sb.Append('"');
                return;
            }

            if (value is bool)
            {
                sb.Append((bool)value ? "true" : "false");
                return;
            }

            if (value is int)
            {
                sb.Append(((int)value).ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is long)
            {
                sb.Append(((long)value).ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is double)
            {
                double d = (double)value;
                if (double.IsNaN(d) || double.IsInfinity(d))
                {
                    sb.Append("null");
                }
                else
                {
                    sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                }
                return;
            }

            if (value is float)
            {
                float f = (float)value;
                if (float.IsNaN(f) || float.IsInfinity(f))
                {
                    sb.Append("null");
                }
                else
                {
                    sb.Append(f.ToString("R", CultureInfo.InvariantCulture));
                }
                return;
            }

            if (value is decimal)
            {
                sb.Append(((decimal)value).ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is sbyte || value is byte || value is short || value is ushort ||
                value is uint || value is ulong)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }

            if (value is char)
            {
                sb.Append('"');
                AppendEscaped(sb, ((char)value).ToString());
                sb.Append('"');
                return;
            }

            if (value is Enum)
            {
                sb.Append('"');
                AppendEscaped(sb, value.ToString());
                sb.Append('"');
                return;
            }

            if (value is DateTime)
            {
                sb.Append('"');
                sb.Append(((DateTime)value).ToString("o", CultureInfo.InvariantCulture));
                sb.Append('"');
                return;
            }

            IDictionary<string, object> genericDict = value as IDictionary<string, object>;
            if (genericDict != null)
            {
                if (!activeContainers.Add(genericDict))
                {
                    throw new InvalidOperationException("Circular reference detected during JSON serialization.");
                }

                List<KeyValuePair<string, object>> entries = new List<KeyValuePair<string, object>>(genericDict.Count);
                foreach (KeyValuePair<string, object> kv in genericDict)
                {
                    entries.Add(kv);
                }

                if (entries.Count == 0)
                {
                    activeContainers.Remove(genericDict);
                    sb.Append("{}");
                    return;
                }

                sb.Append('{');
                SerializeFrame objFrame = new SerializeFrame();
                objFrame.IsObject = true;
                objFrame.SourceObject = genericDict;
                objFrame.Entries = entries;
                objFrame.Index = 0;
                objFrame.Depth = depth + 1;
                stack.Push(objFrame);
                return;
            }

            IDictionary nonGenericDict = value as IDictionary;
            if (nonGenericDict != null)
            {
                if (!activeContainers.Add(nonGenericDict))
                {
                    throw new InvalidOperationException("Circular reference detected during JSON serialization.");
                }

                List<KeyValuePair<string, object>> entries = new List<KeyValuePair<string, object>>(nonGenericDict.Count);
                foreach (DictionaryEntry entry in nonGenericDict)
                {
                    string key = entry.Key == null
                        ? string.Empty
                        : Convert.ToString(entry.Key, CultureInfo.InvariantCulture);
                    entries.Add(new KeyValuePair<string, object>(key, entry.Value));
                }

                if (entries.Count == 0)
                {
                    activeContainers.Remove(nonGenericDict);
                    sb.Append("{}");
                    return;
                }

                sb.Append('{');
                SerializeFrame dictFrame = new SerializeFrame();
                dictFrame.IsObject = true;
                dictFrame.SourceObject = nonGenericDict;
                dictFrame.Entries = entries;
                dictFrame.Index = 0;
                dictFrame.Depth = depth + 1;
                stack.Push(dictFrame);
                return;
            }

            IList list = value as IList;
            if (list != null)
            {
                if (!activeContainers.Add(list))
                {
                    throw new InvalidOperationException("Circular reference detected during JSON serialization.");
                }

                List<object> items = new List<object>(list.Count);
                for (int i = 0; i < list.Count; i++)
                {
                    items.Add(list[i]);
                }

                if (items.Count == 0)
                {
                    activeContainers.Remove(list);
                    sb.Append("[]");
                    return;
                }

                sb.Append('[');
                SerializeFrame listFrame = new SerializeFrame();
                listFrame.IsObject = false;
                listFrame.SourceObject = list;
                listFrame.Items = items;
                listFrame.Index = 0;
                listFrame.Depth = depth + 1;
                stack.Push(listFrame);
                return;
            }

            IEnumerable enumerable = value as IEnumerable;
            if (enumerable != null)
            {
                if (!activeContainers.Add(enumerable))
                {
                    throw new InvalidOperationException("Circular reference detected during JSON serialization.");
                }

                List<object> items = new List<object>();
                foreach (object item in enumerable)
                {
                    items.Add(item);
                }

                if (items.Count == 0)
                {
                    activeContainers.Remove(enumerable);
                    sb.Append("[]");
                    return;
                }

                sb.Append('[');
                SerializeFrame enumFrame = new SerializeFrame();
                enumFrame.IsObject = false;
                enumFrame.SourceObject = enumerable;
                enumFrame.Items = items;
                enumFrame.Index = 0;
                enumFrame.Depth = depth + 1;
                stack.Push(enumFrame);
                return;
            }

            string fallbackText = Convert.ToString(value, CultureInfo.InvariantCulture);
            sb.Append('"');
            AppendEscaped(sb, fallbackText != null ? fallbackText : string.Empty);
            sb.Append('"');
        }

        private sealed class SerializeFrame
        {
            public bool IsObject;
            public object SourceObject;
            public List<KeyValuePair<string, object>> Entries;
            public List<object> Items;
            public int Index;
            public int Depth;
        }

        private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();

            public new bool Equals(object x, object y)
            {
                return object.ReferenceEquals(x, y);
            }

            public int GetHashCode(object obj)
            {
                return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
            }
        }

        private sealed class ParseFrame
        {
            public bool IsObject;
            public Dictionary<string, object> Dict;
            public List<object> List;
            public string PendingKey;
        }

        private sealed class JsonParser
        {
            private readonly string _json;
            private readonly int _len;
            private int _pos;

            public JsonParser(string json)
            {
                _json = json;
                _len = json.Length;
                _pos = 0;

                if (_len > 0 && _json[0] == '\uFEFF')
                {
                    _pos = 1;
                }
            }

            public object ParseRoot()
            {
                Stack<ParseFrame> stack = new Stack<ParseFrame>();

                while (true)
                {
                    SkipWhitespace();
                    if (_pos >= _len)
                    {
                        throw new FormatException(string.Format(
                            CultureInfo.InvariantCulture,
                            "Unexpected end of JSON input at position {0}.",
                            _pos));
                    }

                    object value;
                    char c = _json[_pos];

                    if (c == '{')
                    {
                        _pos++;
                        SkipWhitespace();
                        Dictionary<string, object> dict = new Dictionary<string, object>(StringComparer.Ordinal);
                        if (_pos < _len && _json[_pos] == '}')
                        {
                            _pos++;
                            value = dict;
                        }
                        else
                        {
                            string key = ReadObjectKeyAndColon();
                            ParseFrame frame = new ParseFrame();
                            frame.IsObject = true;
                            frame.Dict = dict;
                            frame.PendingKey = key;
                            stack.Push(frame);
                            continue;
                        }
                    }
                    else if (c == '[')
                    {
                        _pos++;
                        SkipWhitespace();
                        List<object> list = new List<object>();
                        if (_pos < _len && _json[_pos] == ']')
                        {
                            _pos++;
                            value = list;
                        }
                        else
                        {
                            ParseFrame frame = new ParseFrame();
                            frame.IsObject = false;
                            frame.List = list;
                            stack.Push(frame);
                            continue;
                        }
                    }
                    else if (c == '"')
                    {
                        value = ParseString();
                    }
                    else if (c == 't')
                    {
                        ConsumeLiteral("true");
                        value = true;
                    }
                    else if (c == 'f')
                    {
                        ConsumeLiteral("false");
                        value = false;
                    }
                    else if (c == 'n')
                    {
                        ConsumeLiteral("null");
                        value = null;
                    }
                    else if (c == '-' || (c >= '0' && c <= '9'))
                    {
                        value = ParseNumber();
                    }
                    else
                    {
                        throw new FormatException(string.Format(
                            CultureInfo.InvariantCulture,
                            "Unexpected character '{0}' at position {1}.",
                            c,
                            _pos));
                    }

                    while (true)
                    {
                        if (stack.Count == 0)
                        {
                            SkipWhitespace();
                            if (_pos < _len)
                            {
                                throw new FormatException(string.Format(
                                    CultureInfo.InvariantCulture,
                                    "Unexpected trailing character '{0}' at position {1}.",
                                    _json[_pos],
                                    _pos));
                            }
                            return value;
                        }

                        ParseFrame parent = stack.Peek();
                        if (parent.IsObject)
                        {
                            parent.Dict[parent.PendingKey] = value;
                            parent.PendingKey = null;

                            SkipWhitespace();
                            if (_pos >= _len)
                            {
                                throw new FormatException(string.Format(
                                    CultureInfo.InvariantCulture,
                                    "Unterminated JSON object at position {0}.",
                                    _pos));
                            }

                            char delim = _json[_pos];
                            if (delim == ',')
                            {
                                _pos++;
                                SkipWhitespace();
                                parent.PendingKey = ReadObjectKeyAndColon();
                                break;
                            }
                            if (delim == '}')
                            {
                                _pos++;
                                stack.Pop();
                                value = parent.Dict;
                                continue;
                            }

                            throw new FormatException(string.Format(
                                CultureInfo.InvariantCulture,
                                "Expected ',' or '}}' in JSON object, found '{0}' at position {1}.",
                                delim,
                                _pos));
                        }
                        else
                        {
                            parent.List.Add(value);

                            SkipWhitespace();
                            if (_pos >= _len)
                            {
                                throw new FormatException(string.Format(
                                    CultureInfo.InvariantCulture,
                                    "Unterminated JSON array at position {0}.",
                                    _pos));
                            }

                            char delim = _json[_pos];
                            if (delim == ',')
                            {
                                _pos++;
                                break;
                            }
                            if (delim == ']')
                            {
                                _pos++;
                                stack.Pop();
                                value = parent.List;
                                continue;
                            }

                            throw new FormatException(string.Format(
                                CultureInfo.InvariantCulture,
                                "Expected ',' or ']' in JSON array, found '{0}' at position {1}.",
                                delim,
                                _pos));
                        }
                    }
                }
            }

            private string ReadObjectKeyAndColon()
            {
                if (_pos >= _len || _json[_pos] != '"')
                {
                    throw new FormatException(string.Format(
                        CultureInfo.InvariantCulture,
                        "Expected JSON string property name at position {0}.",
                        _pos));
                }

                string key = ParseString();
                SkipWhitespace();

                if (_pos >= _len || _json[_pos] != ':')
                {
                    throw new FormatException(string.Format(
                        CultureInfo.InvariantCulture,
                        "Expected ':' after property name at position {0}.",
                        _pos));
                }

                _pos++;
                return key;
            }

            private void SkipWhitespace()
            {
                while (_pos < _len)
                {
                    char c = _json[_pos];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    {
                        _pos++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            private void ConsumeLiteral(string literal)
            {
                int litLen = literal.Length;
                if (_pos + litLen > _len)
                {
                    throw new FormatException(string.Format(
                        CultureInfo.InvariantCulture,
                        "Unexpected end of JSON while reading '{0}' at position {1}.",
                        literal,
                        _pos));
                }

                for (int i = 0; i < litLen; i++)
                {
                    if (_json[_pos + i] != literal[i])
                    {
                        throw new FormatException(string.Format(
                            CultureInfo.InvariantCulture,
                            "Invalid token at position {0}; expected '{1}'.",
                            _pos,
                            literal));
                    }
                }

                _pos += litLen;
            }

            private string ParseString()
            {
                int quotePos = _pos;
                _pos++; // consume opening '"'
                int chunkStart = _pos;
                StringBuilder sb = null;

                while (_pos < _len)
                {
                    char c = _json[_pos];
                    if (c == '"')
                    {
                        int endPos = _pos;
                        _pos++; // consume closing '"'
                        if (sb == null)
                        {
                            return _json.Substring(chunkStart, endPos - chunkStart);
                        }
                        if (endPos > chunkStart)
                        {
                            sb.Append(_json, chunkStart, endPos - chunkStart);
                        }
                        return sb.ToString();
                    }

                    if (c == '\\')
                    {
                        if (sb == null)
                        {
                            sb = new StringBuilder(Math.Max(16, (_pos - chunkStart) + 16));
                        }
                        if (_pos > chunkStart)
                        {
                            sb.Append(_json, chunkStart, _pos - chunkStart);
                        }

                        _pos++; // consume '\'
                        if (_pos >= _len)
                        {
                            throw new FormatException(string.Format(
                                CultureInfo.InvariantCulture,
                                "Unterminated escape sequence at position {0}.",
                                _pos));
                        }

                        char esc = _json[_pos];
                        _pos++;
                        switch (esc)
                        {
                            case '"':
                                sb.Append('"');
                                break;
                            case '\\':
                                sb.Append('\\');
                                break;
                            case '/':
                                sb.Append('/');
                                break;
                            case 'b':
                                sb.Append('\b');
                                break;
                            case 'f':
                                sb.Append('\f');
                                break;
                            case 'n':
                                sb.Append('\n');
                                break;
                            case 'r':
                                sb.Append('\r');
                                break;
                            case 't':
                                sb.Append('\t');
                                break;
                            case 'u':
                                int codeUnit = ReadHex4();
                                if (codeUnit >= 0xD800 && codeUnit <= 0xDBFF)
                                {
                                    if (_pos + 6 <= _len && _json[_pos] == '\\' && _json[_pos + 1] == 'u')
                                    {
                                        int savedPos = _pos;
                                        _pos += 2;
                                        int lowUnit = ReadHex4();
                                        if (lowUnit >= 0xDC00 && lowUnit <= 0xDFFF)
                                        {
                                            int codePoint = 0x10000 + ((codeUnit - 0xD800) << 10) + (lowUnit - 0xDC00);
                                            sb.Append(char.ConvertFromUtf32(codePoint));
                                        }
                                        else
                                        {
                                            _pos = savedPos;
                                            sb.Append((char)codeUnit);
                                        }
                                    }
                                    else
                                    {
                                        sb.Append((char)codeUnit);
                                    }
                                }
                                else
                                {
                                    sb.Append((char)codeUnit);
                                }
                                break;
                            default:
                                throw new FormatException(string.Format(
                                    CultureInfo.InvariantCulture,
                                    "Invalid escape character '\\{0}' at position {1}.",
                                    esc,
                                    _pos - 1));
                        }

                        chunkStart = _pos;
                        continue;
                    }

                    if (c < 0x20)
                    {
                        throw new FormatException(string.Format(
                            CultureInfo.InvariantCulture,
                            "Unescaped control character 0x{0:X2} in string at position {1}.",
                            (int)c,
                            _pos));
                    }

                    _pos++;
                }

                throw new FormatException(string.Format(
                    CultureInfo.InvariantCulture,
                    "Unterminated JSON string starting at position {0}.",
                    quotePos));
            }

            private int ReadHex4()
            {
                if (_pos + 4 > _len)
                {
                    throw new FormatException(string.Format(
                        CultureInfo.InvariantCulture,
                        "Incomplete \\uXXXX escape at position {0}.",
                        _pos));
                }

                int value = 0;
                for (int i = 0; i < 4; i++)
                {
                    char h = _json[_pos + i];
                    int digit;
                    if (h >= '0' && h <= '9')
                    {
                        digit = h - '0';
                    }
                    else if (h >= 'a' && h <= 'f')
                    {
                        digit = 10 + (h - 'a');
                    }
                    else if (h >= 'A' && h <= 'F')
                    {
                        digit = 10 + (h - 'A');
                    }
                    else
                    {
                        throw new FormatException(string.Format(
                            CultureInfo.InvariantCulture,
                            "Invalid hex digit '{0}' in \\uXXXX escape at position {1}.",
                            h,
                            _pos + i));
                    }

                    value = (value << 4) | digit;
                }

                _pos += 4;
                return value;
            }

            private object ParseNumber()
            {
                int start = _pos;
                bool isFloat = false;

                if (_pos < _len && _json[_pos] == '-')
                {
                    _pos++;
                }

                if (_pos >= _len)
                {
                    throw new FormatException(string.Format(
                        CultureInfo.InvariantCulture,
                        "Invalid JSON number at position {0}.",
                        start));
                }

                char firstDigit = _json[_pos];
                if (firstDigit == '0')
                {
                    _pos++;
                    if (_pos < _len && _json[_pos] >= '0' && _json[_pos] <= '9')
                    {
                        throw new FormatException(string.Format(
                            CultureInfo.InvariantCulture,
                            "Leading zeros are not allowed in JSON numbers at position {0}.",
                            start));
                    }
                }
                else if (firstDigit >= '1' && firstDigit <= '9')
                {
                    _pos++;
                    while (_pos < _len && _json[_pos] >= '0' && _json[_pos] <= '9')
                    {
                        _pos++;
                    }
                }
                else
                {
                    throw new FormatException(string.Format(
                        CultureInfo.InvariantCulture,
                        "Invalid JSON number at position {0}.",
                        start));
                }

                if (_pos < _len && _json[_pos] == '.')
                {
                    isFloat = true;
                    _pos++;
                    int fracStart = _pos;
                    while (_pos < _len && _json[_pos] >= '0' && _json[_pos] <= '9')
                    {
                        _pos++;
                    }
                    if (_pos == fracStart)
                    {
                        throw new FormatException(string.Format(
                            CultureInfo.InvariantCulture,
                            "Expected digit after decimal point at position {0}.",
                            _pos));
                    }
                }

                if (_pos < _len && (_json[_pos] == 'e' || _json[_pos] == 'E'))
                {
                    isFloat = true;
                    _pos++;
                    if (_pos < _len && (_json[_pos] == '+' || _json[_pos] == '-'))
                    {
                        _pos++;
                    }
                    int expStart = _pos;
                    while (_pos < _len && _json[_pos] >= '0' && _json[_pos] <= '9')
                    {
                        _pos++;
                    }
                    if (_pos == expStart)
                    {
                        throw new FormatException(string.Format(
                            CultureInfo.InvariantCulture,
                            "Expected digit in exponent at position {0}.",
                            _pos));
                    }
                }

                string token = _json.Substring(start, _pos - start);
                if (!isFloat)
                {
                    long longValue;
                    if (long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out longValue))
                    {
                        return longValue;
                    }
                }

                double doubleValue;
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out doubleValue) &&
                    !double.IsNaN(doubleValue) && !double.IsInfinity(doubleValue))
                {
                    return doubleValue;
                }

                throw new FormatException(string.Format(
                    CultureInfo.InvariantCulture,
                    "Numeric value '{0}' is out of range at position {1}.",
                    token,
                    start));
            }
        }
    }
}
