using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;

namespace xpTURN.Feedback.Editor
{
    // the JSON names of a preset's fields and the fields an item takes in its present state — the ones the inspector draws
    internal static class PresetJsonKeys
    {
        internal const int Format = 1;
        internal const string FormatKey = "Format";
        internal const string AliasKey = "Alias";
        internal const string ItemsKey = "Items";
        internal const string FeedbackKey = "Feedback";
        internal const string MotionKey = "Motion";

        internal const string MotionPath = "m_Motion";
        internal const string ParamsPath = "m_Motion.m_Params";
        internal const string ActivePath = "m_Active";
        internal const string ComponentTypePath = "m_ComponentType";
        internal const string ComponentIndexPath = "m_ComponentIndex";
        internal const string TargetRefType = "TargetRef";
        internal const string ChannelRefType = "ChannelRef";

        static readonly HashSet<string> s_Groups = new HashSet<string>(StringComparer.Ordinal) { "m_Timing", "m_Conditions", "m_Random", "m_Play" };

        // a field's key — the name the documentation and the inspector show
        internal static string Key(string fieldName) => ObjectNames.NicifyVariableName(fieldName);

        // the form keys and names are matched by: letters and digits, lower case
        internal static string Loose(string name)
        {
            if (name == null)
                return "";
            var chars = new char[name.Length];
            int n = 0;
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c))
                    chars[n++] = char.ToLowerInvariant(c);
            }
            return new string(chars, 0, n);
        }

        // the fields an item takes now, as paths from the item: the header's Active, the body's fields (a group's — Timing,
        // Conditions, Random, a flow item's Play — each), a Component Enabled's index with its component, the motion's shown
        // parameters
        internal static HashSet<string> Settable(SerializedProperty item, FeedbackItem value)
        {
            var set = new HashSet<string>(StringComparer.Ordinal) { ActivePath };
            foreach (string f in ItemBody.FieldsOf(item, value))
            {
                if (f == MotionPath)
                    continue;
                set.Add(f);
                if (f == ComponentTypePath && value is ComponentEnabledItem)
                    set.Add(ComponentIndexPath);
            }
            if (value is TargetItem t && t.m_Motion != null)
            {
                SerializedProperty parameters = item.FindPropertyRelative(ParamsPath);
                if (parameters != null)
                {
                    bool perAxis = parameters.FindPropertyRelative("m_PerAxis")?.boolValue ?? false;
                    SerializedProperty it = parameters.Copy();
                    SerializedProperty end = parameters.GetEndProperty();
                    bool enter = true;
                    while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
                    {
                        enter = false;
                        if (ItemRules.MotionParameterVisible(t.Traits.ValueKind, it.name, perAxis))
                            set.Add(ParamsPath + "." + it.name);
                    }
                }
            }
            return set;
        }

        // a property's visible children, one level down, in their saved order
        internal static List<SerializedProperty> Children(SerializedProperty node)
        {
            var list = new List<SerializedProperty>();
            SerializedProperty it = node.Copy();
            SerializedProperty end = node.GetEndProperty();
            bool enter = true;
            while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
            {
                enter = false;
                list.Add(it.Copy());
            }
            return list;
        }

        // a property's path from the item
        internal static string Relative(SerializedProperty p, string itemPath) => p.propertyPath.Substring(itemPath.Length + 1);

        // a UnityEvent field — its listeners are not written in JSON
        internal static bool UnityEvent(SerializedProperty p) => p.propertyType == SerializedPropertyType.Generic && p.type.StartsWith("UnityEvent", StringComparison.Ordinal);

        internal static int Listeners(SerializedProperty unityEvent) => unityEvent.FindPropertyRelative("m_PersistentCalls.m_Calls")?.arraySize ?? 0;

        // the settable unit a path is in — a motion parameter, a group's field, else the item's field
        internal static string Unit(string path)
        {
            if (path.StartsWith(ParamsPath + ".", StringComparison.Ordinal))
            {
                string rest = path.Substring(ParamsPath.Length + 1);
                int dot = rest.IndexOf('.');
                return ParamsPath + "." + (dot < 0 ? rest : rest.Substring(0, dot));
            }
            string[] s = path.Split('.');
            if (s.Length > 1 && s_Groups.Contains(s[0]))
                return s[0] + "." + s[1];
            return s[0];
        }

        internal static bool Group(string field) => s_Groups.Contains(field);

        // a TargetRef's fields its mode reads — a preset holds no Direct target's object
        internal static bool TargetReads(SerializedProperty target, string child)
        {
            var mode = (TargetRefMode)target.FindPropertyRelative("m_Mode").intValue;
            var lookup = (ChildLookup)target.FindPropertyRelative("m_ChildLookup").intValue;
            switch (child)
            {
                case "m_Mode":
                    return true;
                case "m_ChildLookup":
                    return mode == TargetRefMode.Child;
                case "m_Path":
                    return mode == TargetRefMode.Child && lookup == ChildLookup.Path;
                case "m_Index":
                    return mode == TargetRefMode.Child && lookup == ChildLookup.Index;
                case "m_Anchor":
                    return mode == TargetRefMode.Anchor;
                case "m_Channel":
                    return mode == TargetRefMode.Channel;
                default:
                    return false;
            }
        }

        // a ChannelRef's fields its mode reads
        internal static bool ChannelReads(SerializedProperty channel, string child)
        {
            var mode = (ChannelRefMode)channel.FindPropertyRelative("m_Mode").intValue;
            return child == "m_Mode" || (child == "m_Id" && mode == ChannelRefMode.Int) || (child == "m_Asset" && mode == ChannelRefMode.Asset);
        }

        // the field a path names, walked from the item object — a managed reference by its object's type, a list by its
        // element type
        internal static FieldInfo Field(object root, string path) => Field(root, path, out _);

        // the declared type of the value a path names — a list element's for Array.data[n], else its field's
        internal static Type FieldType(object root, string path)
        {
            Field(root, path, out Type declared);
            return declared;
        }

        // the field a path names — a list's for its elements, whose [Range] · [Min] hold for them — and the declared type of
        // the value there
        internal static FieldInfo Field(object root, string path, out Type declared)
        {
            object current = root;
            Type t = root?.GetType();
            FieldInfo f = null;
            declared = null;
            string[] seg = path.Split('.');
            for (int i = 0; i < seg.Length && t != null; i++)
            {
                if (seg[i] == "Array" && i + 1 < seg.Length && seg[i + 1].StartsWith("data[", StringComparison.Ordinal))
                {
                    i++;
                    int n = int.Parse(seg[i].Substring(5, seg[i].Length - 6), System.Globalization.CultureInfo.InvariantCulture);
                    Type element = t.IsArray ? t.GetElementType() : t.IsGenericType ? t.GetGenericArguments()[0] : null;
                    declared = element;
                    current = current is IList list && n < list.Count ? list[n] : null;
                    t = current != null && element != null && !element.IsValueType ? current.GetType() : element;
                    continue;
                }
                f = Find(t, seg[i]);
                if (f == null)
                    return null;
                declared = f.FieldType;
                current = current != null ? f.GetValue(current) : null;
                t = current != null && !f.FieldType.IsValueType && !typeof(UnityEngine.Object).IsAssignableFrom(f.FieldType) ? current.GetType() : f.FieldType;
            }
            return f;
        }

        static FieldInfo Find(Type t, string name)
        {
            for (Type x = t; x != null; x = x.BaseType)
            {
                FieldInfo f = x.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null)
                    return f;
            }
            return null;
        }

        // a Vector4's components as the JSON value reads them: a motion parameter is the target's value kind (a per-component
        // parameter of a color — four plain numbers), another Vector4 four
        internal static int Components(FeedbackItem item, string path, out bool color, out bool flag)
        {
            color = false;
            flag = false;
            if (item is TargetItem t && path.StartsWith(ParamsPath + ".", StringComparison.Ordinal))
            {
                ValueKind kind = t.Traits.ValueKind;
                bool perComponent = ItemRules.PerComponent(path.Substring(path.LastIndexOf('.') + 1));
                if (perComponent && (kind == ValueKind.Color || kind == ValueKind.Bool))
                    kind = ValueKind.Vector4;
                color = kind == ValueKind.Color;
                flag = kind == ValueKind.Bool;
                return ValueField.Components(kind);
            }
            return 4;
        }

        // the leaf an item is made from — its type and its motion — and the path the JSON names it by
        internal static bool Leaf(FeedbackItem item, out CatalogLeaf leaf)
        {
            int motion = item is TargetItem t && t.m_Motion != null ? (int)t.m_Motion.Kind : CatalogLeaf.NoMotion;
            foreach (CatalogLeaf l in FeedbackCatalog.All)
            {
                if (l.Type == item.GetType() && l.Motion == motion)
                {
                    leaf = l;
                    return true;
                }
            }
            leaf = default;
            return false;
        }

        // a leaf's path without the not-in-builds mark
        internal static string PathOf(in CatalogLeaf leaf)
            => leaf.Path.EndsWith(FeedbackCatalog.NotInBuilds, StringComparison.Ordinal) ? leaf.Path.Substring(0, leaf.Path.Length - FeedbackCatalog.NotInBuilds.Length) : leaf.Path;

        // a leaf by its path (its not-in-builds mark or not) — as written, else by the loose form when one leaf has it
        internal static bool FindLeaf(string path, IReadOnlyList<CatalogLeaf> catalog, out CatalogLeaf leaf, out string closest)
        {
            closest = null;
            if (path.EndsWith(FeedbackCatalog.NotInBuilds, StringComparison.Ordinal))
                path = path.Substring(0, path.Length - FeedbackCatalog.NotInBuilds.Length);
            string loose = Loose(path);
            var byLoose = new List<CatalogLeaf>();
            foreach (CatalogLeaf l in catalog)
            {
                string p = PathOf(l);
                if (p == path)
                {
                    leaf = l;
                    return true;
                }
                if (Loose(p) == loose)
                    byLoose.Add(l);
            }
            if (byLoose.Count == 1)
            {
                leaf = byLoose[0];
                return true;
            }
            leaf = default;
            var paths = new List<string>();
            foreach (CatalogLeaf l in catalog)
                paths.Add(PathOf(l));
            closest = Closest(path, paths);
            return false;
        }

        // the candidate nearest to a name by edit distance over the loose forms — null when none is near
        internal static string Closest(string name, IEnumerable<string> candidates)
        {
            string a = Loose(name);
            string best = null;
            int bestDistance = int.MaxValue;
            foreach (string c in candidates)
            {
                int d = Distance(a, Loose(c));
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = c;
                }
            }
            return best != null && bestDistance <= Math.Max(2, a.Length / 3) ? best : null;
        }

        static int Distance(string a, string b)
        {
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++)
                prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                int[] swap = prev;
                prev = cur;
                cur = swap;
            }
            return prev[b.Length];
        }
    }
}
