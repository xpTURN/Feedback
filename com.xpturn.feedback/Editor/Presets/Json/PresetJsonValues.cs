using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Editor
{
    // the messages of one import: each with where it is — the JSON path (Items[2].Motion.Fade In) and the line and column
    internal sealed class PresetJsonReport
    {
        internal readonly List<string> Errors = new List<string>();
        internal readonly List<string> Warnings = new List<string>();

        internal void Error(string where, JsonNode node, string message) => Errors.Add(Line(where, node, message));
        internal void Warning(string where, JsonNode node, string message) => Warnings.Add(Line(where, node, message));

        internal static string Line(string where, JsonNode node, string message)
        {
            string at = node != null && node.Line > 0 ? "(" + node.Where + ")" : "";
            string head = string.IsNullOrEmpty(where) ? at : at.Length > 0 ? where + " " + at : where;
            return head.Length > 0 ? head + ": " + message : message;
        }
    }

    // one field's value between JSON and the saved data: the plain kinds, a target value by its kind's components, an ease,
    // a curve, a gradient, a layer mask, an asset. Numbers in the invariant culture
    internal static class PresetJsonValues
    {
        internal const string EaseTypeName = "Ease";

        static readonly string[] s_WrapNames = { "Clamp Forever", "Loop", "Ping Pong", "Once" };
        static readonly WrapMode[] s_Wraps = { WrapMode.ClampForever, WrapMode.Loop, WrapMode.PingPong, WrapMode.Once };

        // ---- JSON → field

        internal static void Apply(JsonNode v, SerializedProperty p, FeedbackItem item, string path, string where, PresetJsonReport report)
        {
            FieldInfo field = PresetJsonKeys.Field(item, path, out Type declared);
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean:
                    if (Expect(v, JsonKind.Bool, where, report))
                        p.boolValue = v.Bool;
                    return;
                case SerializedPropertyType.Integer:
                    if (Integral(v, where, report, out long n) && InRange(field, n, v, where, report))
                    {
                        if (p.type == "long" || p.type == "ulong")
                            p.longValue = n;
                        else if (n < int.MinValue || n > int.MaxValue)
                            report.Error(where, v, "too large for this field");
                        else
                            p.intValue = (int)n;
                    }
                    return;
                case SerializedPropertyType.Float:
                    if (Number(v, where, report, out double d) && InRange(field, d, v, where, report))
                    {
                        if (p.type == "double")
                            p.doubleValue = d;
                        else if (!double.IsNaN(d) && !double.IsInfinity(d) && Math.Abs(d) > float.MaxValue)
                            report.Error(where, v, "too large for this field");
                        else
                            p.floatValue = (float)d;
                    }
                    return;
                case SerializedPropertyType.String:
                    if (Expect(v, JsonKind.String, where, report))
                        p.stringValue = v.Text;
                    return;
                case SerializedPropertyType.Enum:
                    if (EnumValue(v, field?.FieldType, p, where, report, out long e))
                        p.intValue = (int)e;
                    return;
                case SerializedPropertyType.Vector2:
                    if (Floats(v, 2, 2, where, report, out float[] v2))
                        p.vector2Value = new Vector2(v2[0], v2[1]);
                    return;
                case SerializedPropertyType.Vector3:
                    if (Floats(v, 3, 3, where, report, out float[] v3))
                        p.vector3Value = new Vector3(v3[0], v3[1], v3[2]);
                    return;
                case SerializedPropertyType.Vector4:
                    ApplyVector4(v, p, item, path, where, report);
                    return;
                case SerializedPropertyType.Color:
                    if (ColorValue(v, where, report, out Color c))
                        p.colorValue = c;
                    return;
                case SerializedPropertyType.AnimationCurve:
                    if (Curve(v, p.animationCurveValue, where, report, out AnimationCurve curve))
                        p.animationCurveValue = curve;
                    return;
                case SerializedPropertyType.Gradient:
                    if (GradientValue(v, p.gradientValue, where, report, out Gradient g))
                        p.gradientValue = g;
                    return;
                case SerializedPropertyType.LayerMask:
                    if (Mask(v, where, report, out int mask))
                        p.intValue = mask;
                    return;
                case SerializedPropertyType.ObjectReference:
                    if (Asset(v, AssetType(item, path, declared), where, report, out Object o))
                        p.objectReferenceValue = o;
                    return;
                case SerializedPropertyType.Generic when p.type == EaseTypeName:
                    ApplyEase(v, p, where, report);
                    return;
            }
            report.Error(where, v, "this field cannot be written in JSON");
        }

        static bool Expect(JsonNode v, JsonKind kind, string where, PresetJsonReport report)
        {
            if (v.Kind == kind)
                return true;
            report.Error(where, v, JsonNode.KindName(kind) + " was expected, found " + JsonNode.KindName(v.Kind));
            return false;
        }

        // a number, or one of the strings NaN · Infinity · -Infinity
        internal static bool Number(JsonNode v, string where, PresetJsonReport report, out double d)
        {
            d = 0;
            if (v.Kind == JsonKind.Number)
            {
                d = v.Number;
                return true;
            }
            if (v.Kind == JsonKind.String)
            {
                switch (v.Text)
                {
                    case "NaN": d = double.NaN; return true;
                    case "Infinity": d = double.PositiveInfinity; return true;
                    case "-Infinity": d = double.NegativeInfinity; return true;
                }
            }
            report.Error(where, v, "a number was expected, found " + (v.Kind == JsonKind.String ? "\"" + v.Text + "\"" : JsonNode.KindName(v.Kind)));
            return false;
        }

        // a number for a float — a finite one beyond float's range is refused; NaN and the infinities pass as written
        static bool Single(JsonNode v, string where, PresetJsonReport report, out float f)
        {
            f = 0f;
            if (!Number(v, where, report, out double d))
                return false;
            if (!double.IsNaN(d) && !double.IsInfinity(d) && Math.Abs(d) > float.MaxValue)
            {
                report.Error(where, v, "too large for this field");
                return false;
            }
            f = (float)d;
            return true;
        }

        static bool Integral(JsonNode v, string where, PresetJsonReport report, out long n)
        {
            n = 0;
            if (!Expect(v, JsonKind.Number, where, report))
                return false;
            if (Math.Floor(v.Number) != v.Number || Math.Abs(v.Number) > long.MaxValue)
            {
                report.Error(where, v, "a whole number was expected, found " + v.Text);
                return false;
            }
            n = (long)v.Number;
            return true;
        }

        // the field's [Range] · [Min] — a value outside, or NaN, is refused
        static bool InRange(FieldInfo field, double value, JsonNode v, string where, PresetJsonReport report)
        {
            if (field == null)
                return true;
            if (field.GetCustomAttribute<RangeAttribute>() is RangeAttribute range && !(value >= range.min && value <= range.max))
            {
                report.Error(where, v, "outside " + Text(range.min) + " – " + Text(range.max));
                return false;
            }
            if (field.GetCustomAttribute<MinAttribute>() is MinAttribute min && !(value >= min.min))
            {
                report.Error(where, v, "below the least value " + Text(min.min));
                return false;
            }
            return true;
        }

        static string Text(float f) => f.ToString("0.######", CultureInfo.InvariantCulture);

        static bool Floats(JsonNode v, int least, int most, string where, PresetJsonReport report, out float[] values)
        {
            values = null;
            if (v.Kind != JsonKind.Array || v.Items.Count < least || v.Items.Count > most)
            {
                report.Error(where, v, (least == most ? "an array of " + least : "an array of " + least + " to " + most) + " numbers was expected");
                return false;
            }
            values = new float[v.Items.Count];
            for (int i = 0; i < v.Items.Count; i++)
            {
                if (!Single(v.Items[i], where + "[" + i + "]", report, out values[i]))
                    return false;
            }
            return true;
        }

        // a target value: a number (one component), true or false (a flag), an array of the kind's components, a color as an
        // array or #RRGGBB(AA) — the components the kind does not read stay as they are
        static void ApplyVector4(JsonNode v, SerializedProperty p, FeedbackItem item, string path, string where, PresetJsonReport report)
        {
            int n = PresetJsonKeys.Components(item, path, out bool color, out bool flag);
            Vector4 saved = p.vector4Value;
            Vector4 edited = saved;
            if (flag)
            {
                if (!Expect(v, JsonKind.Bool, where, report))
                    return;
                edited.x = v.Bool ? 1f : 0f;
            }
            else if (color)
            {
                if (!ColorValue(v, where, report, out Color c))
                    return;
                edited = new Vector4(c.r, c.g, c.b, c.a);
            }
            else if (n == 1)
            {
                if (!Single(v, where, report, out float d))
                    return;
                edited.x = d;
            }
            else
            {
                if (!Floats(v, n, n, where, report, out float[] f))
                    return;
                for (int i = 0; i < n; i++)
                    edited[i] = f[i];
            }
            for (int i = n; i < 4; i++)
                edited[i] = saved[i];
            // a per-component [Min] — each component the kind reads
            if (PresetJsonKeys.Field(item, path)?.GetCustomAttribute<MinAttribute>() is MinAttribute min)
            {
                for (int i = 0; i < n; i++)
                {
                    if (!(edited[i] >= min.min))
                    {
                        report.Error(where, v, "below the least value " + Text(min.min));
                        return;
                    }
                }
            }
            p.vector4Value = edited;
        }

        // [r, g, b] · [r, g, b, a] · "#RRGGBB" · "#RRGGBBAA"
        static bool ColorValue(JsonNode v, string where, PresetJsonReport report, out Color c)
        {
            c = default;
            if (v.Kind == JsonKind.String)
            {
                if (v.Text.StartsWith("#", StringComparison.Ordinal) && (v.Text.Length == 7 || v.Text.Length == 9) && ColorUtility.TryParseHtmlString(v.Text, out c))
                    return true;
                report.Error(where, v, "a color as [r, g, b, a] or \"#RRGGBB\" was expected, found \"" + v.Text + "\"");
                return false;
            }
            if (!Floats(v, 3, 4, where, report, out float[] f))
                return false;
            c = new Color(f[0], f[1], f[2], f.Length > 3 ? f[3] : 1f);
            return true;
        }

        // an enum by its name — the code's name or the inspector's, letters and digits matched; a value with no name by
        // its number, with a warning
        static bool EnumValue(JsonNode v, Type type, SerializedProperty p, string where, PresetJsonReport report, out long value)
        {
            value = 0;
            if (v.Kind == JsonKind.Number && type != null && type.IsEnum)
            {
                if (!Integral(v, where, report, out value))
                    return false;
                string named = Enum.GetName(type, Enum.ToObject(type, value));
                if (named == null)
                {
                    report.Warning(where, v, "no choice has the value " + value + " — kept as it is; the inspector shows it as none");
                    return true;
                }
                report.Error(where, v, "a choice by its name was expected: \"" + named + "\"");
                return false;
            }
            if (!Expect(v, JsonKind.String, where, report))
                return false;
            string loose = PresetJsonKeys.Loose(v.Text);
            if (type != null && type.IsEnum)
            {
                foreach (string name in Enum.GetNames(type))
                {
                    if (name == v.Text || PresetJsonKeys.Loose(name) == loose)
                    {
                        value = Convert.ToInt64(Enum.Parse(type, name), CultureInfo.InvariantCulture);
                        return true;
                    }
                }
                report.Error(where, v, "not one of " + string.Join(" · ", Enum.GetNames(type)) + Suggest(v.Text, Enum.GetNames(type)));
                return false;
            }
            string[] names = p.enumNames;
            for (int i = 0; i < names.Length; i++)
            {
                if (PresetJsonKeys.Loose(names[i]) == loose)
                {
                    p.enumValueIndex = i;
                    value = p.intValue;
                    return true;
                }
            }
            report.Error(where, v, "not one of " + string.Join(" · ", names));
            return false;
        }

        internal static string Suggest(string name, IEnumerable<string> candidates)
        {
            string near = PresetJsonKeys.Closest(name, candidates);
            return near != null ? " — did you mean \"" + near + "\"?" : "";
        }

        // an ease by its type's name (its parameters the type's own), or { "Type", "P1", "P2", "Curve" } — the parameters
        // left out are the type's own
        static void ApplyEase(JsonNode v, SerializedProperty p, string where, PresetJsonReport report)
        {
            JsonNode typeNode = v;
            JsonNode p1 = null, p2 = null, curve = null;
            if (v.Kind == JsonKind.Object)
            {
                typeNode = null;
                foreach (KeyValuePair<string, JsonNode> m in v.Members)
                {
                    switch (PresetJsonKeys.Loose(m.Key))
                    {
                        case "type": typeNode = m.Value; break;
                        case "p1": p1 = m.Value; break;
                        case "p2": p2 = m.Value; break;
                        case "curve": curve = m.Value; break;
                        default:
                            report.Error(where + "." + m.Key, m.Value, "an ease has Type · P1 · P2 · Curve" + Suggest(m.Key, new[] { "Type", "P1", "P2", "Curve" }));
                            break;
                    }
                }
                if (typeNode == null)
                {
                    report.Error(where, v, "the ease has no Type");
                    return;
                }
            }
            else if (v.Kind != JsonKind.String)
            {
                report.Error(where, v, "an ease's name or { \"Type\": … } was expected, found " + JsonNode.KindName(v.Kind));
                return;
            }
            SerializedProperty typeProperty = p.FindPropertyRelative("m_Type");
            if (!EnumValue(typeNode, typeof(xpTURN.Feedback.EaseType), typeProperty, where + ".Type", report, out long t))
                return;
            Ease e = Ease.Of((xpTURN.Feedback.EaseType)t);
            typeProperty.intValue = (int)t;
            p.FindPropertyRelative("m_P1").floatValue = e.m_P1;
            p.FindPropertyRelative("m_P2").floatValue = e.m_P2;
            if (p1 != null && Single(p1, where + ".P1", report, out float f1))
                p.FindPropertyRelative("m_P1").floatValue = f1;
            if (p2 != null && Single(p2, where + ".P2", report, out float f2))
                p.FindPropertyRelative("m_P2").floatValue = f2;
            if (curve != null)
            {
                SerializedProperty c = p.FindPropertyRelative("m_Curve");
                if (Curve(curve, c.animationCurveValue, where + ".Curve", report, out AnimationCurve made))
                    c.animationCurveValue = made;
            }
        }

        // [[time, value], …] — or keys as { "Time", "Value", "In Tangent", "Out Tangent", "Weighted Mode", "In Weight",
        // "Out Weight" } — or { "Keys", "Pre Wrap Mode", "Post Wrap Mode" }; the keys and the wrap modes left out stay
        // as they are
        static bool Curve(JsonNode v, AnimationCurve current, string where, PresetJsonReport report, out AnimationCurve curve)
        {
            curve = null;
            JsonNode keys = v;
            WrapMode pre = current?.preWrapMode ?? WrapMode.ClampForever, post = current?.postWrapMode ?? WrapMode.ClampForever;
            if (v.Kind == JsonKind.Object)
            {
                keys = null;
                foreach (KeyValuePair<string, JsonNode> m in v.Members)
                {
                    switch (PresetJsonKeys.Loose(m.Key))
                    {
                        case "keys": keys = m.Value; break;
                        case "prewrapmode":
                            if (!Wrap(m.Value, where + "." + m.Key, report, out pre))
                                return false;
                            break;
                        case "postwrapmode":
                            if (!Wrap(m.Value, where + "." + m.Key, report, out post))
                                return false;
                            break;
                        default:
                            report.Error(where + "." + m.Key, m.Value, "a curve has Keys · Pre Wrap Mode · Post Wrap Mode" + Suggest(m.Key, new[] { "Keys", "Pre Wrap Mode", "Post Wrap Mode" }));
                            return false;
                    }
                }
                if (keys == null)
                {
                    curve = new AnimationCurve(current != null ? current.keys : new Keyframe[0]) { preWrapMode = pre, postWrapMode = post };
                    return true;
                }
            }
            if (keys.Kind != JsonKind.Array)
            {
                report.Error(where, keys, "a curve's keys as an array was expected");
                return false;
            }
            var frames = new Keyframe[keys.Items.Count];
            for (int i = 0; i < frames.Length; i++)
            {
                if (!Key(keys.Items[i], where + "[" + i + "]", report, out frames[i]))
                    return false;
            }
            curve = new AnimationCurve(frames) { preWrapMode = pre, postWrapMode = post };
            return true;
        }

        static bool Key(JsonNode v, string where, PresetJsonReport report, out Keyframe key)
        {
            key = new Keyframe { inWeight = 1f / 3f, outWeight = 1f / 3f };
            if (v.Kind == JsonKind.Array)
            {
                if (!Floats(v, 2, 2, where, report, out float[] f))
                    return false;
                key.time = f[0];
                key.value = f[1];
                return true;
            }
            if (v.Kind != JsonKind.Object)
            {
                report.Error(where, v, "a key as [time, value] or { \"Time\", \"Value\", … } was expected");
                return false;
            }
            bool time = false, value = false;
            foreach (KeyValuePair<string, JsonNode> m in v.Members)
            {
                string at = where + "." + m.Key;
                float d;
                switch (PresetJsonKeys.Loose(m.Key))
                {
                    case "time": if (!Single(m.Value, at, report, out d)) return false; key.time = d; time = true; break;
                    case "value": if (!Single(m.Value, at, report, out d)) return false; key.value = d; value = true; break;
                    case "intangent": if (!Single(m.Value, at, report, out d)) return false; key.inTangent = d; break;
                    case "outtangent": if (!Single(m.Value, at, report, out d)) return false; key.outTangent = d; break;
                    case "inweight": if (!Single(m.Value, at, report, out d)) return false; key.inWeight = d; break;
                    case "outweight": if (!Single(m.Value, at, report, out d)) return false; key.outWeight = d; break;
                    case "weightedmode":
                        if (!EnumValue(m.Value, typeof(WeightedMode), null, at, report, out long w))
                            return false;
                        key.weightedMode = (WeightedMode)w;
                        break;
                    default:
                        report.Error(at, m.Value, "a key has Time · Value · In Tangent · Out Tangent · Weighted Mode · In Weight · Out Weight");
                        return false;
                }
            }
            if (!time || !value)
            {
                report.Error(where, v, "a key needs its Time and its Value");
                return false;
            }
            return true;
        }

        static bool Wrap(JsonNode v, string where, PresetJsonReport report, out WrapMode mode)
        {
            mode = WrapMode.ClampForever;
            if (!Expect(v, JsonKind.String, where, report))
                return false;
            string loose = PresetJsonKeys.Loose(v.Text);
            for (int i = 0; i < s_WrapNames.Length; i++)
            {
                if (PresetJsonKeys.Loose(s_WrapNames[i]) == loose)
                {
                    mode = s_Wraps[i];
                    return true;
                }
            }
            report.Error(where, v, "not one of " + string.Join(" · ", s_WrapNames));
            return false;
        }

        // { "Mode", "Color Space", "Colors": [[time, r, g, b] or [time, "#RRGGBB"], …], "Alphas": [[time, alpha], …] } — the
        // parts left out stay as they are
        static bool GradientValue(JsonNode v, Gradient current, string where, PresetJsonReport report, out Gradient g)
        {
            g = new Gradient();
            if (current != null)
            {
                g.mode = current.mode;
                g.colorSpace = current.colorSpace;
                g.SetKeys(current.colorKeys, current.alphaKeys);
            }
            if (!Expect(v, JsonKind.Object, where, report))
                return false;
            GradientColorKey[] colors = g.colorKeys;
            GradientAlphaKey[] alphas = g.alphaKeys;
            foreach (KeyValuePair<string, JsonNode> m in v.Members)
            {
                string at = where + "." + m.Key;
                switch (PresetJsonKeys.Loose(m.Key))
                {
                    case "mode":
                        if (!EnumValue(m.Value, typeof(GradientMode), null, at, report, out long mode))
                            return false;
                        g.mode = (GradientMode)mode;
                        break;
                    case "colorspace":
                        if (!EnumValue(m.Value, typeof(ColorSpace), null, at, report, out long space))
                            return false;
                        g.colorSpace = (ColorSpace)space;
                        break;
                    case "colors":
                        if (!Keys(m.Value, at, report, true, out colors, out _))
                            return false;
                        break;
                    case "alphas":
                        if (!Keys(m.Value, at, report, false, out _, out alphas))
                            return false;
                        break;
                    default:
                        report.Error(at, m.Value, "a gradient has Mode · Color Space · Colors · Alphas" + Suggest(m.Key, new[] { "Mode", "Color Space", "Colors", "Alphas" }));
                        return false;
                }
            }
            g.SetKeys(colors, alphas);
            return true;
        }

        static bool Keys(JsonNode v, string where, PresetJsonReport report, bool color, out GradientColorKey[] colors, out GradientAlphaKey[] alphas)
        {
            colors = null;
            alphas = null;
            if (v.Kind != JsonKind.Array || v.Items.Count == 0 || v.Items.Count > 8)
            {
                report.Error(where, v, "an array of 1 to 8 keys was expected");
                return false;
            }
            if (color)
                colors = new GradientColorKey[v.Items.Count];
            else
                alphas = new GradientAlphaKey[v.Items.Count];
            for (int i = 0; i < v.Items.Count; i++)
            {
                JsonNode k = v.Items[i];
                string at = where + "[" + i + "]";
                if (k.Kind != JsonKind.Array || k.Items.Count < 2)
                {
                    report.Error(at, k, color ? "a key as [time, r, g, b] or [time, \"#RRGGBB\"] was expected" : "a key as [time, alpha] was expected");
                    return false;
                }
                if (!Number(k.Items[0], at + "[0]", report, out double time))
                    return false;
                if (!color)
                {
                    if (k.Items.Count != 2 || !Number(k.Items[1], at + "[1]", report, out double a))
                    {
                        report.Error(at, k, "a key as [time, alpha] was expected");
                        return false;
                    }
                    alphas[i] = new GradientAlphaKey((float)a, (float)time);
                    continue;
                }
                Color c;
                if (k.Items.Count == 2 && k.Items[1].Kind == JsonKind.String)
                {
                    if (!ColorValue(k.Items[1], at + "[1]", report, out c))
                        return false;
                }
                else
                {
                    var rgb = JsonNode.NewArray();
                    for (int j = 1; j < k.Items.Count; j++)
                        rgb.Add(k.Items[j]);
                    if (k.Items.Count != 4 || !ColorValue(rgb, at, report, out c))
                    {
                        report.Error(at, k, "a key as [time, r, g, b] or [time, \"#RRGGBB\"] was expected");
                        return false;
                    }
                }
                colors[i] = new GradientColorKey(c, (float)time);
            }
            return true;
        }

        // layer names, or the mask as a number
        static bool Mask(JsonNode v, string where, PresetJsonReport report, out int mask)
        {
            mask = 0;
            if (v.Kind == JsonKind.Number)
            {
                if (!Integral(v, where, report, out long n))
                    return false;
                mask = unchecked((int)n);
                return true;
            }
            if (v.Kind != JsonKind.Array)
            {
                report.Error(where, v, "layer names as an array, or the mask as a number, was expected");
                return false;
            }
            for (int i = 0; i < v.Items.Count; i++)
            {
                if (!Expect(v.Items[i], JsonKind.String, where + "[" + i + "]", report))
                    return false;
                int layer = LayerMask.NameToLayer(v.Items[i].Text);
                if (layer < 0)
                {
                    report.Error(where + "[" + i + "]", v.Items[i], "no layer named \"" + v.Items[i].Text + "\"");
                    return false;
                }
                mask |= 1 << layer;
            }
            return true;
        }

        // the type an asset field takes — an audio field's own (its field is an Object: Core cannot name the audio types), a
        // list element's for an element
        internal static Type AssetType(FeedbackItem item, string path, Type declared)
            => (path.IndexOf('.') < 0 ? AudioFields.Typed(item, path) : null) ?? declared ?? typeof(Object);

        // an asset by its path — "Assets/…" or "Packages/…", with "#name" for an object inside it — of the field's type, or
        // null
        static bool Asset(JsonNode v, Type type, string where, PresetJsonReport report, out Object o)
        {
            o = null;
            if (v.Kind == JsonKind.Null)
                return true;
            if (!Expect(v, JsonKind.String, where, report))
                return false;
            string path = v.Text, name = null;
            if (AssetDatabase.LoadMainAssetAtPath(path) == null)
            {
                for (int hash = path.IndexOf('#'); hash >= 0; hash = path.IndexOf('#', hash + 1))
                {
                    if (AssetDatabase.LoadMainAssetAtPath(path.Substring(0, hash)) != null)
                    {
                        name = path.Substring(hash + 1);
                        path = path.Substring(0, hash);
                        break;
                    }
                }
            }
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) && !path.StartsWith("Packages/", StringComparison.Ordinal))
            {
                report.Error(where, v, "an asset path in the project (Assets/… or Packages/…) was expected — a preset holds no scene object");
                return false;
            }
            if (name == null)
            {
                o = AssetDatabase.LoadAssetAtPath(path, type);
            }
            else
            {
                foreach (Object x in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (x != null && x.name == name && type.IsInstanceOfType(x))
                    {
                        o = x;
                        break;
                    }
                }
            }
            if (o == null)
            {
                report.Error(where, v, AssetDatabase.LoadMainAssetAtPath(path) == null ? "no asset at " + path : "no " + type.Name + " at " + v.Text);
                return false;
            }
            return true;
        }

        // ---- field → JSON

        internal static JsonNode ToJson(SerializedProperty p, FeedbackItem item, string path)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean:
                    return JsonNode.Of(p.boolValue);
                case SerializedPropertyType.Integer:
                    return JsonNode.Of(p.longValue);
                case SerializedPropertyType.Float:
                    return p.type == "double" ? JsonNode.Of(p.doubleValue) : JsonNode.Of(p.floatValue);
                case SerializedPropertyType.String:
                    return JsonNode.Of(p.stringValue ?? "");
                case SerializedPropertyType.Enum:
                    return EnumJson(p, PresetJsonKeys.Field(item, path)?.FieldType);
                case SerializedPropertyType.Vector2:
                    return Numbers(p.vector2Value.x, p.vector2Value.y);
                case SerializedPropertyType.Vector3:
                    return Numbers(p.vector3Value.x, p.vector3Value.y, p.vector3Value.z);
                case SerializedPropertyType.Vector4:
                {
                    Vector4 v = p.vector4Value;
                    int n = PresetJsonKeys.Components(item, path, out bool _, out bool flag);
                    if (flag)
                        return JsonNode.Of(v.x != 0f);
                    if (n == 1)
                        return JsonNode.Of(v.x);
                    var a = JsonNode.NewArray();
                    for (int i = 0; i < n; i++)
                        a.Add(JsonNode.Of(v[i]));
                    return a;
                }
                case SerializedPropertyType.Color:
                    return Numbers(p.colorValue.r, p.colorValue.g, p.colorValue.b, p.colorValue.a);
                case SerializedPropertyType.AnimationCurve:
                    return CurveJson(p.animationCurveValue, null);
                case SerializedPropertyType.Gradient:
                    return GradientJson(p.gradientValue, null);
                case SerializedPropertyType.LayerMask:
                    return MaskJson(p.intValue);
                case SerializedPropertyType.ObjectReference:
                    return AssetJson(p.objectReferenceValue, AssetType(item, path, PresetJsonKeys.FieldType(item, path)));
                case SerializedPropertyType.Generic when p.type == EaseTypeName:
                    return EaseJson(p);
            }
            return null;
        }

        static JsonNode Numbers(params float[] values)
        {
            var a = JsonNode.NewArray();
            foreach (float f in values)
                a.Add(JsonNode.Of(f));
            return a;
        }

        static JsonNode EnumJson(SerializedProperty p, Type type)
        {
            if (type != null && type.IsEnum)
            {
                string name = Enum.GetName(type, Enum.ToObject(type, p.intValue));
                if (name != null)
                    return JsonNode.Of(name);
            }
            int i = p.enumValueIndex;
            return i >= 0 && i < p.enumNames.Length ? JsonNode.Of(p.enumNames[i]) : JsonNode.Of((long)p.intValue);
        }

        // the type's name when the parameters are the type's own and there is no curve, else { "Type", "P1", "P2", "Curve" }
        // with the parameters that differ
        static JsonNode EaseJson(SerializedProperty p)
        {
            var type = (xpTURN.Feedback.EaseType)p.FindPropertyRelative("m_Type").intValue;
            Ease own = Ease.Of(type);
            float p1 = p.FindPropertyRelative("m_P1").floatValue, p2 = p.FindPropertyRelative("m_P2").floatValue;
            AnimationCurve curve = p.FindPropertyRelative("m_Curve").animationCurveValue;
            bool keys = curve != null && curve.length > 0;
            string name = type.ToString();
            if (Same(p1, own.m_P1) && Same(p2, own.m_P2) && !keys)
                return JsonNode.Of(name);
            JsonNode o = JsonNode.NewObject().Add("Type", JsonNode.Of(name));
            if (!Same(p1, own.m_P1))
                o.Add("P1", JsonNode.Of(p1));
            if (!Same(p2, own.m_P2))
                o.Add("P2", JsonNode.Of(p2));
            if (keys)
                o.Add("Curve", CurveJson(curve, null));
            return o;
        }

        static bool Same(float a, float b) => a.Equals(b);

        // the keys — [time, value] for a key without tangents or weights — and the wrap modes when they differ from the
        // starting curve's
        internal static JsonNode CurveJson(AnimationCurve curve, AnimationCurve from)
        {
            var keys = JsonNode.NewArray();
            if (curve != null)
            {
                foreach (Keyframe k in curve.keys)
                {
                    if (k.inTangent == 0f && k.outTangent == 0f && k.weightedMode == WeightedMode.None)
                    {
                        keys.Add(Numbers(k.time, k.value));
                        continue;
                    }
                    JsonNode o = JsonNode.NewObject().Add("Time", JsonNode.Of(k.time)).Add("Value", JsonNode.Of(k.value));
                    if (k.inTangent != 0f)
                        o.Add("In Tangent", JsonNode.Of(k.inTangent));
                    if (k.outTangent != 0f)
                        o.Add("Out Tangent", JsonNode.Of(k.outTangent));
                    if (k.weightedMode != WeightedMode.None)
                    {
                        o.Add("Weighted Mode", JsonNode.Of(k.weightedMode.ToString()));
                        o.Add("In Weight", JsonNode.Of(k.inWeight));
                        o.Add("Out Weight", JsonNode.Of(k.outWeight));
                    }
                    keys.Add(o);
                }
            }
            WrapMode pre = curve?.preWrapMode ?? WrapMode.ClampForever, post = curve?.postWrapMode ?? WrapMode.ClampForever;
            WrapMode fromPre = from?.preWrapMode ?? WrapMode.ClampForever, fromPost = from?.postWrapMode ?? WrapMode.ClampForever;
            if (pre == fromPre && post == fromPost)
                return keys;
            JsonNode wrapped = JsonNode.NewObject().Add("Keys", keys);
            if (pre != fromPre)
                wrapped.Add("Pre Wrap Mode", JsonNode.Of(WrapName(pre)));
            if (post != fromPost)
                wrapped.Add("Post Wrap Mode", JsonNode.Of(WrapName(post)));
            return wrapped;
        }

        static string WrapName(WrapMode mode)
        {
            for (int i = 0; i < s_Wraps.Length; i++)
            {
                if (s_Wraps[i] == mode)
                    return s_WrapNames[i];
            }
            return s_WrapNames[0];
        }

        internal static JsonNode GradientJson(Gradient g, Gradient from)
        {
            JsonNode o = JsonNode.NewObject();
            if (g == null)
                return o;
            if (from == null || g.mode != from.mode)
                o.Add("Mode", JsonNode.Of(g.mode.ToString()));
            if (from == null || g.colorSpace != from.colorSpace)
                o.Add("Color Space", JsonNode.Of(g.colorSpace.ToString()));
            var colors = JsonNode.NewArray();
            foreach (GradientColorKey k in g.colorKeys)
                colors.Add(Numbers(k.time, k.color.r, k.color.g, k.color.b));
            var alphas = JsonNode.NewArray();
            foreach (GradientAlphaKey k in g.alphaKeys)
                alphas.Add(Numbers(k.time, k.alpha));
            return o.Add("Colors", colors).Add("Alphas", alphas);
        }

        // the layers' names when every layer in the mask has one, else the mask as a number
        static JsonNode MaskJson(int mask)
        {
            var names = JsonNode.NewArray();
            for (int i = 0; i < 32; i++)
            {
                if ((mask & (1 << i)) == 0)
                    continue;
                string name = LayerMask.LayerToName(i);
                if (string.IsNullOrEmpty(name))
                    return JsonNode.Of((long)mask);
                names.Add(JsonNode.Of(name));
            }
            return names;
        }

        // an asset's path — with "#name" when it is not the first object of the field's type there
        static JsonNode AssetJson(Object o, Type fieldType)
        {
            if (o == null)
                return JsonNode.Null();
            string path = AssetDatabase.GetAssetPath(o);
            if (string.IsNullOrEmpty(path))
                return JsonNode.Null();
            Object first = AssetDatabase.LoadAssetAtPath(path, fieldType ?? o.GetType());
            return JsonNode.Of(first == o ? path : path + "#" + o.name);
        }

        // ---- the same value — a target value by its kind's components, the rest by its saved data

        internal static bool Same(SerializedProperty a, SerializedProperty b, FeedbackItem item, string path)
        {
            if (a.propertyType == SerializedPropertyType.Vector4 && b.propertyType == SerializedPropertyType.Vector4)
            {
                int n = PresetJsonKeys.Components(item, path, out bool _, out bool flag);
                Vector4 x = a.vector4Value, y = b.vector4Value;
                if (flag)
                    return (x.x != 0f) == (y.x != 0f);
                for (int i = 0; i < n; i++)
                {
                    if (!x[i].Equals(y[i]))
                        return false;
                }
                return true;
            }
            return SerializedProperty.DataEquals(a, b);
        }
    }
}
