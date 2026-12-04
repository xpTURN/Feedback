using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using xpTURN.Feedback.Editor;
using xpTURN.Feedback.Tests.Extension;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests.Editor
{
    // a preset from JSON and back: the round trip of the package's presets and of every field the inspector draws, the Add
    // menu's new item for what is left out, the keys, the value forms, the refusals and the warnings, an overwrite that keeps
    // the links, the findings, a user's feedback, the menus, a deterministic export and an import in play
    public sealed class PresetJsonTests
    {
        internal const string Dir = "Assets/PresetJsonTests";
        const string PackagePresets = "Packages/com.xpturn.feedback/Presets";

        readonly List<Object> m_Made = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            if (!AssetDatabase.IsValidFolder(Dir))
                AssetDatabase.CreateFolder("Assets", "PresetJsonTests");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in m_Made)
            {
                if (o != null)
                    Object.DestroyImmediate(o);
            }
            m_Made.Clear();
            AssetDatabase.DeleteAsset(Dir);
        }

        // ' for " — the JSON in the tests stays readable
        internal static string J(string text) => text.Replace('\'', '"');

        internal static string Items(params string[] items) => J("{'Format': 1, 'Items': [") + string.Join(", ", items.Select(J)) + "]}";

        static FeedbackPresetJsonResult Import(string json, string name) => FeedbackPresetJson.Import(json, Dir + "/" + name + ".asset");

        static FeedbackPresetJsonResult Imported(string json, string name)
        {
            FeedbackPresetJsonResult r = Import(json, name);
            Assert.That(r.Succeeded, Is.True, r.ToString());
            return r;
        }

        static List<CatalogLeaf> PackageLeaves() => FeedbackCatalog.All.Where(l => !l.Custom).ToList();

        static SerializedProperty Slot(SerializedObject so, int i) => so.FindProperty(ItemListEdits.ItemsPath + ".Array.data[" + i + "]");

        // ---- the fields an item takes: the inspector's own lists, read here directly (not through the importer)

        internal static HashSet<string> Taken(SerializedProperty item, FeedbackItem value)
        {
            var set = new HashSet<string> { "m_Active" };
            foreach (string f in ItemBody.FieldsOf(item, value))
            {
                if (f == "m_Motion")
                    continue;
                set.Add(f);
                if (f == "m_ComponentType" && value is ComponentEnabledItem)
                    set.Add("m_ComponentIndex");
            }
            if (value is TargetItem t && t.m_Motion != null)
            {
                SerializedProperty parameters = item.FindPropertyRelative("m_Motion.m_Params");
                bool perAxis = parameters.FindPropertyRelative("m_PerAxis")?.boolValue ?? false;
                foreach (SerializedProperty p in PresetJsonKeys.Children(parameters))
                {
                    if (ItemRules.MotionParameterVisible(t.Traits.ValueKind, p.name, perAxis))
                        set.Add("m_Motion.m_Params." + p.name);
                }
            }
            return set;
        }

        static int ComponentsOf(FeedbackItem item, string rel, out bool flag)
        {
            flag = false;
            if (!(item is TargetItem t) || !rel.StartsWith("m_Motion.m_Params.", StringComparison.Ordinal))
                return 4;
            ValueKind kind = t.Traits.ValueKind;
            if (ItemRules.PerComponent(rel.Substring(rel.LastIndexOf('.') + 1)) && (kind == ValueKind.Color || kind == ValueKind.Bool))
                kind = ValueKind.Vector4;
            flag = kind == ValueKind.Bool;
            return ValueField.Components(kind);
        }

        // the differences of two items on the fields the first takes now — a target value by its kind's components, a
        // TargetRef by its mode's fields, a curve's weights only where they count
        internal static List<string> Differences(SerializedProperty a, FeedbackItem av, SerializedProperty b)
        {
            var into = new List<string>();
            foreach (string unit in Taken(a, av).OrderBy(x => x, StringComparer.Ordinal))
            {
                SerializedProperty x = a.FindPropertyRelative(unit), y = b.FindPropertyRelative(unit);
                if (x == null || y == null)
                {
                    into.Add(unit + ": not found");
                    continue;
                }
                Compare(x, y, av, unit, into);
            }
            return into;
        }

        static void Compare(SerializedProperty x, SerializedProperty y, FeedbackItem item, string rel, List<string> into)
        {
            if (x.propertyType != y.propertyType)
            {
                into.Add(rel + ": " + x.propertyType + " / " + y.propertyType);
                return;
            }
            if (x.propertyType == SerializedPropertyType.Generic && x.type.StartsWith("UnityEvent", StringComparison.Ordinal))
            {
                if (PresetJsonKeys.Listeners(x) != PresetJsonKeys.Listeners(y))
                    into.Add(rel + ": listeners");
                return;
            }
            if (x.propertyType == SerializedPropertyType.Generic && x.isArray)
            {
                if (x.arraySize != y.arraySize)
                {
                    into.Add(rel + ": size " + x.arraySize + " / " + y.arraySize);
                    return;
                }
                for (int i = 0; i < x.arraySize; i++)
                    Compare(x.GetArrayElementAtIndex(i), y.GetArrayElementAtIndex(i), item, rel + ".Array.data[" + i + "]", into);
                return;
            }
            if (x.propertyType == SerializedPropertyType.Generic)
            {
                foreach (SerializedProperty c in PresetJsonKeys.Children(x))
                {
                    if (x.type == "TargetRef" && !TargetReadsHere(x, c.name))
                        continue;
                    if (x.type == "ChannelRef" && !(c.name == "m_Mode" || (c.name == "m_Id" && x.FindPropertyRelative("m_Mode").intValue == 0) || (c.name == "m_Asset" && x.FindPropertyRelative("m_Mode").intValue == 1)))
                        continue;
                    Compare(c, y.FindPropertyRelative(c.name), item, rel + "." + c.name, into);
                }
                return;
            }
            switch (x.propertyType)
            {
                case SerializedPropertyType.Vector4:
                {
                    int n = ComponentsOf(item, rel, out bool flag);
                    Vector4 p = x.vector4Value, q = y.vector4Value;
                    bool same = flag ? (p.x != 0f) == (q.x != 0f) : Enumerable.Range(0, n).All(i => p[i].Equals(q[i]));
                    if (!same)
                        into.Add(rel + ": " + p + " / " + q);
                    return;
                }
                case SerializedPropertyType.Float:
                    if (x.type == "double" ? !x.doubleValue.Equals(y.doubleValue) : !x.floatValue.Equals(y.floatValue))
                        into.Add(rel + ": " + (x.type == "double" ? x.doubleValue : x.floatValue) + " / " + (y.type == "double" ? y.doubleValue : y.floatValue));
                    return;
                case SerializedPropertyType.AnimationCurve:
                    if (!SameCurve(x.animationCurveValue, y.animationCurveValue))
                        into.Add(rel + ": curve");
                    return;
                case SerializedPropertyType.Gradient:
                {
                    Gradient g = x.gradientValue, h = y.gradientValue;
                    if (g.mode != h.mode || g.colorSpace != h.colorSpace || !g.colorKeys.SequenceEqual(h.colorKeys) || !g.alphaKeys.SequenceEqual(h.alphaKeys))
                        into.Add(rel + ": gradient");
                    return;
                }
            }
            if (!SerializedProperty.DataEquals(x, y))
                into.Add(rel + ": differs");
        }

        static bool TargetReadsHere(SerializedProperty target, string child)
        {
            var mode = (TargetRefMode)target.FindPropertyRelative("m_Mode").intValue;
            var lookup = (ChildLookup)target.FindPropertyRelative("m_ChildLookup").intValue;
            return child == "m_Mode" || (child == "m_ChildLookup" && mode == TargetRefMode.Child)
                || (child == "m_Path" && mode == TargetRefMode.Child && lookup == ChildLookup.Path)
                || (child == "m_Index" && mode == TargetRefMode.Child && lookup == ChildLookup.Index)
                || (child == "m_Anchor" && mode == TargetRefMode.Anchor) || (child == "m_Channel" && mode == TargetRefMode.Channel);
        }

        static bool SameCurve(AnimationCurve a, AnimationCurve b)
        {
            if (a == null || b == null)
                return (a?.length ?? 0) == (b?.length ?? 0);
            if (a.length != b.length || a.preWrapMode != b.preWrapMode || a.postWrapMode != b.postWrapMode)
                return false;
            for (int i = 0; i < a.length; i++)
            {
                Keyframe k = a[i], m = b[i];
                if (!k.time.Equals(m.time) || !k.value.Equals(m.value) || !k.inTangent.Equals(m.inTangent) || !k.outTangent.Equals(m.outTangent) || k.weightedMode != m.weightedMode)
                    return false;
                if (k.weightedMode != WeightedMode.None && (!k.inWeight.Equals(m.inWeight) || !k.outWeight.Equals(m.outWeight)))
                    return false;
            }
            return true;
        }

        // every saved field the same — the managed references by their types
        static List<string> AllDifferences(SerializedProperty a, SerializedProperty b)
        {
            var into = new List<string>();
            SerializedProperty x = a.Copy(), y = b.Copy();
            SerializedProperty xEnd = a.GetEndProperty(), yEnd = b.GetEndProperty();
            int baseLength = a.propertyPath.Length;
            bool more = x.Next(true), moreY = y.Next(true);
            while (more && moreY && !SerializedProperty.EqualContents(x, xEnd) && !SerializedProperty.EqualContents(y, yEnd))
            {
                string rx = x.propertyPath.Substring(baseLength), ry = y.propertyPath.Substring(b.propertyPath.Length);
                if (rx != ry)
                {
                    into.Add("paths " + rx + " / " + ry);
                    return into;
                }
                if (x.propertyType == SerializedPropertyType.ManagedReference)
                {
                    if (x.managedReferenceFullTypename != y.managedReferenceFullTypename)
                        into.Add(rx + ": " + x.managedReferenceFullTypename + " / " + y.managedReferenceFullTypename);
                }
                else if (x.propertyType != SerializedPropertyType.Generic && !SerializedProperty.DataEquals(x, y))
                {
                    into.Add(rx);
                }
                more = x.Next(true);
                moreY = y.Next(true);
            }
            return into;
        }

        // ---- T1: the package's presets go out and come back the same

        [Test]
        public void PJ01_ThePackagePresetsRoundTrip()
        {
            string[] guids = AssetDatabase.FindAssets("t:FeedbackPreset", new[] { PackagePresets });
            Assert.That(guids.Length, Is.GreaterThanOrEqualTo(21));
            foreach (string guid in guids)
            {
                var preset = AssetDatabase.LoadAssetAtPath<FeedbackPreset>(AssetDatabase.GUIDToAssetPath(guid));
                string json = FeedbackPresetJson.Export(preset);
                FeedbackPreset back = Imported(json, preset.name).Preset;
                Assert.That(back.m_Items.Count, Is.EqualTo(preset.m_Items.Count), preset.name);
                Assert.That(back.Alias, Is.EqualTo(preset.Alias));
                var a = new SerializedObject(preset);
                var b = new SerializedObject(back);
                for (int i = 0; i < preset.m_Items.Count; i++)
                {
                    Assert.That(back.m_Items[i].GetType(), Is.EqualTo(preset.m_Items[i].GetType()));
                    Assert.That((back.m_Items[i] as TargetItem)?.m_Motion?.GetType(), Is.EqualTo((preset.m_Items[i] as TargetItem)?.m_Motion?.GetType()));
                    Assert.That(Differences(Slot(a, i), preset.m_Items[i], Slot(b, i)), Is.Empty, preset.name + " Items[" + i + "]");
                }
                Assert.That(FeedbackPresetJson.Export(back), Is.EqualTo(json), preset.name + ": the export of the import");
            }
        }

        // ---- T1b: every field the inspector draws, changed, goes out and comes back

        [Test]
        public void PJ01b_EveryTakenFieldRoundTrips()
        {
            Dictionary<Type, Object> assets = Assets();
            var preset = ScriptableObject.CreateInstance<FeedbackPreset>();
            m_Made.Add(preset);
            List<CatalogLeaf> leaves = PackageLeaves();
            foreach (CatalogLeaf leaf in leaves)
                preset.m_Items.Add(ItemFactory.Create(leaf));
            var so = new SerializedObject(preset);
            var changed = new int[leaves.Count];
            for (int i = 0; i < leaves.Count; i++)
            {
                SerializedProperty item = Slot(so, i);
                foreach (string unit in Taken(item, preset.m_Items[i]).OrderBy(x => x, StringComparer.Ordinal))
                    changed[i] += Vary(item.FindPropertyRelative(unit), preset.m_Items[i], unit, assets);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            so.Update();
            Assert.That(Enumerable.Range(0, leaves.Count).Where(i => changed[i] == 0).Select(i => leaves[i].Path), Is.Empty, "a leaf with no field changed");
            string json = FeedbackPresetJson.Export(preset);
            FeedbackPreset back = Imported(json, "Every").Preset;
            var b = new SerializedObject(back);
            var bad = new List<string>();
            for (int i = 0; i < leaves.Count; i++)
                bad.AddRange(Differences(Slot(so, i), preset.m_Items[i], Slot(b, i)).Select(d => leaves[i].Path + " " + d));
            Assert.That(bad, Is.Empty);
            TestContext.WriteLine($"leaves {leaves.Count} · fields changed {changed.Sum()} · JSON {json.Length} chars");
        }

        // a value other than the field's — inside its [Range] · [Min]; a TargetRef to a child's path, a ChannelRef to a
        // number, an asset of the field's type; UnityEvents and a type without an asset left alone. The fields changed
        int Vary(SerializedProperty p, FeedbackItem item, string rel, Dictionary<Type, Object> assets)
        {
            System.Reflection.FieldInfo field = PresetJsonKeys.Field(item, rel);
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean:
                    p.boolValue = !p.boolValue;
                    return 1;
                case SerializedPropertyType.Integer:
                {
                    long v = p.longValue + 1;
                    if (field?.GetCustomAttributes(typeof(UnityEngine.RangeAttribute), false).FirstOrDefault() is UnityEngine.RangeAttribute r && v > r.max)
                        v = p.longValue - 1;
                    p.longValue = v;
                    return 1;
                }
                case SerializedPropertyType.Float:
                {
                    double v = (p.type == "double" ? p.doubleValue : p.floatValue) + 0.25;
                    if (field?.GetCustomAttributes(typeof(UnityEngine.RangeAttribute), false).FirstOrDefault() is UnityEngine.RangeAttribute r && v > r.max)
                        v -= 0.5;
                    if (p.type == "double")
                        p.doubleValue = v;
                    else
                        p.floatValue = (float)v;
                    return 1;
                }
                case SerializedPropertyType.String:
                    p.stringValue += "x";
                    return 1;
                case SerializedPropertyType.Enum:
                {
                    Type t = field.FieldType;
                    Array values = Enum.GetValues(t);
                    if (values.Length < 2)
                        return 0;
                    int at = Array.IndexOf(values, Enum.ToObject(t, p.intValue));
                    p.intValue = Convert.ToInt32(values.GetValue((at + 1) % values.Length), CultureInfo.InvariantCulture);
                    return 1;
                }
                case SerializedPropertyType.Vector2:
                    p.vector2Value += new Vector2(0.25f, 0.5f);
                    return 1;
                case SerializedPropertyType.Vector3:
                    p.vector3Value += new Vector3(0.25f, 0.5f, 0.75f);
                    return 1;
                case SerializedPropertyType.Vector4:
                {
                    int n = ComponentsOf(item, rel, out bool flag);
                    Vector4 v = p.vector4Value;
                    if (flag)
                        v.x = v.x != 0f ? 0f : 1f;
                    else
                        for (int i = 0; i < n; i++)
                            v[i] += 0.25f * (i + 1);
                    p.vector4Value = v;
                    return 1;
                }
                case SerializedPropertyType.Color:
                    p.colorValue = p.colorValue == new Color(0.25f, 0.5f, 0.75f, 1f) ? Color.red : new Color(0.25f, 0.5f, 0.75f, 1f);
                    return 1;
                case SerializedPropertyType.AnimationCurve:
                    p.animationCurveValue = new AnimationCurve(
                        new Keyframe(0f, 0.1f, 0.5f, 0.75f, 0.2f, 0.4f) { weightedMode = WeightedMode.Both },
                        new Keyframe(0.6f, 1f), new Keyframe(1f, 0.25f, float.PositiveInfinity, float.PositiveInfinity))
                    { preWrapMode = WrapMode.Loop, postWrapMode = WrapMode.PingPong };
                    return 1;
                case SerializedPropertyType.Gradient:
                {
                    var g = new Gradient { mode = GradientMode.Fixed, colorSpace = ColorSpace.Linear };
                    g.SetKeys(new[] { new GradientColorKey(new Color(0.1f, 0.2f, 0.3f), 0.1f), new GradientColorKey(new Color(0.9f, 0.8f, 0.7f), 0.9f) },
                        new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(1f, 1f) });
                    p.gradientValue = g;
                    return 1;
                }
                case SerializedPropertyType.LayerMask:
                    p.intValue = p.intValue == 1 ? 2 | 1 : 1;
                    return 1;
                case SerializedPropertyType.ObjectReference:
                {
                    // an audio field takes the type the inspector's field takes; a field of a list, its element's — the
                    // type Unity saves the reference as (PPtr<$Sprite>)
                    Type t = (rel.IndexOf('.') < 0 ? AudioFields.Typed(item, rel) : null) ?? assets.Keys.FirstOrDefault(k => p.type == "PPtr<$" + k.Name + ">") ?? field.FieldType;
                    // a component by its exact type — a prefab's components share its name
                    Object asset = assets.Where(e => typeof(Component).IsAssignableFrom(t) ? e.Key == t : t.IsAssignableFrom(e.Key)).Select(e => e.Value).FirstOrDefault();
                    if (asset == null)
                        return 0;
                    p.objectReferenceValue = asset;
                    return 1;
                }
                case SerializedPropertyType.Generic:
                    if (p.type.StartsWith("UnityEvent", StringComparison.Ordinal))
                        return 0;
                    if (p.type == "TargetRef")
                    {
                        p.FindPropertyRelative("m_Mode").intValue = (int)TargetRefMode.Child;
                        p.FindPropertyRelative("m_ChildLookup").intValue = (int)ChildLookup.Path;
                        p.FindPropertyRelative("m_Path").stringValue = "Arm/Hand";
                        return 1;
                    }
                    if (p.type == "ChannelRef")
                    {
                        p.FindPropertyRelative("m_Mode").intValue = (int)ChannelRefMode.Int;
                        p.FindPropertyRelative("m_Id").intValue = 7;
                        return 1;
                    }
                    if (p.type == PresetJsonValues.EaseTypeName)
                    {
                        p.FindPropertyRelative("m_Type").intValue = (int)EaseType.BackOut;
                        p.FindPropertyRelative("m_P1").floatValue = 2.5f;
                        return 1;
                    }
                    if (p.isArray)
                    {
                        p.arraySize = 1;
                        return 1 + Vary(p.GetArrayElementAtIndex(0), item, rel + ".Array.data[0]", assets);
                    }
                    int n2 = 0;
                    foreach (SerializedProperty c in PresetJsonKeys.Children(p))
                        n2 += Vary(c, item, rel + "." + c.name, assets);
                    return n2;
            }
            return 0;
        }

        // assets of the types the items' fields hold: a material, a prefab with a Feedback Player, a channel, a sprite
        Dictionary<Type, Object> Assets()
        {
            var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            AssetDatabase.CreateAsset(material, Dir + "/Material.mat");
            var channel = ScriptableObject.CreateInstance<FeedbackChannel>();
            AssetDatabase.CreateAsset(channel, Dir + "/Channel.asset");
            var go = new GameObject("Prefab");
            go.AddComponent<FeedbackPlayer>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, Dir + "/Prefab.prefab");
            Object.DestroyImmediate(go);
            return new Dictionary<Type, Object>
            {
                { typeof(Material), material },
                { typeof(FeedbackChannel), channel },
                { typeof(GameObject), prefab },
                { typeof(FeedbackPlayer), prefab.GetComponent<FeedbackPlayer>() },
                { typeof(Transform), prefab.transform },
                { typeof(Sprite), NewSprite("Sprite") },
            };
        }

        // a texture in the test folder imported as one sprite, named as the file
        static Sprite NewSprite(string name)
        {
            string path = Dir + "/" + name + ".png";
            var texture = new Texture2D(4, 4);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // a prefab in the test folder with a Feedback Player on its root
        static FeedbackPlayer NewPrefabPlayer(string name)
        {
            var go = new GameObject(name);
            go.AddComponent<FeedbackPlayer>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, Dir + "/" + name + ".prefab");
            Object.DestroyImmediate(go);
            return prefab.GetComponent<FeedbackPlayer>();
        }

        // ---- T2: what is left out is the Add menu's new item

        [Test]
        public void PJ02_LeftOutIsTheAddMenusNewItem()
        {
            List<CatalogLeaf> leaves = PackageLeaves();
            string json = Items(leaves.Select(l => "{'Feedback': '" + PresetJsonKeys.PathOf(l) + "'}").ToArray());
            FeedbackPreset preset = Imported(json, "Leaves").Preset;
            Assert.That(preset.m_Items.Count, Is.EqualTo(leaves.Count));
            var made = ScriptableObject.CreateInstance<FeedbackPreset>();
            m_Made.Add(made);
            foreach (CatalogLeaf leaf in leaves)
                made.m_Items.Add(ItemFactory.Create(leaf));
            var a = new SerializedObject(preset);
            var b = new SerializedObject(made);
            var bad = new List<string>();
            for (int i = 0; i < leaves.Count; i++)
                bad.AddRange(AllDifferences(Slot(a, i), Slot(b, i)).Select(d => leaves[i].Path + " " + d));
            Assert.That(bad, Is.Empty);
            JsonNode back = JsonText.Parse(FeedbackPresetJson.Export(preset), out string error);
            Assert.That(error, Is.Null);
            JsonNode items = back.Members.Single(m => m.Key == "Items").Value;
            Assert.That(items.Items.Where(n => n.Members.Count != 1).Select(n => n.Members[0].Value.Text), Is.Empty, "exported as the path alone");
        }

        // ---- T3: the keys

        [Test]
        public void PJ03_TheKeys()
        {
            var bad = new List<string>();
            var preset = ScriptableObject.CreateInstance<FeedbackPreset>();
            m_Made.Add(preset);
            List<CatalogLeaf> leaves = PackageLeaves();
            foreach (CatalogLeaf leaf in leaves)
                preset.m_Items.Add(ItemFactory.Create(leaf));
            var so = new SerializedObject(preset);
            for (int i = 0; i < leaves.Count; i++)
                Keys(Slot(so, i), leaves[i].Path, true, bad);
            Assert.That(bad, Is.Empty, "a key twice in one place, loosely, or a field named Feedback");

            var scale = (ScaleItem)ItemFactory.Create(leaves.First(l => l.Path == "Transform/Scale/Punch"));
            preset.m_Items.Add(scale);
            preset.m_Items.Add(ItemFactory.Create(leaves.First(l => l.Path == "Camera/Shake/Shake")));
            so.Update();
            SerializedProperty s = Slot(so, leaves.Count);
            Assert.That(Names(s), Is.EqualTo(new[] { "Active", "Label", "Timing", "Conditions", "Play Direction", "Random", "Intensity", "Category", "Target", "Motion", "Direct Write" }));
            Assert.That(Names(s.FindPropertyRelative("m_Timing")), Is.EqualTo(new[] { "Rule", "Delay", "Duration", "Infinite", "Clock", "Repeat Count", "Repeat Forever", "Repeat Gap", "Background" }));
            Assert.That(Names(s.FindPropertyRelative("m_Motion.m_Params")), Is.EqualTo(new[] { "Amplitude", "Vibrato", "Decay" }));
            Assert.That(Names(Slot(so, leaves.Count + 1).FindPropertyRelative("m_Motion.m_Params")), Is.EqualTo(new[] { "Amplitude", "Frequency", "Noise", "Falloff", "Fade In", "Fade Ease" }));

            // a motion's keys are its parameter table's names in the documentation, in order
            foreach (KeyValuePair<MotionKind, FeedbackMotion> m in DocSourcesMotions())
            {
                var holder = new PositionItem { m_Motion = m.Value };
                preset.m_Items.Add(holder);
                so.Update();
                List<string> fields = Docs.DocSources.ParamFields(m.Value.GetType().GetField("m_Params", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).FieldType).Select(f => ObjectNames.NicifyVariableName(f.Name)).ToList();
                Assert.That(Names(Slot(so, preset.m_Items.Count - 1).FindPropertyRelative("m_Motion.m_Params")), Is.EqualTo(fields), m.Key.ToString());
            }
        }

        static IEnumerable<KeyValuePair<MotionKind, FeedbackMotion>> DocSourcesMotions()
        {
            foreach (Type t in typeof(FeedbackMotion).Assembly.GetTypes().Where(t => typeof(FeedbackMotion).IsAssignableFrom(t) && !t.IsAbstract))
            {
                var m = (FeedbackMotion)Activator.CreateInstance(t, true);
                yield return new KeyValuePair<MotionKind, FeedbackMotion>(m.Kind, m);
            }
        }

        static string[] Names(SerializedProperty p) => PresetJsonKeys.Children(p).Select(c => PresetJsonKeys.Key(c.name)).ToArray();

        static void Keys(SerializedProperty node, string where, bool root, List<string> bad)
        {
            List<SerializedProperty> children = PresetJsonKeys.Children(node);
            List<string> keys = children.Select(c => PresetJsonKeys.Key(c.name)).ToList();
            foreach (var g in keys.GroupBy(PresetJsonKeys.Loose).Where(g => g.Count() > 1))
                bad.Add(where + ": " + string.Join(" · ", g));
            if (root && keys.Any(k => PresetJsonKeys.Loose(k) == "feedback"))
                bad.Add(where + ": a field named Feedback");
            foreach (SerializedProperty c in children)
            {
                if (c.propertyType == SerializedPropertyType.ManagedReference && c.FindPropertyRelative("m_Params") is SerializedProperty prm)
                    Keys(prm, where + ".Motion", false, bad);
                else if (c.propertyType == SerializedPropertyType.Generic && !c.isArray)
                    Keys(c, where + "." + PresetJsonKeys.Key(c.name), false, bad);
            }
        }

        // ---- T4: the value forms

        static CatalogLeaf LeafOf(ValueKind kind, MotionKind motion)
            => PackageLeaves().First(l => l.Motion == (int)motion && typeof(TargetItem).IsAssignableFrom(l.Type) && ((TargetItem)Activator.CreateInstance(l.Type, true)).Traits.ValueKind == kind);

        static T Item<T>(FeedbackPreset p, int i) where T : FeedbackItem => (T)p.m_Items[i];

        [Test]
        public void PJ04_TheValueForms()
        {
            var go = new GameObject("Spawned");
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, Dir + "/Spawned.prefab");
            Object.DestroyImmediate(go);
            string f1 = PresetJsonKeys.PathOf(LeafOf(ValueKind.Float, MotionKind.Punch));
            string f2 = PresetJsonKeys.PathOf(LeafOf(ValueKind.Vector2, MotionKind.Punch));
            string fb = PresetJsonKeys.PathOf(LeafOf(ValueKind.Bool, MotionKind.Set));
            FeedbackPreset p = Imported(Items(
                "{'Feedback': '" + f1 + "', 'Motion': {'Amplitude': 5}}",
                "{'Feedback': '" + f2 + "', 'Motion': {'Amplitude': [2, 3]}}",
                "{'Feedback': 'Transform/Scale/Punch', 'Motion': {'Amplitude': [0.3, 0.4, 0.5]}}",
                "{'Feedback': 'Renderer/Material Color/Flash', 'Motion': {'Target': '#FF000080', 'Ease': 'Quad Out'}}",
                "{'Feedback': 'Renderer/Material Color/Flash', 'Motion': {'Target': [0, 1, 0], 'Ease': {'Type': 'BackOut', 'P1': 2.5}}}",
                "{'Feedback': '" + fb + "', 'Motion': {'Value': true}}",
                "{'Feedback': 'Transform/Position/Tween', 'Play Direction': 'opposite', 'Timing': {'clock': 'Unscaled', 'Delay': 0.5}, 'Motion': {'Ease': {'Type': 'Custom', 'Curve': [[0, 0], [1, 1]]}}}",
                "{'Feedback': 'Physics/Explosion/Set', 'Layers': ['Default']}",
                "{'Feedback': 'GameObject/Spawn/Set', 'Prefab': 'Assets/PresetJsonTests/Spawned.prefab'}",
                "{'Feedback': 'TMP/Count To/Tween', 'From': 12.5}",
                "{'Feedback': '" + f1 + "', 'Motion': {'Amplitude': 'NaN'}}"), "Forms").Preset;
            Assert.That(((PunchMotion)Item<TargetItem>(p, 0).m_Motion).m_Params.m_Amplitude.x, Is.EqualTo(5f));
            Vector4 start = ((PunchMotion)((TargetItem)ItemFactory.Create(LeafOf(ValueKind.Vector2, MotionKind.Punch))).m_Motion).m_Params.m_Amplitude;
            Assert.That(((PunchMotion)Item<TargetItem>(p, 1).m_Motion).m_Params.m_Amplitude, Is.EqualTo(new Vector4(2f, 3f, start.z, start.w)), "the components the kind does not read stay");
            float scaleW = ((PunchMotion)((TargetItem)ItemFactory.Create(PackageLeaves().First(l => l.Path == "Transform/Scale/Punch"))).m_Motion).m_Params.m_Amplitude.w;
            Assert.That(((PunchMotion)Item<TargetItem>(p, 2).m_Motion).m_Params.m_Amplitude, Is.EqualTo(new Vector4(0.3f, 0.4f, 0.5f, scaleW)));
            FlashParams hex = ((FlashMotion)Item<TargetItem>(p, 3).m_Motion).m_Params;
            Assert.That(hex.m_Target.x, Is.EqualTo(1f));
            Assert.That(hex.m_Target.w, Is.EqualTo(128f / 255f).Within(1e-6f));
            Assert.That(hex.m_Ease.m_Type, Is.EqualTo(EaseType.QuadOut));
            FlashParams rgb = ((FlashMotion)Item<TargetItem>(p, 4).m_Motion).m_Params;
            Assert.That(rgb.m_Target, Is.EqualTo(new Vector4(0f, 1f, 0f, 1f)), "a color of three is opaque");
            Assert.That(rgb.m_Ease.m_Type, Is.EqualTo(EaseType.BackOut));
            Assert.That(rgb.m_Ease.m_P1, Is.EqualTo(2.5f));
            Assert.That(((SetMotion)Item<TargetItem>(p, 5).m_Motion).m_Params.m_Value.x, Is.EqualTo(1f));
            var tween = Item<PositionItem>(p, 6);
            Assert.That(tween.m_PlayDirection, Is.EqualTo(ItemPlayDirection.Opposite));
            Assert.That(tween.m_Timing.m_Clock, Is.EqualTo(ItemClock.Unscaled));
            Assert.That(tween.m_Timing.m_Delay, Is.EqualTo(0.5f));
            Assert.That(((TweenMotion)tween.m_Motion).m_Params.m_Ease.m_Curve.length, Is.EqualTo(2));
            Assert.That(Item<RigidbodyExplosionItem>(p, 7).m_Layers.value, Is.EqualTo(1));
            Assert.That(Item<SpawnItem>(p, 8).m_Prefab, Is.EqualTo(prefab));
            Assert.That(new SerializedObject(p).FindProperty("m_Items.Array.data[9].m_From").doubleValue, Is.EqualTo(12.5));
            Assert.That(float.IsNaN(((PunchMotion)Item<TargetItem>(p, 10).m_Motion).m_Params.m_Amplitude.x), Is.True);

            string json = FeedbackPresetJson.Export(p);
            StringAssert.Contains("\"Amplitude\": \"NaN\"", json);
            StringAssert.Contains("\"Ease\": \"QuadOut\"", json, "an ease with its own parameters is its name");
            StringAssert.Contains("\"Layers\": [\"Default\"]", json);
            StringAssert.Contains("\"Prefab\": \"Assets/PresetJsonTests/Spawned.prefab\"", json);
            StringAssert.Contains("\"Play Direction\": \"Opposite\"", json);
        }

        // ---- T5: what is refused, all of it at once, and nothing written

        static FeedbackPresetJsonResult Refused(string json, string name)
        {
            FeedbackPresetJsonResult r = Import(json, name);
            Assert.That(r.Succeeded, Is.False, r.ToString());
            Assert.That(r.Preset, Is.Null);
            Assert.That(File.Exists(Dir + "/" + name + ".asset"), Is.False, "nothing written");
            return r;
        }

        static void HasError(FeedbackPresetJsonResult r, string where, string text)
            => Assert.That(r.Errors.Any(e => e.StartsWith(where, StringComparison.Ordinal) && e.Contains(text)), Is.True, "no error at " + where + " with \"" + text + "\" in:\n" + r);

        [Test]
        public void PJ05_RefusedFieldsAndValues()
        {
            FeedbackPresetJsonResult r = Refused(Items(
                "{'Feedback': 'Camera/Shake/Shake', 'Motion': {'Fade': 0.5}}",
                "{'Feedback': 'Camera/Shake/Shake', 'Motion': {'Fade In': 2}}",
                "{'Feedback': 'Transform/Scale/Punch', 'Motion': {'Decay': 0}}",
                "{'Feedback': 'Transform/Scale/Punch', 'Timing': {'Repeat Count': 1.5}}",
                "{'Feedback': 'Transform/Scale/Punch', 'Motion': {'Amplitude': [1, 2]}}",
                "{'Feedback': 'Transform/Scale/Punchh'}",
                "{'Feedback': 'Physics/Explosion/Set', 'Layers': ['No Such Layer']}",
                "{'Feedback': 'Flow/Unity Event', 'Event': {}}",
                "{'Feedback': 'Transform/Scale/Punch', 'Play Direction': 'Sideways'}",
                "{'Feedback': 'Audio/Play Clip/Set', 'Clip': 'Packages/com.xpturn.feedback/Presets/Hit Light.asset'}"), "Refused");
            HasError(r, "Items[0].Motion.Fade", "did you mean \"Fade In\"?");
            HasError(r, "Items[1].Motion.Fade In", "outside 0 – 1");
            HasError(r, "Items[2].Motion.Decay", "below the least value 0.01");
            HasError(r, "Items[3].Timing.Repeat Count", "a whole number was expected");
            HasError(r, "Items[4].Motion.Amplitude", "an array of 3 numbers was expected");
            HasError(r, "Items[5].Feedback", "did you mean \"Transform/Scale/Punch\"?");
            HasError(r, "Items[6].Layers[0]", "no layer named \"No Such Layer\"");
            HasError(r, "Items[7].Event", "UnityEvent");
            HasError(r, "Items[8].Play Direction", "not one of");
            HasError(r, "Items[9].Clip", "no AudioClip at");
            Assert.That(r.Errors.Count, Is.EqualTo(10), "each error once, all of them\n" + r);
            Assert.That(r.Errors.All(e => e.Contains("(line ")), Is.True, "each with its line and column");
        }

        [Test]
        public void PJ05a_StateHiddenFieldsAreJudgedOnTheFinalState()
        {
            // the Stop Mode is read by a Stop only — whatever the keys' order
            FeedbackPresetJsonResult r = Refused(Items(
                "{'Feedback': 'Particles/Control/Set', 'Stop Mode': 'Stop Emitting And Clear', 'Action': 'Play'}",
                "{'Feedback': 'Particles/Control/Set', 'Action': 'Play', 'Stop Mode': 'StopEmittingAndClear'}",
                "{'Feedback': 'Transform/Scale/Punch', 'Timing': {'Infinite': false}}",
                "{'Feedback': 'Transform/Scale/Punch', 'Target': {'Mode': 'Self', 'Path': 'Arm'}}",
                "{'Feedback': 'Transform/Scale/Punch', 'Target': {'Object': 'Assets/PresetJsonTests/X.prefab'}}",
                "{'Feedback': 'Audio/Listener Volume/Punch', 'Target': {'Mode': 'Self'}}"), "Hidden");
            string notUsed = string.Format(PresetJsonImport.NotUsedText, "");
            HasError(r, "Items[0].Stop Mode", notUsed.Substring(0, 12));
            HasError(r, "Items[1].Stop Mode", notUsed.Substring(0, 12));
            HasError(r, "Items[2].Timing.Infinite", notUsed.Substring(0, 12));
            HasError(r, "Items[3].Target.Path", "Mode Self does not use Path");
            HasError(r, "Items[4].Target.Object", "no asset at");
            HasError(r, "Items[5].Target", notUsed.Substring(0, 12));

            // the same fields where the state reads them, the header's Active and a component's index
            FeedbackPresetJsonResult ok = Imported(Items(
                "{'Feedback': 'Particles/Control/Set', 'Stop Mode': 'stop emitting and clear', 'Action': 'Stop'}",
                "{'Feedback': 'Transform/Scale/Punch', 'Active': false, 'target': {'mode': 'Child', 'path': 'Arm'}, 'Motion': {'vibrato': 7}}",
                "{'Feedback': 'GameObject/Component Enabled/Set', 'Component Type': 'UnityEngine.Light', 'Component Index': 1}",
                "{'Feedback': 'Transform/Scale/Punch', 'Timing': {'Infinite': true}}",
                "{'Feedback': 'Transform/Scale/Shake', 'Timing': {'Infinite': true}}"), "Shown");
            FeedbackPreset p = ok.Preset;
            Assert.That(Item<ParticleControlItem>(p, 0).m_StopMode, Is.EqualTo(ParticleStopMode.StopEmittingAndClear));
            Assert.That(p.m_Items[1].m_Active, Is.False);
            Assert.That(Item<ScaleItem>(p, 1).m_Target.m_Mode, Is.EqualTo(TargetRefMode.Child));
            Assert.That(Item<ScaleItem>(p, 1).m_Target.m_Path, Is.EqualTo("Arm"));
            Assert.That(((PunchMotion)Item<ScaleItem>(p, 1).m_Motion).m_Params.m_Vibrato, Is.EqualTo(7f), "a key matched loosely");
            Assert.That(Item<ComponentEnabledItem>(p, 2).m_ComponentIndex, Is.EqualTo(1));
            Assert.That(ok.Warnings.Count(w => w.Contains(PresetJsonImport.InfiniteText)), Is.EqualTo(1), "Infinite on a Punch is a warning, on a Shake none\n" + ok);
        }

        [Test]
        public void PJ05b_TheDocumentsShape()
        {
            HasError(Refused(J("{'Format': 1, 'Items': ["), "Broken"), "", "line 1, column 25");
            HasError(Refused(J("{'Format': 2, 'Items': []}"), "Newer"), "Format", "newer version");
            HasError(Refused(J("{'Items': []}"), "NoFormat"), "Format", "missing");
            HasError(Refused(J("{'Format': 1}"), "NoItems"), "Items", "missing");
            HasError(Refused(J("{'Format': 1, 'Items': [], 'Itemz': 1}"), "Unknown"), "Itemz", "did you mean \"Items\"?");
            HasError(Refused(J("{'Format': 1, 'Items': [{'Label': 'x'}]}"), "NoPath"), "Items[0]", "Add menu path");
            // one bad item keeps the good one from being written
            Refused(Items("{'Feedback': 'Transform/Scale/Punch'}", "{'Feedback': 'Transform/Scale/Punch', 'Nope': 1}"), "Atomic");
        }

        // ---- T5b: a warning is not an error

        [Test]
        public void PJ05c_WarningsAreNotErrors()
        {
            List<CatalogLeaf> dimmed = FeedbackCatalog.Build(new[] { (typeof(ScaleItem), false) });
            FeedbackPresetJsonResult r = PresetJsonImport.Import(Items("{'Feedback': 'Transform/Scale/Punch'}"), Dir + "/Dimmed.asset", dimmed);
            Assert.That(r.Succeeded, Is.True, r.ToString());
            Assert.That(r.Warnings.Single(), Does.Contain(PresetJsonImport.NotRegisteredText));
            FeedbackPresetJsonResult b = Imported(Items("{'Feedback': 'Probe/Editor Only'}", "{'Feedback': 'Probe/Editor Only (not in builds)'}"), "EditorOnly");
            Assert.That(b.Warnings.Count(w => w.Contains(PresetJsonImport.NotInBuildsText)), Is.EqualTo(2), b.ToString());
            Assert.That(b.Preset.m_Items.All(i => i is EditorOnlyProbe), Is.True);
        }

        // ---- T6: an overwrite keeps the preset and its links; one undo brings the list back; a preset with a missing type is
        // not written

        [Test]
        public void PJ06_AnOverwriteKeepsTheLinks()
        {
            FeedbackPreset preset = Imported(Items("{'Feedback': 'Transform/Scale/Punch', 'Label': 'first'}"), "Linked").Preset;
            string guid = AssetDatabase.AssetPathToGUID(Dir + "/Linked.asset");
            var go = new GameObject("PJ06");
            m_Made.Add(go);
            FeedbackPlayer linked = go.AddComponent<FeedbackPlayer>();
            linked.m_Preset = preset;
            FeedbackPlayer variants = go.AddComponent<FeedbackPlayer>();
            variants.m_Variants.Add(preset);
            Undo.ClearAll();
            FeedbackPresetJsonResult r = Imported(J("{'Format': 1, 'Alias': 'spark', 'Items': [{'Feedback': 'Transform/Position/Shake', 'Label': 'second'}, {'Feedback': 'Time/Hit Stop'}]}"), "Linked");
            Assert.That(r.Preset, Is.SameAs(preset), "the same preset");
            Assert.That(AssetDatabase.AssetPathToGUID(Dir + "/Linked.asset"), Is.EqualTo(guid));
            Assert.That(linked.m_Preset, Is.SameAs(preset));
            Assert.That(variants.m_Variants.Single(), Is.SameAs(preset));
            Assert.That(preset.m_Items.Select(i => i.m_Label), Is.EqualTo(new[] { "second", "" }));
            Assert.That(preset.Alias, Is.EqualTo("spark"));
            Undo.PerformUndo();
            Assert.That(preset.m_Items.Select(i => i.m_Label), Is.EqualTo(new[] { "first" }), "one undo step");
            Assert.That(preset.Alias, Is.EqualTo(""));

            // a preset whose item type is missing
            string text = File.ReadAllText(Path.GetFullPath(PackagePresets + "/Hit Light.asset")).Replace("class: ScaleItem,", "class: NoSuchItemType,");
            File.WriteAllText(Dir + "/Missing.asset", text);
            AssetDatabase.ImportAsset(Dir + "/Missing.asset");
            var missing = AssetDatabase.LoadAssetAtPath<FeedbackPreset>(Dir + "/Missing.asset");
            Assert.That(SerializationUtility.HasManagedReferencesWithMissingTypes(missing), Is.True, "the fixture");
            byte[] before = File.ReadAllBytes(Dir + "/Missing.asset");
            HasError(Import(Items("{'Feedback': 'Transform/Scale/Punch'}"), "Missing"), "", "types are missing");
            Assert.That(File.ReadAllBytes(Dir + "/Missing.asset"), Is.EqualTo(before), "not written");
            Assert.Throws<InvalidOperationException>(() => FeedbackPresetJson.Export(missing));
        }

        // ---- T7: paths that are refused

        [Test]
        public void PJ07_RefusedPaths()
        {
            string json = Items("{'Feedback': 'Transform/Scale/Punch'}");
            var channel = ScriptableObject.CreateInstance<FeedbackChannel>();
            AssetDatabase.CreateAsset(channel, Dir + "/Channel.asset");
            Assert.That(FeedbackPresetJson.Import(json, PackagePresets + "/Hit Light.asset").Errors.Single(), Does.Contain("package's own presets"));
            Assert.That(FeedbackPresetJson.Import(json, Dir + "/X.prefab").Errors.Single(), Does.Contain("must end in .asset"));
            Assert.That(FeedbackPresetJson.Import(json, "Somewhere/X.asset").Errors.Single(), Does.Contain("under Assets/ or Packages/"));
            Assert.That(FeedbackPresetJson.Import(json, "Packages/com.unity.timeline/X.asset").Errors.Single(), Does.Contain("read-only"), "a registry package");
            Assert.That(FeedbackPresetJson.Import(json, Dir + "/No Folder/X.asset").Errors.Single(), Does.Contain("no folder").And.Contain(Dir + "/No Folder/X.asset"));
            Assert.That(FeedbackPresetJson.Import(json, Dir + "/Channel.asset").Errors.Single(), Does.Contain("not a Feedback Preset"));
            Assert.That(FeedbackPresetJson.Import(json, "").Errors.Single(), Does.Contain("no asset path"));
            Assert.That(FeedbackPresetJson.Import(json, null).Errors.Single(), Does.Contain("no asset path"));
            Assert.That(FeedbackPresetJson.Import(null, Dir + "/X.asset").Succeeded, Is.False);
            Assert.That(AssetDatabase.LoadAssetAtPath<ScriptableObject>(Dir + "/Channel.asset"), Is.SameAs(channel));
        }

        // ---- T8: the findings

        [Test]
        public void PJ08_TheFindings()
        {
            FeedbackPresetJsonResult r = Imported(Items(
                "{'Feedback': 'Transform/Scale/Punch'}",
                "{'Feedback': 'Flow/Hold', 'Timing': {'Clock': 'Scaled'}}",
                "{'Feedback': 'Flow/Hold', 'Timing': {'Clock': 'Unscaled'}}"), "Findings");
            FeedbackFinding f = r.Findings.Single(x => x.RuleId == "FB-C04");
            Assert.That(f.Item, Is.EqualTo(2));
            Assert.That(f.Feedback, Is.EqualTo("Flow/Hold"));
            Assert.That(f.Severity, Is.EqualTo(FeedbackFindingSeverity.Warning));
            Assert.That(f.Variant, Is.Null);
            Assert.That(f.ToString(), Does.StartWith("warning [FB-C04] Items[2] (Flow/Hold): Consecutive Holds"));
            Assert.That(FeedbackValidation.Validate(r.Preset).Select(x => x.ToString()), Is.EqualTo(r.Findings.Select(x => x.ToString())));
            Assert.That(r.Findings.Select(x => x.RuleId + "/" + x.Item + "/" + x.Message), Is.EqualTo(FeedbackValidator.Run(r.Preset).Select(x => x.Id + "/" + x.Item + "/" + x.Message)));

            // a player's — its own list and a Variant's
            var go = new GameObject("PJ08");
            m_Made.Add(go);
            FeedbackPlayer player = go.AddComponent<FeedbackPlayer>();
            player.m_Items.Add(new PositionItem());
            List<RuleResult> run = FeedbackValidator.Run(player);
            IReadOnlyList<FeedbackFinding> found = FeedbackValidation.Validate(player);
            Assert.That(found.Select(x => x.RuleId + "/" + x.Item + "/" + x.Message), Is.EqualTo(run.Select(x => x.Id + "/" + x.Item + "/" + x.Message)));
            Assert.That(found.Any(x => x.RuleId == "FB-B06" && x.Item == 0 && x.Feedback == ""), Is.True, "a motionless item has no Add menu path");
            Assert.That(FeedbackValidation.Validate(null), Is.Empty);
            Assert.That(FeedbackValidation.Validate(go), Is.Empty, "not a preset or a component");
        }

        // ---- T9: a user's feedback

        [Test]
        public void PJ09_AUsersFeedback()
        {
            var channel = ScriptableObject.CreateInstance<FeedbackChannel>();
            AssetDatabase.CreateAsset(channel, Dir + "/Channel.asset");
            FeedbackPreset p = Imported(Items(
                "{'Feedback': 'Probe/Field Kinds', 'Gain': 0.5, 'Count': 3, 'Event': 'hit', 'Offset': [1, 2, 3], 'Tint': '#336699', 'Ref': {'A': 1, 'B': 2, 'Path': 'x/y'}, 'Asset': 'Assets/PresetJsonTests/Channel.asset', 'Mask': ['Default'], 'Curve': [[0, 1], [1, 0]], 'Kind': 'Motion'}",
                "{'Feedback': 'Probe/Twin (ProbeTwinB)'}"), "User").Preset;
            var k = (ProbeFieldKinds)p.m_Items[0];
            Assert.That(k.m_Gain, Is.EqualTo(0.5f));
            Assert.That(k.m_Count, Is.EqualTo(3));
            Assert.That(k.m_Event, Is.EqualTo("hit"));
            Assert.That(k.m_Offset, Is.EqualTo(new Vector3(1f, 2f, 3f)));
            Assert.That(k.m_Ref.m_Path, Is.EqualTo("x/y"));
            Assert.That(k.m_Asset, Is.SameAs(channel));
            Assert.That(k.m_Mask.value, Is.EqualTo(1));
            Assert.That(k.m_Curve.keys.Select(x => x.value), Is.EqualTo(new[] { 1f, 0f }));
            Assert.That(k.m_Kind, Is.EqualTo(FeedbackCategory.Motion));
            Assert.That(p.m_Items[1], Is.InstanceOf<ProbeTwinB>());
            string json = FeedbackPresetJson.Export(p);
            StringAssert.Contains("\"Feedback\": \"Probe/Twin (ProbeTwinB)\"", json);
            FeedbackPreset back = Imported(json, "UserBack").Preset;
            var a = new SerializedObject(p);
            var b = new SerializedObject(back);
            Assert.That(Differences(Slot(a, 0), p.m_Items[0], Slot(b, 0)), Is.Empty);
        }

        // ---- a user's feedback with lists: of an enum, of numbers in a range, of assets, of a class

        [Test]
        public void PJ09b_AUsersLists()
        {
            var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            AssetDatabase.CreateAsset(material, Dir + "/Material.mat");
            FeedbackPreset p = Imported(Items("{'Feedback': 'Probe/List Kinds', 'Kinds': ['PostFX', 'Motion'], 'Levels': [0.25], 'Materials': ['Assets/PresetJsonTests/Material.mat'], 'Entries': [{}, {'Weight': 0.5}]}"), "Lists").Preset;
            var k = (ProbeListKinds)p.m_Items[0];
            Assert.That(k.m_Kinds, Is.EqualTo(new[] { FeedbackCategory.PostFX, FeedbackCategory.Motion }));
            Assert.That(k.m_Levels, Is.EqualTo(new[] { 0.25f }));
            Assert.That(k.m_Materials, Is.EqualTo(new[] { material }), "an asset element by its element's type");
            Assert.That(k.m_Entries.Select(e => e.m_Weight), Is.EqualTo(new[] { 1f, 0.5f }), "an entry starts as a new entry; a written key wins");
            Assert.That(k.m_Entries.Select(e => e.m_On), Is.EqualTo(new[] { true, true }), "an entry starts as a new entry");
            string json = FeedbackPresetJson.Export(p);
            StringAssert.Contains("\"PostFX\"", json, "an enum element by its C# name");
            FeedbackPreset back = Imported(json, "ListsBack").Preset;
            Assert.That(Differences(Slot(new SerializedObject(p), 0), p.m_Items[0], Slot(new SerializedObject(back), 0)), Is.Empty);
            FeedbackPresetJsonResult range = Import(Items("{'Feedback': 'Probe/List Kinds', 'Levels': [1.5]}"), "ListRange");
            Assert.That(range.Succeeded, Is.False, "a list's [Range] holds for its elements");
            Assert.That(range.Errors, Has.Count.EqualTo(1).And.Some.Contains("Levels[0]"), range.ToString());
        }

        // ---- T10: the menus

        [Test]
        public void PJ10_TheMenus()
        {
            File.WriteAllText(Dir + "/Good.json", Items("{'Feedback': 'Transform/Scale/Punch', 'Label': 'menu'}"));
            File.WriteAllText(Dir + "/Bad.json", Items("{'Feedback': 'Transform/Scale/Punch', 'Nope': 1}"));
            AssetDatabase.ImportAsset(Dir + "/Good.json");
            AssetDatabase.ImportAsset(Dir + "/Bad.json");
            Selection.objects = new Object[] { AssetDatabase.LoadMainAssetAtPath(Dir + "/Good.json"), AssetDatabase.LoadMainAssetAtPath(Dir + "/Bad.json"), AssetDatabase.LoadMainAssetAtPath(Dir) };
            Assert.That(PresetJsonMenus.Chosen(), Is.EquivalentTo(new[] { Dir + "/Good.json", Dir + "/Bad.json" }));
            Assert.That(PresetJsonMenus.ImportFile(Dir + "/Good.json").Succeeded, Is.True);
            Assert.That(PresetJsonMenus.ImportFile(Dir + "/Bad.json").Succeeded, Is.False);
            var good = AssetDatabase.LoadAssetAtPath<FeedbackPreset>(Dir + "/Good.asset");
            Assert.That(good.m_Items.Single().m_Label, Is.EqualTo("menu"));
            Assert.That(File.Exists(Dir + "/Bad.asset"), Is.False);

            File.Delete(Dir + "/Good.json");
            AssetDatabase.Refresh();
            Assert.That(PresetJsonMenus.ExportFile(good), Is.EqualTo(Dir + "/Good.json"));
            Assert.That(File.ReadAllText(Dir + "/Good.json"), Is.EqualTo(FeedbackPresetJson.Export(good)));

            // a package's preset — to a new file in Assets/
            var hit = AssetDatabase.LoadAssetAtPath<FeedbackPreset>(PackagePresets + "/Hit Light.asset");
            string path = PresetJsonMenus.ExportFile(hit);
            try
            {
                Assert.That(path, Does.StartWith("Assets/Hit Light"));
                Assert.That(File.ReadAllText(path), Is.EqualTo(FeedbackPresetJson.Export(hit)));
            }
            finally
            {
                AssetDatabase.DeleteAsset(path);
            }
            Selection.objects = new Object[0];
        }

        // ---- T11: the same text every time, in any culture

        [Test]
        public void PJ11_ExportIsDeterministic()
        {
            var hit = AssetDatabase.LoadAssetAtPath<FeedbackPreset>(PackagePresets + "/Hit Heavy.asset");
            string first = FeedbackPresetJson.Export(hit);
            Assert.That(FeedbackPresetJson.Export(hit), Is.EqualTo(first));
            CultureInfo culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                Assert.That(FeedbackPresetJson.Export(hit), Is.EqualTo(first), "the invariant culture");
                FeedbackPreset p = Imported(Items("{'Feedback': 'Transform/Scale/Punch', 'Timing': {'Duration': 0.25, 'Delay': 0.125}, 'Label': 'a'}"), "Order").Preset;
                string json = FeedbackPresetJson.Export(p);
                Assert.That(json, Does.EndWith("}\n").And.Not.EndWith("\n\n"));
                Assert.That(json.IndexOf("\"Label\"", StringComparison.Ordinal), Is.LessThan(json.IndexOf("\"Timing\"", StringComparison.Ordinal)), "the saved order");
                Assert.That(json.IndexOf("\"Delay\": 0.125", StringComparison.Ordinal), Is.LessThan(json.IndexOf("\"Duration\": 0.25", StringComparison.Ordinal)), "the saved order, the numbers invariant");
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        // ---- the documentation's JSON builds as it is, without a warning

        [Test]
        public void PJ13_TheDocumentationsJsonBuilds()
        {
            string[] files =
            {
                Path.Combine(Docs.DocRegions.PackageRoot, "Documentation~", "PresetJson.md"),
                Path.Combine(Docs.DocRegions.PackageRoot, "Skills~", "skills", "xpturn-feedback", "references", "authoring-json.md"),
            };
            int blocks = 0;
            foreach (string file in files)
            {
                string text = File.ReadAllText(file).Replace("\r\n", "\n");
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, "^```json\n(?<json>.*?)^```$", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.Multiline))
                {
                    blocks++;
                    FeedbackPresetJsonResult r = Import(m.Groups["json"].Value, "Doc" + blocks);
                    Assert.That(r.Succeeded, Is.True, Path.GetFileName(file) + " block " + blocks + "\n" + r);
                    Assert.That(r.Warnings, Is.Empty, Path.GetFileName(file) + " block " + blocks);
                }
            }
            Assert.That(blocks, Is.EqualTo(2), "the JSON blocks read");
        }

        // ---- the lists: of assets by their element's type, of entries that start as new entries

        static List<Sprite> Frames(FeedbackItem item) => (List<Sprite>)item.GetType().GetField("m_Frames", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(item);

        [Test]
        public void PJ14_ListsOfAssetsImport()
        {
            Sprite a = NewSprite("A"), b = NewSprite("B");
            FeedbackPlayer player = NewPrefabPlayer("Player");
            FeedbackPreset ui = Imported(Items("{'Feedback': 'UI/Image Sprite Sheet/Tween', 'Frames': ['Assets/PresetJsonTests/A.png', 'Assets/PresetJsonTests/B.png#B']}"), "UIFrames").Preset;
            Assert.That(Frames(ui.m_Items[0]), Is.EqualTo(new[] { a, b }), "a sprite by its texture's path, or with #name");
            FeedbackPreset sprite = Imported(Items("{'Feedback': 'Renderer/Sprite Sheet/Tween', 'Frames': ['Assets/PresetJsonTests/A.png']}"), "Frames").Preset;
            Assert.That(Frames(sprite.m_Items[0]), Is.EqualTo(new[] { a }));
            FeedbackPresetJsonResult control = Imported(Items("{'Feedback': 'Flow/Player Control', 'Players': ['Assets/PresetJsonTests/Player.prefab']}"), "Players");
            Assert.That(((PlayerControlItem)control.Preset.m_Items[0]).m_Players, Is.EqualTo(new[] { player }));
            Assert.That(control.Findings.Where(f => f.Severity == FeedbackFindingSeverity.Error).Select(f => f.RuleId), Is.EqualTo(new[] { "FB-O08" }), "a player in a preset, as the inspector takes it");
        }

        [Test]
        public void PJ14a_ListsOfAssetsRoundTrip()
        {
            Sprite a = NewSprite("A"), b = NewSprite("B");
            FeedbackPlayer player = NewPrefabPlayer("Player");
            var preset = ScriptableObject.CreateInstance<FeedbackPreset>();
            FeedbackItem ui = ItemFactory.Create(PackageLeaves().First(l => l.Path == "UI/Image Sprite Sheet/Tween"));
            Frames(ui).AddRange(new[] { a, b });
            preset.m_Items.Add(ui);
            var control = (PlayerControlItem)ItemFactory.Create(PackageLeaves().First(l => l.Path == "Flow/Player Control"));
            control.m_Players.Add(player);
            preset.m_Items.Add(control);
            AssetDatabase.CreateAsset(preset, Dir + "/Held.asset");
            string json = FeedbackPresetJson.Export(preset);
            StringAssert.Contains("\"Frames\": [\"Assets/PresetJsonTests/A.png\", \"Assets/PresetJsonTests/B.png\"]", json, "the first sprite of a texture by the texture's path");
            StringAssert.Contains("\"Players\": [\"Assets/PresetJsonTests/Player.prefab\"]", json);
            FeedbackPreset back = Imported(json, "HeldBack").Preset;
            Assert.That(Frames(back.m_Items[0]), Is.EqualTo(new[] { a, b }));
            Assert.That(((PlayerControlItem)back.m_Items[1]).m_Players, Is.EqualTo(new[] { player }));
        }

        [Test]
        public void PJ15_ListEntriesStartAsNewEntries()
        {
            FeedbackPreset p = Imported(Items(
                "{'Feedback': 'Flow/Player Chain', 'Entries': [{}, {'Active': false}]}",
                "{'Feedback': 'Flow/Random Player', 'Entries': [{'Weight': 2}, {}]}",
                "{'Feedback': 'Flow/Random Unity Event', 'Entries': [{}]}"), "Entries").Preset;
            var chain = (PlayerChainItem)p.m_Items[0];
            Assert.That(chain.m_Entries.Select(e => e.m_Active), Is.EqualTo(new[] { true, false }), "a new entry is active; a written key wins");
            Assert.That(chain.m_Entries.Select(e => e.m_Wait), Is.EqualTo(new[] { true, true }), "a new entry waits");
            Assert.That(chain.m_Entries.Select(e => e.m_Delay), Is.EqualTo(new[] { 0f, 0f }));
            Assert.That(((RandomPlayerItem)p.m_Items[1]).m_Entries.Select(e => e.m_Weight), Is.EqualTo(new[] { 2f, 1f }), "a new entry weighs 1; a written key wins");
            WeightedUnityEvent e0 = ((RandomUnityEventItem)p.m_Items[2]).m_Entries[0];
            Assert.That(e0.m_Weight, Is.EqualTo(1f));
            Assert.That(e0.m_Event, Is.Not.Null);
        }

        [Test]
        public void PJ16_TheKeyTablesNameTheElementType()
        {
            string table = Docs.DocSources.Kinds["json-keys"]("feedbacks", "");
            Assert.That(System.Text.RegularExpressions.Regex.IsMatch(table, @"\w`\d"), Is.False, "a generic type's name in the table");
            string[] frames = table.Split('\n').Where(l => l.Contains("`Frames`")).ToArray();
            Assert.That(frames, Has.Length.EqualTo(2).And.All.Contains("an array of an asset path (Sprite)"));
            Assert.That(table.Split('\n').Single(l => l.Contains("`Players`")), Does.Contain("an array of an asset path (FeedbackPlayer)"));
        }

        // ---- the value forms' edges: a # in an asset's path, a curve object without its keys, keys that differ only
        // in case and spaces, numbers beyond a float, an enum value with no name

        [Test]
        public void PJ17_AHashInAPath()
        {
            var go = new GameObject("Fx");
            go.AddComponent<FeedbackPlayer>();
            new GameObject("Inner").transform.SetParent(go.transform);
            go.transform.GetChild(0).gameObject.AddComponent<FeedbackPlayer>();
            new GameObject("In#ner").transform.SetParent(go.transform);
            go.transform.GetChild(1).gameObject.AddComponent<FeedbackPlayer>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, Dir + "/Fx #1.prefab");
            Object.DestroyImmediate(go);
            FeedbackPlayer[] players = { prefab.GetComponent<FeedbackPlayer>(), prefab.transform.GetChild(0).GetComponent<FeedbackPlayer>(), prefab.transform.GetChild(1).GetComponent<FeedbackPlayer>() };
            var preset = ScriptableObject.CreateInstance<FeedbackPreset>();
            foreach (FeedbackPlayer player in players)
            {
                var play = (PlayPlayerItem)ItemFactory.Create(PackageLeaves().First(l => l.Path == "Flow/Play Player"));
                play.m_Player = player;
                preset.m_Items.Add(play);
            }
            AssetDatabase.CreateAsset(preset, Dir + "/Held.asset");
            string json = FeedbackPresetJson.Export(preset);
            StringAssert.Contains("\"Player\": \"Assets/PresetJsonTests/Fx #1.prefab\"", json);
            StringAssert.Contains("\"Player\": \"Assets/PresetJsonTests/Fx #1.prefab#Inner\"", json);
            StringAssert.Contains("\"Player\": \"Assets/PresetJsonTests/Fx #1.prefab#In#ner\"", json);
            FeedbackPreset back = Imported(json, "HeldBack").Preset;
            Assert.That(back.m_Items.Select(i => ((PlayPlayerItem)i).m_Player), Is.EqualTo(players), "a # in the asset's path, and in the object's name");
        }

        [Test]
        public void PJ18_ACurveObjectWithoutKeysKeepsThem()
        {
            CatalogLeaf leaf = PackageLeaves().First(l => l.Path == "Transform/Scale/Curve");
            AnimationCurve made = ((CurveMotion)((TargetItem)ItemFactory.Create(leaf)).m_Motion).m_Params.m_Curve;
            FeedbackPreset p = Imported(Items("{'Feedback': 'Transform/Scale/Curve', 'Motion': {'Curve': {'Post Wrap Mode': 'Loop'}}}"), "Curve").Preset;
            AnimationCurve curve = ((CurveMotion)Item<TargetItem>(p, 0).m_Motion).m_Params.m_Curve;
            Assert.That(made.length, Is.GreaterThan(0));
            Assert.That(curve.keys.Select(k => k.time), Is.EqualTo(made.keys.Select(k => k.time)), "the Add menu's keys stay");
            Assert.That(curve.keys.Select(k => k.value), Is.EqualTo(made.keys.Select(k => k.value)));
            Assert.That(curve.postWrapMode, Is.EqualTo(WrapMode.Loop));
        }

        [Test]
        public void PJ19_LooselyTheSameKeysAreRefused()
        {
            FeedbackPresetJsonResult r = Refused(Items(
                "{'Feedback': 'Transform/Scale/Punch', 'Timing': {'Duration': 0.2, 'duration': 2}}",
                "{'Feedback': 'Transform/Scale/Punch', 'feed back': 'Transform/Scale/Shake'}",
                "{'Feedback': 'Transform/Scale/Tween', 'Motion': {'Ease': {'Type': 'QuadOut', 'type': 'BackOut'}}}"), "Twins");
            HasError(r, "Items[0].Timing.duration", "the same key as \"Duration\"");
            HasError(r, "Items[1].feed back", "the same key as \"Feedback\"");
            HasError(r, "Items[2].Motion.Ease.type", "the same key as \"Type\"");
            Assert.That(r.Errors.Count, Is.EqualTo(3), r.ToString());
            HasError(Refused(J("{'Format': 1, 'format': 1, 'Items': []}"), "RootTwins"), "format", "the same key as \"Format\"");
        }

        [Test]
        public void PJ20_NumbersBeyondAFloatAreRefused()
        {
            FeedbackPresetJsonResult r = Refused(Items(
                "{'Feedback': 'Transform/Scale/Punch', 'Motion': {'Amplitude': [1e39, 0, 0]}}",
                "{'Feedback': 'Audio/Listener Volume/Punch', 'Motion': {'Amplitude': 1e39}}",
                "{'Feedback': 'Transform/Scale/Tween', 'Motion': {'Ease': {'Type': 'BackOut', 'P1': 1e39}}}",
                "{'Feedback': 'Transform/Scale/Curve', 'Motion': {'Curve': [[0, 1e39], [1, 0]]}}",
                "{'Feedback': 'Transform/Scale/Curve', 'Motion': {'Curve': [{'Time': 0, 'Value': -1e39}, [1, 0]]}}"), "Big");
            HasError(r, "Items[0].Motion.Amplitude[0]", "too large");
            HasError(r, "Items[1].Motion.Amplitude", "too large");
            HasError(r, "Items[2].Motion.Ease.P1", "too large");
            HasError(r, "Items[3].Motion.Curve[0][1]", "too large");
            HasError(r, "Items[4].Motion.Curve[0].Value", "too large");
            Assert.That(r.Errors.Count, Is.EqualTo(5), r.ToString());
        }

        [Test]
        public void PJ20a_InfinityAsWrittenStays()
        {
            FeedbackPreset p = Imported(Items("{'Feedback': 'Audio/Listener Volume/Punch', 'Motion': {'Amplitude': 'Infinity'}}"), "Infinity").Preset;
            Assert.That(((PunchMotion)Item<TargetItem>(p, 0).m_Motion).m_Params.m_Amplitude.x, Is.EqualTo(float.PositiveInfinity));
        }

        [Test]
        public void PJ21_AnUnnamedEnumValueRoundTrips()
        {
            var preset = ScriptableObject.CreateInstance<FeedbackPreset>();
            FeedbackItem item = ItemFactory.Create(PackageLeaves().First(l => l.Path == "Transform/Scale/Punch"));
            item.m_Timing.m_Clock = (ItemClock)99;
            preset.m_Items.Add(item);
            AssetDatabase.CreateAsset(preset, Dir + "/Clock.asset");
            string json = FeedbackPresetJson.Export(preset);
            StringAssert.Contains("\"Clock\": 99", json);
            FeedbackPresetJsonResult back = Imported(json, "ClockBack");
            Assert.That((int)back.Preset.m_Items[0].m_Timing.m_Clock, Is.EqualTo(99));
            Assert.That(back.Warnings.Any(w => w.StartsWith("Items[0].Timing.Clock", StringComparison.Ordinal) && w.Contains("no choice has the value 99")), Is.True, "taken with a warning\n" + back);
            HasError(Refused(Items("{'Feedback': 'Transform/Scale/Punch', 'Timing': {'Clock': 1}}"), "Named"), "Items[0].Timing.Clock", "a choice by its name was expected: \"Scaled\"");
        }

        [Test]
        public void PJ21a_AHandWrittenUnnamedValueWarns()
        {
            FeedbackPresetJsonResult r = Imported(Items("{'Feedback': 'Transform/Scale/Punch', 'Timing': {'Clock': 7}}"), "Seven");
            Assert.That((int)r.Preset.m_Items[0].m_Timing.m_Clock, Is.EqualTo(7));
            Assert.That(r.Warnings.Any(w => w.StartsWith("Items[0].Timing.Clock", StringComparison.Ordinal) && w.Contains("no choice has the value 7")), Is.True, r.ToString());
        }

        // ---- writing and the public types: paths Unity cannot make, Direct targets, a [SerializeReference] field as
        // the new item's, no finding, a Motion Driver's finding

        static FeedbackItem New(Type type) => ItemFactory.Create(FeedbackCatalog.All.First(l => l.Type == type));

        static FeedbackPreset Held(string name, params FeedbackItem[] items)
        {
            var preset = ScriptableObject.CreateInstance<FeedbackPreset>();
            preset.m_Items.AddRange(items);
            AssetDatabase.CreateAsset(preset, Dir + "/" + name + ".asset");
            return preset;
        }

        [Test]
        public void PJ22_PathsUnityCannotMake()
        {
            bool madeStreaming = !AssetDatabase.IsValidFolder("Assets/StreamingAssets");
            if (madeStreaming)
                AssetDatabase.CreateFolder("Assets", "StreamingAssets");
            try
            {
                // a name that starts with a dot and one past 250 bytes are refused before Unity is asked; Unity refuses
                // the others with an error
                (string path, string log)[] cases =
                {
                    (Dir + "/.Hidden.asset", null),
                    (Dir + "/Bad:Name.asset", "not a valid asset file name"),
                    (Dir + "/" + new string('L', 300) + ".asset", null),
                    ("Assets/StreamingAssets/PJ22.asset", "within StreamingAssets folder"),
                };
                for (int i = 0; i < cases.Length; i++)
                {
                    (string path, string log) = cases[i];
                    string alias = "PJ22-" + i;
                    if (log != null)
                        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(log));
                    FeedbackPresetJsonResult r = null;
                    Assert.DoesNotThrow(() => r = FeedbackPresetJson.Import(J("{'Format': 1, 'Alias': '" + alias + "', 'Items': [{'Feedback': 'Transform/Scale/Punch'}]}"), path), path);
                    Assert.That(r.Succeeded, Is.False, r.ToString());
                    Assert.That(r.Errors.Single(), Does.Contain(path));
                    Assert.That(File.Exists(path) || File.Exists(path + ".meta"), Is.False, "nothing left on disk at " + path);
                    Assert.That(Resources.FindObjectsOfTypeAll<FeedbackPreset>().Any(p => p.m_Alias == alias), Is.False, "nothing left in memory for " + path);
                }
            }
            finally
            {
                if (madeStreaming)
                    AssetDatabase.DeleteAsset("Assets/StreamingAssets");
            }
        }

        [Test]
        public void PJ23_AnItemsDirectTargetIsRefused()
        {
            HasError(Refused(Items("{'Feedback': 'Transform/Scale/Punch', 'Target': {'Mode': 'Direct'}}"), "Direct"), "Items[0].Target.Mode", PresetJsonImport.DirectText);
            var go = new GameObject("Obj");
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, Dir + "/Obj.prefab");
            Object.DestroyImmediate(go);
            foreach (Object o in new Object[] { null, prefab.transform })
            {
                var item = (TargetItem)ItemFactory.Create(PackageLeaves().First(l => l.Path == "Transform/Scale/Punch"));
                item.m_Target.m_Mode = TargetRefMode.Direct;
                item.m_Target.m_Object = o;
                FeedbackPreset preset = Held(o == null ? "HeldDirect" : "HeldDirectObject", item);
                var e = Assert.Throws<InvalidOperationException>(() => FeedbackPresetJson.Export(preset));
                StringAssert.StartsWith("Items[0].Target: " + PresetJsonImport.DirectText, e.Message);
            }
        }

        [Test]
        public void PJ23a_ADirectTheNewItemHasStays()
        {
            FeedbackPreset back = Imported(FeedbackPresetJson.Export(Held("Second", New(typeof(ProbeSecondTarget)))), "SecondBack").Preset;
            Assert.That(((ProbeSecondTarget)back.m_Items[0]).m_Aim.m_Mode, Is.EqualTo(TargetRefMode.Direct));
        }

        [Test]
        public void PJ23b_ASecondTargetsEmptyDirectIsTaken()
        {
            FeedbackPreset p = Imported(Items("{'Feedback': 'Transform/Set Parent/Set', 'New Parent': {'Mode': 'Direct'}}"), "SceneRoot").Preset;
            Assert.That(Item<SetParentItem>(p, 0).m_NewParent.m_Mode, Is.EqualTo(TargetRefMode.Direct), "an empty Direct new parent is the scene's root");
        }

        [Test]
        public void PJ23c_ASecondTargetSetToDirectRoundTrips()
        {
            var impulse = (CinemachineImpulseItem)New(typeof(CinemachineImpulseItem));
            impulse.m_Origin.m_Mode = TargetRefMode.Direct;
            var rumble = (GamepadRumbleItem)New(typeof(GamepadRumbleItem));
            rumble.m_Player.m_Mode = TargetRefMode.Direct;
            FeedbackPreset back = Imported(FeedbackPresetJson.Export(Held("SecondDirect", impulse, rumble)), "SecondDirectBack").Preset;
            Assert.That(Item<CinemachineImpulseItem>(back, 0).m_Origin.m_Mode, Is.EqualTo(TargetRefMode.Direct));
            Assert.That(Item<GamepadRumbleItem>(back, 1).m_Player.m_Mode, Is.EqualTo(TargetRefMode.Direct));
        }

        [Test]
        public void PJ23d_ASecondTargetsObjectThrows()
        {
            var go = new GameObject("Parent");
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, Dir + "/Parent.prefab");
            Object.DestroyImmediate(go);
            var item = (SetParentItem)New(typeof(SetParentItem));
            item.m_NewParent.m_Object = prefab.transform;
            FeedbackPreset preset = Held("SecondObject", item);
            var e = Assert.Throws<InvalidOperationException>(() => FeedbackPresetJson.Export(preset));
            Assert.That(e.Message, Is.EqualTo("Items[0].New Parent: a Direct target's object is not written in JSON."));
        }

        [Test]
        public void PJ24_AManagedFieldLeftAsNewExports()
        {
            FeedbackPreset back = Imported(FeedbackPresetJson.Export(Held("Managed", New(typeof(ProbeManagedNull)), New(typeof(ProbeManagedMade)))), "ManagedBack").Preset;
            Assert.That(((ProbeManagedNull)back.m_Items[0]).m_Shape, Is.Null);
            Assert.That(((ProbeManagedMade)back.m_Items[1]).m_Shape, Is.TypeOf<ProbeCircle>(), "the new item's object");
            var set = (ProbeManagedNull)New(typeof(ProbeManagedNull));
            set.m_Shape = new ProbeCircle();
            var radius = (ProbeManagedMade)New(typeof(ProbeManagedMade));
            ((ProbeCircle)radius.m_Shape).m_Radius = 2f;
            foreach ((string name, FeedbackItem item) in new (string, FeedbackItem)[] { ("Set", set), ("Radius", radius) })
            {
                FeedbackPreset p = Held(name, item);
                var e = Assert.Throws<InvalidOperationException>(() => FeedbackPresetJson.Export(p), name);
                Assert.That(e.Message, Is.EqualTo("Items[0].Shape: this field is not written in JSON."), name);
            }
        }

        [Test]
        public void PJ25_NoFindingIsNull()
        {
            FeedbackPreset preset = Held("NoFinding", ItemFactory.Create(PackageLeaves().First(l => l.Path == "Transform/Scale/Punch")));
            Assert.That(FeedbackValidation.Validate(preset).FirstOrDefault(f => f.RuleId == "FB-none"), Is.Null);
        }

        [Test]
        public void PJ26_ADriversFindingHasItsPath()
        {
            var go = new GameObject("PJ26");
            m_Made.Add(go);
            var driver = go.AddComponent<MotionDriver>();
            driver.m_Item = (TargetItem)ItemFactory.Create(PackageLeaves().First(l => l.Path == "Transform/Position/Spring"));
            FeedbackFinding f = FeedbackValidation.Validate(driver).Single(x => x.RuleId == "FB-E06");
            Assert.That(f.Item, Is.EqualTo(0));
            Assert.That(f.Feedback, Is.EqualTo("Transform/Position/Spring"));
            StringAssert.StartsWith("warning [FB-E06] Items[0] (Transform/Position/Spring): ", f.ToString());
        }

        // the path with its control characters as \uXXXX
        static string Shown(string path) => string.Concat(path.Select(c => c < ' ' ? "\\u" + ((int)c).ToString("X4") : c.ToString()));

        // refused without a throw, the error naming the path (and the reason), Unity's error only when given, and nothing
        // left on disk or in memory
        static void Unmade(string path, string alias, string log, string reason)
        {
            if (log != null)
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(log));
            string[] before = Directory.GetFiles(Dir, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            FeedbackPresetJsonResult r = null;
            Assert.DoesNotThrow(() => r = FeedbackPresetJson.Import(J("{'Format': 1, 'Alias': '" + alias + "', 'Items': [{'Feedback': 'Transform/Scale/Punch'}]}"), path), Shown(path));
            Assert.That(r.Succeeded, Is.False, r.ToString());
            Assert.That(r.Errors.Single(), Does.Contain(path));
            Assert.That(r.Errors.Single(), Does.Contain(reason));
            Assert.That(File.Exists(path) || File.Exists(path + ".meta"), Is.False, "nothing left on disk at " + Shown(path));
            Assert.That(Directory.GetFiles(Dir, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal), Is.EqualTo(before), "no other file");
            Assert.That(Resources.FindObjectsOfTypeAll<FeedbackPreset>().Any(p => p.m_Alias == alias), Is.False, "nothing left in memory for " + Shown(path));
        }

        // a control character is refused before Unity is asked — Unity makes a name that holds one, which Windows does not
        // take, and cuts the path at a NUL
        [TestCase(0x09)]
        [TestCase(0x0A)]
        [TestCase(0x00)]
        [TestCase(0x1F)]
        public void PJ27_AControlCharacterIsRefused(int c) => Unmade(Dir + "/a" + (char)c + "b.asset", "PJ27-" + c, null, "control character");

        [Test]
        public void PJ27a_AControlCharacterInAFolderIsRefused() => Unmade(Dir + "/A\tB/X.asset", "PJ27a", null, "control character");

        // the other characters Windows does not take in a name: Unity refuses them with an error
        [TestCase('<')]
        [TestCase('>')]
        [TestCase('"')]
        [TestCase('|')]
        [TestCase('?')]
        [TestCase('*')]
        public void PJ27b_UnityRefusesWhatWindowsDoesNotTake(char c) => Unmade(Dir + "/a" + c + "b.asset", "PJ27b-" + (int)c, "is not a valid asset file name", "could not be made");

        // a name past 250 bytes in UTF-8 is refused before Unity is asked — its .meta would pass the file system's 255
        [TestCase('L', 245)]
        [TestCase('가', 83)]
        public void PJ28_ANamePast250BytesIsRefused(char c, int count) => Unmade(Dir + "/" + new string(c, count) + ".asset", "PJ28-" + (int)c, null, "250 bytes");

        [Test]
        public void PJ28a_AName250BytesLongIsMade()
        {
            if (Application.platform == RuntimePlatform.WindowsEditor)
                Assert.Ignore("the full path would pass Windows' 260 characters");
            string path = Dir + "/" + new string('L', 244) + ".asset";
            FeedbackPresetJsonResult r = FeedbackPresetJson.Import(Items("{'Feedback': 'Transform/Scale/Punch'}"), path);
            Assert.That(r.Succeeded, Is.True, r.ToString());
            Assert.That(File.Exists(path) && File.Exists(path + ".meta"), Is.True);
        }

        // ---- T12: an import in play waits for the linked players' Rebuild, as an edit of the preset does

        [UnityTest]
        public IEnumerator PJ12_AnImportInPlayWaitsForTheRebuild()
        {
            bool enabled = EditorSettings.enterPlayModeOptionsEnabled;
            EnterPlayModeOptions options = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            try
            {
                FeedbackPreset preset = Imported(Items("{'Feedback': 'Transform/Position/Tween', 'Timing': {'Duration': 0.2}}"), "InPlay").Preset;
                string guid = AssetDatabase.AssetPathToGUID(Dir + "/InPlay.asset");
                float before = -1, waiting = -1, after = -1;
                bool pending = false, cleared = false, playing = false, stillPlaying = true, written = false;
                int rebuilt = -1;
                yield return new EnterPlayMode();
                FeedbackPlayer a = new GameObject("PJ12").AddComponent<FeedbackPlayer>();
                a.m_Preset = preset;
                yield return null;
                a.Rebuild();
                before = a.TotalDuration;
                a.Play();
                playing = a.IsPlaying;
                written = FeedbackPresetJson.Import(Items("{'Feedback': 'Transform/Position/Tween', 'Timing': {'Duration': 0.5}}", "{'Feedback': 'Transform/Scale/Punch', 'Timing': {'Duration': 0.3}}"), Dir + "/InPlay.asset").Succeeded;
                yield return null;
                yield return null;
                pending = PlayModeEdits.Pending(a);
                waiting = a.TotalDuration;
                rebuilt = PresetOps.RebuildLinked(preset);
                cleared = !PlayModeEdits.Pending(a);
                after = a.TotalDuration;
                stillPlaying = a.IsPlaying;
                PlayModeEdits.Clear();
                yield return new ExitPlayMode();
                Assert.That(written, Is.True);
                Assert.That(before, Is.EqualTo(0.2f).Within(1e-5f));
                Assert.That(playing, Is.True);
                Assert.That(pending, Is.True, "the linked player waits");
                Assert.That(waiting, Is.EqualTo(0.2f).Within(1e-5f), "the old list until the Rebuild");
                Assert.That(rebuilt, Is.EqualTo(1));
                Assert.That(cleared, Is.True);
                Assert.That(after, Is.EqualTo(0.5f).Within(1e-5f), "the new list after it");
                Assert.That(stillPlaying, Is.False, "the Rebuild stops the play (Hold)");
                Assert.That(AssetDatabase.AssetPathToGUID(Dir + "/InPlay.asset"), Is.EqualTo(guid));
                Assert.That(AssetDatabase.LoadAssetAtPath<FeedbackPreset>(Dir + "/InPlay.asset").m_Items.Count, Is.EqualTo(2), "the import in play stays");
            }
            finally
            {
                EditorSettings.enterPlayModeOptionsEnabled = enabled;
                EditorSettings.enterPlayModeOptions = options;
            }
        }
    }
}
