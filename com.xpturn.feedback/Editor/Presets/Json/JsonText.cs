using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace xpTURN.Feedback.Editor
{
    internal enum JsonKind
    {
        Null,
        Bool,
        Number,
        String,
        Array,
        Object,
    }

    // one value of a JSON text — an object keeps its members in their order · a number keeps its source text · each value
    // knows where it starts (1-based line and column)
    internal sealed class JsonNode
    {
        internal JsonKind Kind;
        internal bool Bool;
        internal double Number;
        internal string Text;
        internal List<JsonNode> Items;
        internal List<KeyValuePair<string, JsonNode>> Members;
        internal int Line;
        internal int Column;

        internal static JsonNode Null() => new JsonNode { Kind = JsonKind.Null };
        internal static JsonNode Of(bool value) => new JsonNode { Kind = JsonKind.Bool, Bool = value };
        internal static JsonNode Of(string value) => value == null ? Null() : new JsonNode { Kind = JsonKind.String, Text = value };
        internal static JsonNode Of(long value) => new JsonNode { Kind = JsonKind.Number, Number = value, Text = value.ToString(CultureInfo.InvariantCulture) };

        // a float as the shortest text that reads back to the same float · NaN and the infinities, which JSON has no number
        // for, as the strings the reader takes back
        internal static JsonNode Of(float value)
        {
            if (float.IsNaN(value))
                return Of("NaN");
            if (float.IsInfinity(value))
                return Of(value > 0 ? "Infinity" : "-Infinity");
            return new JsonNode { Kind = JsonKind.Number, Number = value, Text = value.ToString("R", CultureInfo.InvariantCulture) };
        }

        internal static JsonNode Of(double value)
        {
            if (double.IsNaN(value))
                return Of("NaN");
            if (double.IsInfinity(value))
                return Of(value > 0 ? "Infinity" : "-Infinity");
            return new JsonNode { Kind = JsonKind.Number, Number = value, Text = value.ToString("R", CultureInfo.InvariantCulture) };
        }

        internal static JsonNode NewArray() => new JsonNode { Kind = JsonKind.Array, Items = new List<JsonNode>() };
        internal static JsonNode NewObject() => new JsonNode { Kind = JsonKind.Object, Members = new List<KeyValuePair<string, JsonNode>>() };

        internal JsonNode Add(JsonNode item)
        {
            Items.Add(item);
            return this;
        }

        internal JsonNode Add(string key, JsonNode value)
        {
            Members.Add(new KeyValuePair<string, JsonNode>(key, value));
            return this;
        }

        internal string Where => "line " + Line + ", column " + Column;

        internal static string KindName(JsonKind kind)
        {
            switch (kind)
            {
                case JsonKind.Null: return "null";
                case JsonKind.Bool: return "true or false";
                case JsonKind.Number: return "a number";
                case JsonKind.String: return "a string";
                case JsonKind.Array: return "an array";
                default: return "an object";
            }
        }
    }

    // a strict JSON reader (no comments, no trailing commas, a key once per object) and a writer that indents by two spaces
    // and keeps an array of plain values on one line. Numbers in the invariant culture
    internal static class JsonText
    {
        internal static JsonNode Parse(string text, out string error)
        {
            error = null;
            if (text == null)
            {
                error = "line 1, column 1: no text";
                return null;
            }
            var reader = new Reader(text);
            try
            {
                reader.SkipSpace();
                JsonNode root = reader.Value(0);
                reader.SkipSpace();
                if (!reader.AtEnd)
                    reader.Fail("text after the end of the JSON value");
                return root;
            }
            catch (JsonSyntaxError e)
            {
                error = e.Message;
                return null;
            }
        }

        internal static string Write(JsonNode node)
        {
            var sb = new StringBuilder();
            Write(sb, node, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        static bool Plain(JsonNode node) => node.Kind != JsonKind.Array && node.Kind != JsonKind.Object;

        // an array of plain values, or of arrays of plain values, stays on one line
        static bool OneLine(JsonNode array)
        {
            foreach (JsonNode item in array.Items)
            {
                if (Plain(item))
                    continue;
                if (item.Kind != JsonKind.Array)
                    return false;
                foreach (JsonNode inner in item.Items)
                {
                    if (!Plain(inner))
                        return false;
                }
            }
            return true;
        }

        static void Write(StringBuilder sb, JsonNode node, int depth)
        {
            switch (node.Kind)
            {
                case JsonKind.Null:
                    sb.Append("null");
                    break;
                case JsonKind.Bool:
                    sb.Append(node.Bool ? "true" : "false");
                    break;
                case JsonKind.Number:
                    sb.Append(node.Text ?? node.Number.ToString("R", CultureInfo.InvariantCulture));
                    break;
                case JsonKind.String:
                    Quote(sb, node.Text);
                    break;
                case JsonKind.Array:
                    if (node.Items.Count == 0)
                    {
                        sb.Append("[]");
                    }
                    else if (OneLine(node))
                    {
                        sb.Append('[');
                        for (int i = 0; i < node.Items.Count; i++)
                        {
                            if (i > 0)
                                sb.Append(", ");
                            Write(sb, node.Items[i], depth);
                        }
                        sb.Append(']');
                    }
                    else
                    {
                        sb.Append("[\n");
                        for (int i = 0; i < node.Items.Count; i++)
                        {
                            Indent(sb, depth + 1);
                            Write(sb, node.Items[i], depth + 1);
                            sb.Append(i + 1 < node.Items.Count ? ",\n" : "\n");
                        }
                        Indent(sb, depth);
                        sb.Append(']');
                    }
                    break;
                default:
                    if (node.Members.Count == 0)
                    {
                        sb.Append("{}");
                        break;
                    }
                    sb.Append("{\n");
                    for (int i = 0; i < node.Members.Count; i++)
                    {
                        Indent(sb, depth + 1);
                        Quote(sb, node.Members[i].Key);
                        sb.Append(": ");
                        Write(sb, node.Members[i].Value, depth + 1);
                        sb.Append(i + 1 < node.Members.Count ? ",\n" : "\n");
                    }
                    Indent(sb, depth);
                    sb.Append('}');
                    break;
            }
        }

        static void Indent(StringBuilder sb, int depth) => sb.Append(' ', depth * 2);

        static void Quote(StringBuilder sb, string s)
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
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20)
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        sealed class JsonSyntaxError : Exception
        {
            internal JsonSyntaxError(string message) : base(message)
            {
            }
        }

        sealed class Reader
        {
            const int MaxDepth = 64;

            readonly string m_Text;
            int m_At;
            int m_Line = 1;
            int m_LineStart;

            internal Reader(string text)
            {
                m_Text = text;
                if (m_Text.Length > 0 && m_Text[0] == '﻿')
                    m_At = m_LineStart = 1;
            }

            internal bool AtEnd => m_At >= m_Text.Length;

            int Column => m_At - m_LineStart + 1;

            internal void Fail(string message) => throw new JsonSyntaxError("line " + m_Line + ", column " + Column + ": " + message);

            internal void SkipSpace()
            {
                while (m_At < m_Text.Length)
                {
                    char c = m_Text[m_At];
                    if (c == '\n')
                    {
                        m_At++;
                        m_Line++;
                        m_LineStart = m_At;
                    }
                    else if (c == ' ' || c == '\t' || c == '\r')
                    {
                        m_At++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            JsonNode Start(JsonKind kind) => new JsonNode { Kind = kind, Line = m_Line, Column = Column };

            internal JsonNode Value(int depth)
            {
                if (depth > MaxDepth)
                    Fail("nested deeper than " + MaxDepth);
                if (AtEnd)
                    Fail("a value was expected, the text ended");
                char c = m_Text[m_At];
                switch (c)
                {
                    case '{':
                        return Object(depth);
                    case '[':
                        return Array(depth);
                    case '"':
                    {
                        JsonNode n = Start(JsonKind.String);
                        n.Text = String();
                        return n;
                    }
                    case 't':
                        return Word("true", JsonKind.Bool, true);
                    case 'f':
                        return Word("false", JsonKind.Bool, false);
                    case 'n':
                        return Word("null", JsonKind.Null, false);
                }
                if (c == '-' || (c >= '0' && c <= '9'))
                    return NumberValue();
                Fail("a value was expected, found '" + c + "'");
                return null;
            }

            JsonNode Word(string word, JsonKind kind, bool value)
            {
                JsonNode n = Start(kind);
                if (string.CompareOrdinal(m_Text, m_At, word, 0, word.Length) != 0)
                    Fail("a value was expected");
                m_At += word.Length;
                n.Bool = value;
                return n;
            }

            JsonNode NumberValue()
            {
                JsonNode n = Start(JsonKind.Number);
                int start = m_At;
                if (Peek('-'))
                    m_At++;
                if (Peek('0'))
                {
                    m_At++;
                }
                else if (Digit())
                {
                    while (Digit())
                        m_At++;
                }
                else
                {
                    Fail("a digit was expected");
                }
                if (Peek('.'))
                {
                    m_At++;
                    if (!Digit())
                        Fail("a digit was expected after the point");
                    while (Digit())
                        m_At++;
                }
                if (Peek('e') || Peek('E'))
                {
                    m_At++;
                    if (Peek('+') || Peek('-'))
                        m_At++;
                    if (!Digit())
                        Fail("a digit was expected in the exponent");
                    while (Digit())
                        m_At++;
                }
                n.Text = m_Text.Substring(start, m_At - start);
                if (!double.TryParse(n.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out n.Number))
                    Fail("not a number: " + n.Text);
                return n;
            }

            bool Peek(char c) => m_At < m_Text.Length && m_Text[m_At] == c;
            bool Digit() => m_At < m_Text.Length && m_Text[m_At] >= '0' && m_Text[m_At] <= '9';

            string String()
            {
                m_At++;
                var sb = new StringBuilder();
                while (true)
                {
                    if (AtEnd)
                        Fail("the string has no closing quote");
                    char c = m_Text[m_At];
                    if (c == '"')
                    {
                        m_At++;
                        return sb.ToString();
                    }
                    if (c == '\n' || c < 0x20)
                        Fail("a control character in a string — write it as an escape");
                    if (c != '\\')
                    {
                        sb.Append(c);
                        m_At++;
                        continue;
                    }
                    m_At++;
                    if (AtEnd)
                        Fail("the string has no closing quote");
                    char e = m_Text[m_At++];
                    switch (e)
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
                            int code = 0;
                            if (m_At + 4 > m_Text.Length || !int.TryParse(m_Text.Substring(m_At, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                Fail("four hex digits were expected after \\u");
                            sb.Append((char)code);
                            m_At += 4;
                            break;
                        default:
                            m_At--;
                            Fail("an unknown escape \\" + e);
                            break;
                    }
                }
            }

            JsonNode Array(int depth)
            {
                JsonNode n = Start(JsonKind.Array);
                n.Items = new List<JsonNode>();
                m_At++;
                SkipSpace();
                if (Peek(']'))
                {
                    m_At++;
                    return n;
                }
                while (true)
                {
                    SkipSpace();
                    n.Items.Add(Value(depth + 1));
                    SkipSpace();
                    if (Peek(','))
                    {
                        m_At++;
                        SkipSpace();
                        if (Peek(']'))
                            Fail("a value was expected after the comma");
                        continue;
                    }
                    if (Peek(']'))
                    {
                        m_At++;
                        return n;
                    }
                    Fail(AtEnd ? "the array has no closing ]" : "a comma or ] was expected");
                }
            }

            JsonNode Object(int depth)
            {
                JsonNode n = Start(JsonKind.Object);
                n.Members = new List<KeyValuePair<string, JsonNode>>();
                var keys = new HashSet<string>(StringComparer.Ordinal);
                m_At++;
                SkipSpace();
                if (Peek('}'))
                {
                    m_At++;
                    return n;
                }
                while (true)
                {
                    SkipSpace();
                    if (!Peek('"'))
                        Fail(AtEnd ? "the object has no closing }" : "a key in quotes was expected");
                    int keyAt = m_At;
                    string key = String();
                    if (!keys.Add(key))
                    {
                        m_At = keyAt;
                        Fail("the key \"" + key + "\" is in the object twice");
                    }
                    SkipSpace();
                    if (!Peek(':'))
                        Fail("a colon was expected after the key");
                    m_At++;
                    SkipSpace();
                    n.Members.Add(new KeyValuePair<string, JsonNode>(key, Value(depth + 1)));
                    SkipSpace();
                    if (Peek(','))
                    {
                        m_At++;
                        SkipSpace();
                        if (Peek('}'))
                            Fail("a key was expected after the comma");
                        continue;
                    }
                    if (Peek('}'))
                    {
                        m_At++;
                        return n;
                    }
                    Fail(AtEnd ? "the object has no closing }" : "a comma or } was expected");
                }
            }
        }
    }
}
