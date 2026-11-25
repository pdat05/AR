using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MoleculeAR.Core
{
    /// <summary>
    /// Bộ đọc JSON tối giản cho Core (không dùng JsonUtility để Core chạy được ngoài Unity).
    /// Kết quả: Dictionary&lt;string, object&gt;, List&lt;object&gt;, double, string, bool, null.
    /// </summary>
    public static class MiniJson
    {
        public static object Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var p = new Parser(json);
            var value = p.ParseValue();
            p.SkipWhitespace();
            if (!p.End) throw p.Error("Dư ký tự sau JSON");
            return value;
        }

        sealed class Parser
        {
            readonly string _s;
            int _i;
            public Parser(string s) { _s = s; _i = s.Length > 0 && s[0] == '﻿' ? 1 : 0; }
            public bool End => _i >= _s.Length;

            public FormatException Error(string msg)
            {
                int line = 1;
                for (int k = 0; k < _i && k < _s.Length; k++) if (_s[k] == '\n') line++;
                return new FormatException($"JSON lỗi ở dòng {line}: {msg}");
            }

            public void SkipWhitespace()
            {
                while (!End && char.IsWhiteSpace(_s[_i])) _i++;
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (End) throw Error("Hết dữ liệu");
                char c = _s[_i];
                switch (c)
                {
                    case '{': return ParseObject();
                    case '[': return ParseArray();
                    case '"': return ParseString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default: return ParseNumber();
                }
            }

            void Expect(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) throw Error("Cần '" + word + "'");
                _i += word.Length;
            }

            Dictionary<string, object> ParseObject()
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                _i++; // {
                SkipWhitespace();
                if (!End && _s[_i] == '}') { _i++; return d; }
                while (true)
                {
                    SkipWhitespace();
                    if (End || _s[_i] != '"') throw Error("Cần tên khóa");
                    string key = ParseString();
                    SkipWhitespace();
                    if (End || _s[_i] != ':') throw Error("Cần ':'");
                    _i++;
                    d[key] = ParseValue();
                    SkipWhitespace();
                    if (End) throw Error("Thiếu '}'");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == '}') { _i++; return d; }
                    throw Error("Cần ',' hoặc '}'");
                }
            }

            List<object> ParseArray()
            {
                var list = new List<object>();
                _i++; // [
                SkipWhitespace();
                if (!End && _s[_i] == ']') { _i++; return list; }
                while (true)
                {
                    list.Add(ParseValue());
                    SkipWhitespace();
                    if (End) throw Error("Thiếu ']'");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == ']') { _i++; return list; }
                    throw Error("Cần ',' hoặc ']'");
                }
            }

            string ParseString()
            {
                var sb = new StringBuilder();
                _i++; // "
                while (true)
                {
                    if (End) throw Error("Chuỗi chưa đóng");
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (End) throw Error("Chuỗi chưa đóng");
                    char esc = _s[_i++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw Error("\\u thiếu ký tự");
                            sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _i += 4;
                            break;
                        default: throw Error("Escape lạ: \\" + esc);
                    }
                }
            }

            double ParseNumber()
            {
                int start = _i;
                while (!End && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
                if (start == _i) throw Error("Ký tự lạ '" + _s[_i] + "'");
                return double.Parse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }

        // ---------- Ghi JSON (dùng cho ResultLogger, ProgressStore) ----------

        public static string Serialize(object value)
        {
            var sb = new StringBuilder();
            Write(sb, value);
            return sb.ToString();
        }

        static void Write(StringBuilder sb, object v)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case string s: WriteString(sb, s); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
                case float f: sb.Append(f.ToString("R", CultureInfo.InvariantCulture)); break;
                case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
                case IDictionary<string, object> dict:
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in dict)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        WriteString(sb, kv.Key);
                        sb.Append(':');
                        Write(sb, kv.Value);
                    }
                    sb.Append('}');
                    break;
                case System.Collections.IEnumerable list:
                    sb.Append('[');
                    bool f2 = true;
                    foreach (var item in list)
                    {
                        if (!f2) sb.Append(',');
                        f2 = false;
                        Write(sb, item);
                    }
                    sb.Append(']');
                    break;
                default: WriteString(sb, v.ToString()); break;
            }
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ---------- Tiện ích đọc ----------

        public static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        public static List<object> Arr(object o) => o as List<object> ?? new List<object>();

        public static string Str(Dictionary<string, object> d, string key, string fallback = null) =>
            d != null && d.TryGetValue(key, out var v) && v is string s ? s : fallback;

        public static int Int(Dictionary<string, object> d, string key, int fallback = 0) =>
            d != null && d.TryGetValue(key, out var v) && v is double x ? (int)Math.Round(x) : fallback;

        public static float Float(Dictionary<string, object> d, string key, float fallback = 0f) =>
            d != null && d.TryGetValue(key, out var v) && v is double x ? (float)x : fallback;

        public static bool Bool(Dictionary<string, object> d, string key, bool fallback = false) =>
            d != null && d.TryGetValue(key, out var v) && v is bool b ? b : fallback;

        public static List<string> StrList(Dictionary<string, object> d, string key)
        {
            var result = new List<string>();
            if (d != null && d.TryGetValue(key, out var v))
                foreach (var item in Arr(v)) if (item is string s) result.Add(s);
            return result;
        }

        public static float[] FloatArray(object o)
        {
            var list = Arr(o);
            var result = new float[list.Count];
            for (int i = 0; i < list.Count; i++) result[i] = list[i] is double x ? (float)x : 0f;
            return result;
        }
    }
}
