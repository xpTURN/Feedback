using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Editor
{
    // JSON → a preset asset: each item made from its Add menu leaf as the Add menu makes it, the JSON's fields written onto
    // it, each written field judged against the item's final state (the fields the inspector draws there) — then the asset
    // written at once, or nothing when anything is wrong
    internal static class PresetJsonImport
    {
        internal const string UndoName = "Feedback Preset from JSON";
        internal const string DirectText = "a preset holds no Direct target — use Self, Child, Parent, Anchor, Main Camera or Channel";
        internal const string NotUsedText = "not used by {0} with these settings — the inspector does not show it";
        internal const string InfiniteText = "Infinite has no use with this motion — the item never ends, and the inspector shows the switch only to turn it off";
        internal const string NotRegisteredText = "the package or module this feedback needs is not installed — players skip it";
        internal const string NotInBuildsText = "its assembly is not in builds — players in builds skip it";

        readonly struct Touch
        {
            internal readonly string Path;
            internal readonly JsonNode Node;
            internal readonly string Where;

            internal Touch(string path, JsonNode node, string where)
            {
                Path = path;
                Node = node;
                Where = where;
            }
        }

        sealed class Job
        {
            internal int Slot;
            internal JsonNode Node;
            internal string Where;
            internal CatalogLeaf Leaf;
            internal readonly List<Touch> Touched = new List<Touch>();
        }

        internal static FeedbackPresetJsonResult Import(string json, string assetPath) => Import(json, assetPath, FeedbackCatalog.All);

        // catalog: the leaves the paths are looked up in — the Add menu's
        internal static FeedbackPresetJsonResult Import(string json, string assetPath, IReadOnlyList<CatalogLeaf> catalog)
        {
            var report = new PresetJsonReport();
            string path = CheckPath(assetPath, report);
            JsonNode root = JsonText.Parse(json, out string syntax);
            if (syntax != null)
            {
                report.Errors.Add(syntax);
                return new FeedbackPresetJsonResult(null, report, null);
            }
            LooseTwins(root, "", report);
            if (!Root(root, report, out string alias, out JsonNode items))
                return new FeedbackPresetJsonResult(null, report, null);

            var holder = ScriptableObject.CreateInstance<FeedbackPreset>();
            holder.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                List<Job> jobs = Make(items, catalog, holder, report);
                var so = new SerializedObject(holder);
                foreach (Job job in jobs)
                {
                    SerializedProperty item = so.FindProperty(ItemListEdits.ItemsPath + ".Array.data[" + job.Slot + "]");
                    ApplyObject(job.Node, item, item.propertyPath, holder.m_Items[job.Slot], job.Where, true, job.Touched, report);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                so.Update();
                foreach (Job job in jobs)
                    Judge(job, so.FindProperty(ItemListEdits.ItemsPath + ".Array.data[" + job.Slot + "]"), holder.m_Items[job.Slot], report);
                if (report.Errors.Count > 0 || path == null)
                    return new FeedbackPresetJsonResult(null, report, null);
                FeedbackPreset preset = Write(path, alias, ItemCopier.Copies(holder.m_Items), report);
                return new FeedbackPresetJsonResult(preset, report, preset != null ? FeedbackValidation.Validate(preset) : null);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        // an .asset path in Assets/ or a package of the project (not this package), in a folder that is there, free or a
        // Feedback Preset whose item types are all present — its name not starting with a dot, which Unity does not
        // import, nor past 250 bytes in UTF-8, and no control character in it; split at its last '/' on every platform
        static string CheckPath(string assetPath, PresetJsonReport report)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                report.Error("", null, "no asset path");
                return null;
            }
            string path = assetPath.Replace('\\', '/');
            if (!path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
            {
                report.Error("", null, "the asset path must end in .asset — " + path);
                return null;
            }
            int slash = path.LastIndexOf('/');
            string name = path.Substring(slash + 1);
            foreach (char c in path)
            {
                if (c < ' ')
                {
                    report.Error("", null, "a path cannot hold a control character — " + path);
                    return null;
                }
            }
            if (name.StartsWith(".", StringComparison.Ordinal))
            {
                report.Error("", null, "Unity does not import a name that starts with a dot — " + path);
                return null;
            }
            if (System.Text.Encoding.UTF8.GetByteCount(name) > 250)
            {
                report.Error("", null, "the name is longer than Unity takes (250 bytes in UTF-8) — " + path);
                return null;
            }
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) && !path.StartsWith("Packages/", StringComparison.Ordinal))
            {
                report.Error("", null, "the asset path must be under Assets/ or Packages/ — " + path);
                return null;
            }
            if (path.StartsWith("Packages/com.xpturn.feedback/", StringComparison.OrdinalIgnoreCase))
            {
                report.Error("", null, "the package's own presets are not written — copy the preset into Assets/ — " + path);
                return null;
            }
            if (path.StartsWith("Packages/", StringComparison.Ordinal))
            {
                UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
                if (package == null || (package.source != UnityEditor.PackageManager.PackageSource.Embedded && package.source != UnityEditor.PackageManager.PackageSource.Local))
                {
                    report.Error("", null, "the package is read-only — write the preset under Assets/ or in an embedded or local package — " + path);
                    return null;
                }
            }
            string folder = path.Substring(0, slash);
            if (!AssetDatabase.IsValidFolder(folder))
            {
                report.Error("", null, "no folder " + folder + " — " + path);
                return null;
            }
            Object existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing == null && File.Exists(path))
            {
                report.Error("", null, "a file that is not a Feedback Preset is at " + path);
                return null;
            }
            if (existing != null && !(existing is FeedbackPreset))
            {
                report.Error("", null, "a " + existing.GetType().Name + " is at " + path + ", not a Feedback Preset");
                return null;
            }
            if (existing is FeedbackPreset preset && !PresetOps.CanCopy(preset))
            {
                report.Error("", null, "the preset at " + path + " has items whose types are missing — they would be lost; restore the types first");
                return null;
            }
            return path;
        }

        // { "Format": 1, "Alias": …, "Items": [ … ] }
        static bool Root(JsonNode root, PresetJsonReport report, out string alias, out JsonNode items)
        {
            alias = "";
            items = null;
            if (root.Kind != JsonKind.Object)
            {
                report.Error("", root, "an object { \"Format\": 1, \"Items\": [ … ] } was expected");
                return false;
            }
            JsonNode format = null;
            foreach (KeyValuePair<string, JsonNode> m in root.Members)
            {
                switch (PresetJsonKeys.Loose(m.Key))
                {
                    case "format":
                        format = m.Value;
                        break;
                    case "alias":
                        if (m.Value.Kind == JsonKind.String)
                            alias = m.Value.Text;
                        else if (m.Value.Kind != JsonKind.Null)
                            report.Error(PresetJsonKeys.AliasKey, m.Value, "a string was expected");
                        break;
                    case "items":
                        items = m.Value;
                        break;
                    default:
                        report.Error(m.Key, m.Value, "no such key" + PresetJsonValues.Suggest(m.Key, new[] { PresetJsonKeys.FormatKey, PresetJsonKeys.AliasKey, PresetJsonKeys.ItemsKey }));
                        break;
                }
            }
            if (format == null)
                report.Error(PresetJsonKeys.FormatKey, root, "the format is missing — \"Format\": " + PresetJsonKeys.Format);
            else if (format.Kind != JsonKind.Number || Math.Floor(format.Number) != format.Number || format.Number < 1)
                report.Error(PresetJsonKeys.FormatKey, format, "the format is a whole number — \"Format\": " + PresetJsonKeys.Format);
            else if (format.Number > PresetJsonKeys.Format)
                report.Error(PresetJsonKeys.FormatKey, format, "format " + format.Text + " is from a newer version of the package — this one reads format " + PresetJsonKeys.Format);
            if (items == null)
                report.Error(PresetJsonKeys.ItemsKey, root, "the items are missing — \"Items\": [ … ]");
            else if (items.Kind != JsonKind.Array)
                report.Error(PresetJsonKeys.ItemsKey, items, "an array of items was expected");
            return report.Errors.Count == 0;
        }

        // in every object of the document, a key that differs from an earlier one only in case and spaces is an error
        static void LooseTwins(JsonNode node, string where, PresetJsonReport report)
        {
            if (node.Kind == JsonKind.Array)
            {
                for (int i = 0; i < node.Items.Count; i++)
                    LooseTwins(node.Items[i], where + "[" + i + "]", report);
                return;
            }
            if (node.Kind != JsonKind.Object)
                return;
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, JsonNode> m in node.Members)
            {
                string at = where.Length == 0 ? m.Key : where + "." + m.Key;
                string loose = PresetJsonKeys.Loose(m.Key);
                if (seen.TryGetValue(loose, out string first))
                    report.Error(at, m.Value, "the same key as \"" + first + "\" — upper and lower case and spaces do not matter");
                else
                    seen.Add(loose, m.Key);
                LooseTwins(m.Value, at, report);
            }
        }

        // each item from its leaf — the Add menu's new item — into the holder
        static List<Job> Make(JsonNode items, IReadOnlyList<CatalogLeaf> catalog, FeedbackPreset holder, PresetJsonReport report)
        {
            var jobs = new List<Job>();
            for (int i = 0; i < items.Items.Count; i++)
            {
                JsonNode node = items.Items[i];
                string where = PresetJsonKeys.ItemsKey + "[" + i + "]";
                if (node.Kind != JsonKind.Object)
                {
                    report.Error(where, node, "an object { \"Feedback\": \"…\" } was expected");
                    continue;
                }
                JsonNode path = null;
                foreach (KeyValuePair<string, JsonNode> m in node.Members)
                {
                    if (PresetJsonKeys.Loose(m.Key) == "feedback")
                        path = m.Value;
                }
                if (path == null || path.Kind != JsonKind.String)
                {
                    report.Error(where, path ?? node, "\"Feedback\": the item's Add menu path, such as \"Transform/Scale/Punch\", was expected");
                    continue;
                }
                if (!PresetJsonKeys.FindLeaf(path.Text, catalog, out CatalogLeaf leaf, out string closest))
                {
                    report.Error(where + "." + PresetJsonKeys.FeedbackKey, path, "no feedback \"" + path.Text + "\" in the Add menu" + (closest != null ? " — did you mean \"" + closest + "\"?" : ""));
                    continue;
                }
                string at = where + " (" + PresetJsonKeys.PathOf(leaf) + ")";
                if (!leaf.Registered)
                    report.Warning(at, path, NotRegisteredText);
                else if (leaf.Path.EndsWith(FeedbackCatalog.NotInBuilds, StringComparison.Ordinal))
                    report.Warning(at, path, NotInBuildsText);
                jobs.Add(new Job { Slot = holder.m_Items.Count, Node = node, Where = where, Leaf = leaf });
                holder.m_Items.Add(ItemFactory.Create(leaf));
            }
            return jobs;
        }

        // an object's members onto a property's children — matched by key, loosely; the item's Motion is its parameters
        static void ApplyObject(JsonNode obj, SerializedProperty node, string itemPath, FeedbackItem item, string where, bool root, List<Touch> touched, PresetJsonReport report)
        {
            List<SerializedProperty> children = PresetJsonKeys.Children(node);
            var byKey = new Dictionary<string, SerializedProperty>(StringComparer.Ordinal);
            var keys = new List<string>();
            foreach (SerializedProperty c in children)
            {
                string k = PresetJsonKeys.Key(c.name);
                byKey[PresetJsonKeys.Loose(k)] = c;
                keys.Add(k);
            }
            foreach (KeyValuePair<string, JsonNode> m in obj.Members)
            {
                string loose = PresetJsonKeys.Loose(m.Key);
                if (root && loose == "feedback")
                    continue;
                if (!byKey.TryGetValue(loose, out SerializedProperty child))
                {
                    report.Error(where + "." + m.Key, m.Value, "no such field" + PresetJsonValues.Suggest(m.Key, keys));
                    continue;
                }
                string at = where + "." + PresetJsonKeys.Key(child.name);
                string rel = PresetJsonKeys.Relative(child, itemPath);
                if (child.propertyType == SerializedPropertyType.ManagedReference)
                {
                    SerializedProperty parameters = rel == PresetJsonKeys.MotionPath ? child.FindPropertyRelative("m_Params") : null;
                    if (parameters == null)
                        report.Error(at, m.Value, "this field cannot be written in JSON");
                    else if (m.Value.Kind != JsonKind.Object)
                        report.Error(at, m.Value, "the motion's parameters as an object were expected — the motion itself is the last part of the Feedback path");
                    else
                        ApplyObject(m.Value, parameters, itemPath, item, at, false, touched, report);
                    continue;
                }
                ApplyField(m.Value, child, rel, itemPath, item, at, touched, report);
            }
        }

        // a list's element as a new object of its class, so the keys an entry leaves out keep the class's own defaults — a
        // grown list's element is all zeros
        static void NewEntry(SerializedProperty element, FeedbackItem item, string itemPath)
        {
            Type type = PresetJsonKeys.FieldType(item, PresetJsonKeys.Relative(element, itemPath));
            if (type != null && type.IsClass && !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null)
                element.boxedValue = Activator.CreateInstance(type);
        }

        static void ApplyField(JsonNode v, SerializedProperty p, string rel, string itemPath, FeedbackItem item, string at, List<Touch> touched, PresetJsonReport report)
        {
            if (PresetJsonKeys.UnityEvent(p))
            {
                report.Error(at, v, "a UnityEvent's listeners are not written in JSON — add them in the inspector");
                return;
            }
            if (p.propertyType == SerializedPropertyType.Generic && p.isArray)
            {
                if (v.Kind != JsonKind.Array)
                {
                    report.Error(at, v, "an array was expected, found " + JsonNode.KindName(v.Kind));
                    return;
                }
                p.arraySize = 0;
                p.arraySize = v.Items.Count;
                for (int i = 0; i < v.Items.Count; i++)
                {
                    SerializedProperty element = p.GetArrayElementAtIndex(i);
                    string elementAt = at + "[" + i + "]";
                    if (element.propertyType == SerializedPropertyType.Generic && !element.isArray && element.type != PresetJsonValues.EaseTypeName)
                    {
                        if (v.Items[i].Kind != JsonKind.Object)
                            report.Error(elementAt, v.Items[i], "an object was expected");
                        else
                        {
                            NewEntry(element, item, itemPath);
                            ApplyObject(v.Items[i], element, itemPath, item, elementAt, false, touched, report);
                        }
                    }
                    else
                    {
                        PresetJsonValues.Apply(v.Items[i], element, item, PresetJsonKeys.Relative(element, itemPath), elementAt, report);
                    }
                }
                touched.Add(new Touch(rel, v, at));
                return;
            }
            if (p.propertyType == SerializedPropertyType.Generic && p.type != PresetJsonValues.EaseTypeName)
            {
                if (v.Kind != JsonKind.Object)
                {
                    report.Error(at, v, "an object was expected, found " + JsonNode.KindName(v.Kind));
                    return;
                }
                ApplyObject(v, p, itemPath, item, at, false, touched, report);
                return;
            }
            PresetJsonValues.Apply(v, p, item, rel, at, report);
            touched.Add(new Touch(rel, v, at));
        }

        // every written field against the item's final state: a field the inspector does not draw · a target's or a channel's
        // field its mode does not read is refused; Infinite on a motion with no use for it is a warning
        static void Judge(Job job, SerializedProperty item, FeedbackItem value, PresetJsonReport report)
        {
            HashSet<string> settable = PresetJsonKeys.Settable(item, value);
            string leaf = PresetJsonKeys.PathOf(job.Leaf);
            foreach (Touch t in job.Touched)
            {
                if (!settable.Contains(PresetJsonKeys.Unit(t.Path)))
                {
                    report.Error(t.Where, t.Node, string.Format(NotUsedText, leaf));
                    continue;
                }
                if (ModeRefusal(item, t.Path) is string refusal)
                {
                    report.Error(t.Where, t.Node, refusal);
                    continue;
                }
                if (t.Path == "m_Timing.m_Infinite" && value.m_Timing.m_Infinite && ItemRules.InfiniteUnused(value))
                    report.Warning(t.Where, t.Node, InfiniteText);
            }
        }

        // the first TargetRef · ChannelRef on the path whose mode does not read the next field, or the item's own
        // target as Direct — another target's empty Direct is a value of its own (Set Parent's scene root)
        static string ModeRefusal(SerializedProperty item, string path)
        {
            string[] seg = path.Split('.');
            string prefix = null;
            for (int i = 0; i + 1 < seg.Length; i++)
            {
                prefix = prefix == null ? seg[i] : prefix + "." + seg[i];
                SerializedProperty p = item.FindPropertyRelative(prefix);
                if (p == null || p.propertyType != SerializedPropertyType.Generic)
                    continue;
                string next = seg[i + 1];
                if (p.type == PresetJsonKeys.TargetRefType && prefix == "m_Target" && next == "m_Mode" && (TargetRefMode)p.FindPropertyRelative("m_Mode").intValue == TargetRefMode.Direct)
                    return DirectText;
                if (p.type == PresetJsonKeys.TargetRefType && !PresetJsonKeys.TargetReads(p, next))
                    return next == "m_Object" ? DirectText : "Mode " + (TargetRefMode)p.FindPropertyRelative("m_Mode").intValue + " does not use " + PresetJsonKeys.Key(next);
                if (p.type == PresetJsonKeys.ChannelRefType && !PresetJsonKeys.ChannelReads(p, next))
                    return "Mode " + (ChannelRefMode)p.FindPropertyRelative("m_Mode").intValue + " does not use " + PresetJsonKeys.Key(next);
            }
            return null;
        }

        // a new asset (not an undo step — the asset is made), or the preset's list and alias replaced in one undo group
        // (its GUID and the players that link it kept); null, with the error, when Unity cannot make the asset
        static FeedbackPreset Write(string path, string alias, List<FeedbackItem> items, PresetJsonReport report)
        {
            var existing = AssetDatabase.LoadMainAssetAtPath(path) as FeedbackPreset;
            if (existing != null)
            {
                Undo.IncrementCurrentGroup();
                Undo.SetCurrentGroupName(UndoName);
                int group = Undo.GetCurrentGroup();
                var so = new SerializedObject(existing);
                so.FindProperty(ItemListEdits.ItemsPath).arraySize = 0;
                so.FindProperty("m_Alias").stringValue = alias;
                so.ApplyModifiedProperties();
                ItemListEdits.Insert(new SerializedObject(existing), ItemListEdits.ItemsPath, -1, items, UndoName, true, out _);
                Undo.CollapseUndoOperations(group);
                AssetDatabase.SaveAssetIfDirty(existing);
                return existing;
            }
            var made = ScriptableObject.CreateInstance<FeedbackPreset>();
            made.m_Alias = alias;
            try
            {
                AssetDatabase.CreateAsset(made, path);
            }
            catch (UnityException)
            {
            }
            if (AssetDatabase.LoadMainAssetAtPath(path) != made)
            {
                // the file the database took (under StreamingAssets), then the object — a failed CreateAsset can leave
                // it marked as an asset
                if (AssetDatabase.Contains(made))
                    AssetDatabase.DeleteAsset(path);
                if (made != null)
                    Object.DestroyImmediate(made, true);
                report.Error("", null, "the asset could not be made at " + path + " — the Console has Unity's reason");
                return null;
            }
            ItemListEdits.Insert(new SerializedObject(made), ItemListEdits.ItemsPath, -1, items, UndoName, true, out _);
            AssetDatabase.SaveAssetIfDirty(made);
            Undo.ClearUndo(made);
            return made;
        }
    }
}
