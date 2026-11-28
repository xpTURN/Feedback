using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Editor
{
    // a preset → JSON: each item as its Add menu path and the fields the inspector draws in its state that differ from the
    // Add menu's new item — the fields nothing reads are left out. Keys in the fields' saved order
    internal static class PresetJsonExport
    {
        internal static string Export(FeedbackPreset preset)
        {
            if (preset == null)
                throw new ArgumentNullException(nameof(preset));
            if (!PresetOps.CanCopy(preset))
                throw new InvalidOperationException("The preset " + preset.name + " has items whose types are missing — restore the types first.");
            JsonNode root = JsonNode.NewObject().Add(PresetJsonKeys.FormatKey, JsonNode.Of((long)PresetJsonKeys.Format));
            if (!string.IsNullOrEmpty(preset.m_Alias))
                root.Add(PresetJsonKeys.AliasKey, JsonNode.Of(preset.m_Alias));
            JsonNode items = JsonNode.NewArray();
            root.Add(PresetJsonKeys.ItemsKey, items);
            var holder = ScriptableObject.CreateInstance<FeedbackPreset>();
            holder.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var paths = new List<string>();
                for (int i = 0; i < preset.m_Items.Count; i++)
                {
                    FeedbackItem item = preset.m_Items[i];
                    string where = PresetJsonKeys.ItemsKey + "[" + i + "]";
                    if (item == null)
                        throw new InvalidOperationException(where + " of " + preset.name + " is empty.");
                    if (!PresetJsonKeys.Leaf(item, out CatalogLeaf leaf))
                        throw new InvalidOperationException(where + " of " + preset.name + ": " + item.GetType().Name + " is not in the Add menu.");
                    paths.Add(PresetJsonKeys.PathOf(leaf));
                    holder.m_Items.Add(ItemFactory.Create(leaf));
                }
                var so = new SerializedObject(preset);
                var made = new SerializedObject(holder);
                for (int i = 0; i < paths.Count; i++)
                {
                    string slot = ItemListEdits.ItemsPath + ".Array.data[" + i + "]";
                    items.Add(Item(so.FindProperty(slot), made.FindProperty(slot), preset.m_Items[i], paths[i], PresetJsonKeys.ItemsKey + "[" + i + "]"));
                }
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
            return JsonText.Write(root);
        }

        static JsonNode Item(SerializedProperty actual, SerializedProperty start, FeedbackItem value, string path, string where)
        {
            JsonNode o = JsonNode.NewObject().Add(PresetJsonKeys.FeedbackKey, JsonNode.Of(path));
            HashSet<string> settable = PresetJsonKeys.Settable(actual, value);
            string itemPath = actual.propertyPath;
            foreach (SerializedProperty c in PresetJsonKeys.Children(actual))
            {
                string rel = PresetJsonKeys.Relative(c, itemPath);
                string key = PresetJsonKeys.Key(c.name);
                if (rel == PresetJsonKeys.MotionPath || PresetJsonKeys.Group(rel))
                {
                    SerializedProperty parent = rel == PresetJsonKeys.MotionPath ? c.FindPropertyRelative("m_Params") : c;
                    if (parent == null)
                        continue;
                    JsonNode group = JsonNode.NewObject();
                    foreach (SerializedProperty gc in PresetJsonKeys.Children(parent))
                    {
                        string r = PresetJsonKeys.Relative(gc, itemPath);
                        if (!settable.Contains(PresetJsonKeys.Unit(r)))
                            continue;
                        JsonNode v = Value(gc, start.FindPropertyRelative(r), value, r, itemPath, where + "." + key + "." + PresetJsonKeys.Key(gc.name));
                        if (v != null)
                            group.Add(PresetJsonKeys.Key(gc.name), v);
                    }
                    if (group.Members.Count > 0)
                        o.Add(key, group);
                    continue;
                }
                if (!settable.Contains(PresetJsonKeys.Unit(rel)))
                    continue;
                JsonNode field = Value(c, start.FindPropertyRelative(rel), value, rel, itemPath, where + "." + key);
                if (field != null)
                    o.Add(key, field);
            }
            return o;
        }

        // a field's JSON when it differs from the new item's (start) — null when it is the same; with no start (an array's
        // element) every field
        static JsonNode Value(SerializedProperty p, SerializedProperty start, FeedbackItem item, string rel, string itemPath, string where)
        {
            if (PresetJsonKeys.UnityEvent(p))
            {
                if (PresetJsonKeys.Listeners(p) == 0)
                    return null;
                throw new InvalidOperationException(where + ": a UnityEvent's listeners are not written in JSON.");
            }
            if (p.propertyType == SerializedPropertyType.Generic && p.isArray)
            {
                if (start != null && SerializedProperty.DataEquals(p, start))
                    return null;
                JsonNode a = JsonNode.NewArray();
                for (int i = 0; i < p.arraySize; i++)
                {
                    SerializedProperty e = p.GetArrayElementAtIndex(i);
                    JsonNode v = Value(e, null, item, PresetJsonKeys.Relative(e, itemPath), itemPath, where + "[" + i + "]");
                    a.Add(v ?? (e.propertyType == SerializedPropertyType.Generic ? JsonNode.NewObject() : JsonNode.Null()));
                }
                return a;
            }
            if (p.propertyType == SerializedPropertyType.Generic && p.type != PresetJsonValues.EaseTypeName)
            {
                bool target = p.type == PresetJsonKeys.TargetRefType, channel = p.type == PresetJsonKeys.ChannelRefType;
                // the item's own target is never Direct in a preset; another target's empty Direct is written, its
                // object is not
                if (target && (TargetRefMode)p.FindPropertyRelative("m_Mode").intValue == TargetRefMode.Direct)
                {
                    if (rel == "m_Target")
                        throw new InvalidOperationException(where + ": " + PresetJsonImport.DirectText + ".");
                    if (p.FindPropertyRelative("m_Object").objectReferenceValue != null)
                        throw new InvalidOperationException(where + ": a Direct target's object is not written in JSON.");
                }
                JsonNode o = JsonNode.NewObject();
                foreach (SerializedProperty c in PresetJsonKeys.Children(p))
                {
                    if ((target && !PresetJsonKeys.TargetReads(p, c.name)) || (channel && !PresetJsonKeys.ChannelReads(p, c.name)))
                        continue;
                    JsonNode v = Value(c, start?.FindPropertyRelative(c.name), item, PresetJsonKeys.Relative(c, itemPath), itemPath, where + "." + PresetJsonKeys.Key(c.name));
                    if (v != null)
                        o.Add(PresetJsonKeys.Key(c.name), v);
                }
                return o.Members.Count > 0 || start == null ? o : null;
            }
            if (p.propertyType == SerializedPropertyType.ManagedReference)
            {
                if (start != null && SerializedProperty.DataEquals(p, start))
                    return null;
                throw new InvalidOperationException(where + ": this field is not written in JSON.");
            }
            if (start != null && PresetJsonValues.Same(p, start, item, rel))
                return null;
            if (p.propertyType == SerializedPropertyType.AnimationCurve)
                return PresetJsonValues.CurveJson(p.animationCurveValue, start?.animationCurveValue);
            if (p.propertyType == SerializedPropertyType.Gradient)
                return PresetJsonValues.GradientJson(p.gradientValue, start?.gradientValue);
            return PresetJsonValues.ToJson(p, item, rel) ?? throw new InvalidOperationException(where + ": this field is not written in JSON.");
        }
    }
}
