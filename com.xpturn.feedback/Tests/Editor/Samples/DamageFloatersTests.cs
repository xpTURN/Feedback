using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using xpTURN.Feedback.Samples;
using static xpTURN.Feedback.Tests.Editor.Samples.SampleKitTestSupport;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace xpTURN.Feedback.Tests.Editor.Samples
{
    // S17 Damage Floaters: the image fonts and their import · the sprites · the card · the floater prefabs as saved · every style
    // and kind on screen · Count To's play value · the multi-hit stack and its fonts · the rings · without TMP · the directions
    // and the amplitudes kept from the kind · the demo texts in the glyph set · Before. The lab, TMP and the font assets are
    // reached by name (this assembly references neither the sample nor TMP); a play-mode iterator captures no local in a lambda
    public sealed class DamageFloatersTests
    {
        const string LabType = "xpTURN.Feedback.Samples.GameFeelLabs.DamageFloatersLab, xpTURN.Feedback.Samples.GameFeelLabs.DamageFloaters";
        const string Glyphs = "0123456789,+-!% ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        const string SpriteShader = "cf81c85f95fe47e1a27f6ae460cf182c";
        const int Raster = 4118;
        const int Miss = 0, Guard = 1, Normal = 2, Weak = 3, Critical = 4, Big = 5;
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly string[] s_Skins = { "Sticker", "Bubble", "Comic", "Gold", "Pixel", "Mono", "Strike" };
        static readonly string[] s_Sprites = { "Circle", "Starburst", "Explosion", "Speech", "Diamond", "Shield", "Cracked Shield" };
        static readonly string[] s_Prefabs = { "Sticker Badge", "Bounce Arc", "Judgment Banner", "Count-Up Show", "Multi-Hit Stack", "Element Scatter", "Scale Punch", "Rolling Meter", "Full Combo" };
        static readonly string[] s_StyleSkin = { "Sticker", "Bubble", "Comic", "Gold", "Sticker", "Mono", "Strike", "Pixel", "Bubble" };
        static readonly string[] s_Words = { "MISS", "GUARD", "", "WEAK", "CRITICAL!", "CRITICAL!" };
        static readonly Type s_Tmp = Type.GetType("TMPro.TMP_Text, Unity.TextMeshPro");
        static Component s_Lab;
        static int s_NextDamage;
        static float s_Top;

        static string ScenePath()
        {
            string path = AssetDatabase.FindAssets("t:Scene").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == "DamageFloaters");
            if (path == null)
                Assert.Ignore("no Game Feel Labs bundle in this project");
            return path;
        }

        static string Folder() => Path.GetDirectoryName(ScenePath()).Replace('\\', '/');

        static void NeedLab()
        {
            if (Type.GetType(LabType) == null)
                Assert.Ignore("no Audio module in this project");
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++)
                yield return null;
        }

        static IEnumerator Seconds(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until)
                yield return null;
        }

        static IEnumerator Open()
        {
            EditorSceneManager.LoadSceneInPlayMode(ScenePath(), new LoadSceneParameters(LoadSceneMode.Single));
            yield return Frames(3);
            s_Lab = Resources.FindObjectsOfTypeAll<MonoBehaviour>().First(m => m != null && m.GetType().Name == "DamageFloatersLab" && m.gameObject.scene.isLoaded);
            yield return Frames(2);
        }

        static object P(object o, string name) => o.GetType().GetProperty(name, All).GetValue(o);

        static object F(object o, string name) => o.GetType().GetField(name, All).GetValue(o);

        static void Style(int style) => s_Lab.GetType().GetMethod("SetStyle").Invoke(s_Lab, new object[] { style });

        static void Hit(int kind) => s_Lab.GetType().GetMethod("Hit").Invoke(s_Lab, new[] { Enum.ToObject(s_Lab.GetType().GetNestedType("Kind"), kind) });

        static RectTransform Layer() => (RectTransform)P(s_Lab, "Layer");

        static Transform Newest() => Layer().GetChild(Layer().childCount - 1);

        static Transform[] Newest(int n) => Enumerable.Range(Layer().childCount - n, n).Select(i => Layer().GetChild(i)).ToArray();

        static Component Tmp(Transform root, string path)
        {
            Transform t = root.Find(path);
            return t == null ? null : t.GetComponents<Component>().FirstOrDefault(c => s_Tmp.IsInstanceOfType(c));
        }

        static string Text(Component tmp) => (string)s_Tmp.GetProperty("text").GetValue(tmp);

        static Color TextColor(Component tmp) => ((Graphic)tmp).color;

        static string FontName(Component tmp) => ((UnityEngine.Object)s_Tmp.GetProperty("font").GetValue(tmp)).name;

        static int Damage(int kind) => s_NextDamage;

        static void SetDamage(Func<int, int> f) => Type.GetType(LabType).GetField("s_DamageOf", All).SetValue(null, f);

        static List<FeedbackItem> Items(FeedbackPlayer p) => ((IList<FeedbackItem>)typeof(FeedbackPlayer).GetField("m_Items", All).GetValue(p)).ToList();

        static string Label(FeedbackItem item) => (string)typeof(FeedbackItem).GetField("m_Label", All).GetValue(item);

        // whether the item takes a range, and the range
        static (bool, Vector2) Range(FeedbackItem item)
        {
            object c = typeof(EffectItem).GetField("m_Conditions", All).GetValue(item);
            return ((bool)typeof(ItemConditions).GetField("m_UseIntensityRange", All).GetValue(c), (Vector2)typeof(ItemConditions).GetField("m_IntensityRange", All).GetValue(c));
        }

        static FeedbackCategory Category(FeedbackItem item) => (FeedbackCategory)typeof(EffectItem).GetProperty("EffectiveCategory", All).GetValue(item);

        static IntensityResponse Response(FeedbackItem item) => (IntensityResponse)typeof(EffectItem).GetField("m_Intensity", All).GetValue(item);

        // ---- the image fonts as saved

        [Test]
        public void DN01_TheImageFonts()
        {
            string folder = Folder() + "/Fonts/";
            var problems = new List<string>();
            foreach (string skin in s_Skins)
            {
                var font = AssetDatabase.LoadAssetAtPath<ScriptableObject>(folder + skin + ".asset");
                var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + skin + ".png");
                if (font == null || font.GetType().Name != "TMP_FontAsset" || atlas == null)
                {
                    problems.Add(skin + ": no font asset or atlas");
                    continue;
                }
                var so = new SerializedObject(font);
                if (so.FindProperty("m_Version").stringValue != "1.1.0")
                    problems.Add(skin + ": version " + so.FindProperty("m_Version").stringValue);
                if (so.FindProperty("m_AtlasPopulationMode").intValue != 0)
                    problems.Add(skin + ": not static");
                if (so.FindProperty("m_AtlasRenderMode").intValue != Raster)
                    problems.Add(skin + ": render mode " + so.FindProperty("m_AtlasRenderMode").intValue + " (RASTER keeps the vertex color)");
                var material = (Material)so.FindProperty("m_Material").objectReferenceValue;
                string shader = material != null && material.shader != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(material.shader)) : "";
                if (shader != SpriteShader)
                    problems.Add(skin + ": the material's shader is not TextMeshPro/Sprite");
                SerializedProperty textures = so.FindProperty("m_AtlasTextures");
                if (textures.arraySize != 1 || textures.GetArrayElementAtIndex(0).objectReferenceValue != atlas || material == null || material.mainTexture != atlas)
                    problems.Add(skin + ": the atlas is not " + skin + ".png");
                int width = so.FindProperty("m_AtlasWidth").intValue, height = so.FindProperty("m_AtlasHeight").intValue;
                if (width != atlas.width || height != atlas.height)
                    problems.Add($"{skin}: atlas size {width}x{height} vs the PNG {atlas.width}x{atlas.height}");

                var glyphs = new Dictionary<int, RectInt>();
                var advances = new Dictionary<int, float>();
                SerializedProperty table = so.FindProperty("m_GlyphTable");
                for (int i = 0; i < table.arraySize; i++)
                {
                    SerializedProperty g = table.GetArrayElementAtIndex(i);
                    SerializedProperty r = g.FindPropertyRelative("m_GlyphRect");
                    glyphs[g.FindPropertyRelative("m_Index").intValue] = new RectInt(r.FindPropertyRelative("m_X").intValue, r.FindPropertyRelative("m_Y").intValue,
                        r.FindPropertyRelative("m_Width").intValue, r.FindPropertyRelative("m_Height").intValue);
                    advances[g.FindPropertyRelative("m_Index").intValue] = g.FindPropertyRelative("m_Metrics.m_HorizontalAdvance").floatValue;
                }
                var characters = new Dictionary<char, int>();
                SerializedProperty chars = so.FindProperty("m_CharacterTable");
                for (int i = 0; i < chars.arraySize; i++)
                {
                    SerializedProperty c = chars.GetArrayElementAtIndex(i);
                    characters[(char)c.FindPropertyRelative("m_Unicode").intValue] = c.FindPropertyRelative("m_GlyphIndex").intValue;
                }
                string set = new string(characters.Keys.OrderBy(c => c).ToArray());
                if (set != new string(Glyphs.OrderBy(c => c).ToArray()))
                    problems.Add($"{skin}: characters '{set}'");
                foreach (KeyValuePair<char, int> c in characters.Where(c => !glyphs.ContainsKey(c.Value)))
                    problems.Add($"{skin}: '{c.Key}' has no glyph {c.Value}");
                if (!characters.TryGetValue(' ', out int space) || !advances.TryGetValue(space, out float spaceAdvance) || spaceAdvance <= 0f)
                    problems.Add(skin + ": no space with an advance");
                if (Glyphs.Take(10).Select(d => characters.TryGetValue(d, out int i) && advances.TryGetValue(i, out float a) ? a : -1f).Distinct().Count() != 1)
                    problems.Add(skin + ": the digits have different advances");

                // inside the atlas · 2 px apart · each rect's bottom and top rows hold the glyph (the rect's y is from the bottom)
                var png = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                png.LoadImage(File.ReadAllBytes(Disk(folder + skin + ".png")));
                List<KeyValuePair<int, RectInt>> rects = glyphs.Where(g => g.Value.width > 1 && g.Value.height > 1).ToList();
                foreach (KeyValuePair<int, RectInt> g in rects)
                {
                    RectInt r = g.Value;
                    if (r.xMin < 0 || r.yMin < 0 || r.xMax > width || r.yMax > height)
                    {
                        problems.Add($"{skin}: glyph {g.Key} outside the atlas");
                        continue;
                    }
                    if (!Row(png, r, r.yMin) || !Row(png, r, r.yMax - 1))
                        problems.Add($"{skin}: glyph {g.Key}'s rect misses its picture");
                }
                for (int a = 0; a < rects.Count; a++)
                    for (int b = a + 1; b < rects.Count; b++)
                    {
                        RectInt p = rects[a].Value, q = rects[b].Value;
                        if (!(p.xMax + 2 <= q.xMin || q.xMax + 2 <= p.xMin || p.yMax + 2 <= q.yMin || q.yMax + 2 <= p.yMin))
                            problems.Add($"{skin}: glyphs {rects[a].Key} and {rects[b].Key} closer than 2 px");
                    }
                UnityEngine.Object.DestroyImmediate(png);
            }
            Assert.That(problems, Is.Empty);
        }

        static bool Row(Texture2D png, RectInt r, int y)
        {
            for (int x = r.xMin; x < r.xMax; x++)
                if (png.GetPixel(x, y).a > 0f)
                    return true;
            return false;
        }

        // ---- the atlases' and the sprites' import, and their .meta in the form both editors leave as it is

        [Test]
        public void DN02_TheImports()
        {
            string folder = Folder();
            var problems = new List<string>();
            foreach (string skin in s_Skins)
            {
                string path = folder + "/Fonts/" + skin + ".png";
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                FilterMode filter = skin == "Pixel" ? FilterMode.Point : FilterMode.Bilinear;
                if (ti.textureType != TextureImporterType.Default || ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed || !ti.sRGBTexture
                    || !ti.alphaIsTransparency || ti.npotScale != TextureImporterNPOTScale.None || ti.wrapMode != TextureWrapMode.Clamp || ti.filterMode != filter)
                    problems.Add(skin + ": the atlas import");
                if (File.ReadAllText(Disk(path) + ".meta").Contains("spriteTessellationMethod"))
                    problems.Add(skin + ": the atlas .meta has 6000.6's sprite lines");
            }
            foreach (string name in s_Sprites)
            {
                string path = folder + "/Sprites/" + name + ".png";
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti == null || ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single || ti.mipmapEnabled)
                    problems.Add(name + ": not a single sprite without mipmaps");
                string meta = File.ReadAllText(Disk(path) + ".meta");
                if (!meta.Contains("internalIDToNameTable:\n  - first:") || meta.Contains("spriteTessellationMethod") || meta.Contains("spriteGeometrySubdivision"))
                    problems.Add(name + ": the .meta is not the form both editors keep");
            }
            Assert.That(problems, Is.Empty);
        }

        // ---- the card, the bundle's entry, the asmdef and the lab's references

        [Serializable]
        sealed class Asmdef
        {
            public string name = "";
            public string[] references = new string[0];
            public string[] defineConstraints = new string[0];
        }

        [Test]
        public void DN03_TheCardAndTheBundle()
        {
            SampleCatalog catalog = Catalogs().FirstOrDefault(c => c.Bundle == "Game Feel Labs");
            if (catalog == null)
                Assert.Ignore("no Game Feel Labs bundle in this project");
            Assert.That(catalog.Cards.Length, Is.EqualTo(8), "the bundle's cards");
            SampleCard card = catalog.Cards[7];
            string scene = AssetDatabase.GUIDToAssetPath(card.SceneGuid);
            Assert.That((card.Title, Path.GetFileName(scene), card.RequiredType, card.RequiresText), Is.EqualTo(("Damage Floaters", "DamageFloaters.unity", LabType, "the Audio module")));
            PackageInfo package = PackageInfo.FindForAssetPath("Packages/com.xpturn.feedback");
            Assert.That(File.ReadAllText(Path.Combine(package.resolvedPath, "package.json")).Contains("S17 Damage Floaters"), Is.True, "the samples entry names S17");
            string text = File.ReadAllText(Directory.GetFiles(Disk(Path.GetDirectoryName(scene).Replace('\\', '/')), "*.asmdef").Single());
            var asmdef = JsonUtility.FromJson<Asmdef>(text);
            Assert.That(asmdef.name, Is.EqualTo("xpTURN.Feedback.Samples.GameFeelLabs.DamageFloaters"));
            Assert.That(asmdef.references, Is.SupersetOf(new[] { "xpTURN.Feedback.UGUI", "Unity.TextMeshPro" }));
            Assert.That(asmdef.defineConstraints, Is.EquivalentTo(new[] { "XPTURN_FEEDBACK_SAMPLES_INPUTSYSTEM", "XPTURN_FEEDBACK_SAMPLES_UGUI", "XPTURN_FEEDBACK_SAMPLES_URP", "XPTURN_FEEDBACK_SAMPLES_AUDIO" }));
            Assert.That(text.Contains("\"com.unity.modules.audio\""), Is.True, "the Audio module's version define");
            if (Type.GetType(LabType) == null)
                return;

            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            Component lab = Resources.FindObjectsOfTypeAll<MonoBehaviour>().Single(m => m != null && m.GetType().Name == "DamageFloatersLab" && m.gameObject.scene.isLoaded);
            var styles = (GameObject[])F(lab, "m_Styles");
            Assert.That(styles.Select(s => s != null ? s.name : ""), Is.EqualTo(s_Prefabs), "the styles in their order");
            Assert.That(((ScriptableObject[])F(lab, "m_Skins")).Select(s => s != null ? s.name : ""), Is.EqualTo(s_Skins), "the fonts Multi-Hit Stack turns through");
            Assert.That(F(lab, "m_DummyHit") != null && F(lab, "m_Chest") != null && F(lab, "m_Camera") != null && F(lab, "m_MeterPrefab") != null, Is.True, "the scene's references");
        }

        // ---- the floater prefabs: a hidden root with its player, the style's font, the kinds by intensity range, the categories

        static readonly Dictionary<string, Vector2> s_Ranges = new Dictionary<string, Vector2>
        {
            ["Sticker Badge/Critical Badge"] = new Vector2(0.75f, 0.85f),
            ["Sticker Badge/Big Hit Badge"] = new Vector2(0.95f, 1f),
            ["Sticker Badge/Miss Badge"] = new Vector2(0.15f, 0.22f),
            ["Sticker Badge/Weak Color"] = new Vector2(0.5f, 0.6f),
            ["Sticker Badge/Guard Color"] = new Vector2(0.23f, 0.3f),
            ["Count-Up Show/Count Up"] = new Vector2(0.95f, 1f),
            ["Scale Punch/Critical Icon"] = new Vector2(0.75f, 1f),
            ["Scale Punch/Weak Icon"] = new Vector2(0.5f, 0.6f),
            ["Scale Punch/Guard Icon"] = new Vector2(0.23f, 0.3f),
            ["Rolling Meter/Count Up"] = new Vector2(0.23f, 1f),
            ["Full Combo/Count Up"] = new Vector2(0.95f, 1f),
        };
        static readonly string[] s_Unscaled = { "Rise", "Rise After The Count", "Across", "Hops", "Out", "Drop", "Badge Spin" };
        static readonly string[] s_Plain = { "TMPCountToItem", "CanvasGroupAlphaItem", "ImageSpriteItem", "GraphicAlphaItem", "GraphicColorItem", "TMPCharacterColorItem", "RandomPlayerItem" };

        [Test]
        public void DN04_TheFloaterPrefabs()
        {
            string folder = Folder() + "/Floaters/";
            var problems = new List<string>();
            var found = new HashSet<string>();
            for (int s = 0; s < s_Prefabs.Length; s++)
            {
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(folder + s_Prefabs[s] + ".prefab");
                if (root == null)
                {
                    problems.Add(s_Prefabs[s] + ": no prefab");
                    continue;
                }
                var group = root.GetComponent<CanvasGroup>();
                var player = root.GetComponent<FeedbackPlayer>();
                if (group == null || group.alpha != 0f || player == null)
                    problems.Add(s_Prefabs[s] + ": the root is not a hidden canvas group with a player");
                if (player != null && new SerializedObject(player).FindProperty("m_TimeMode").intValue != (int)PlayerTimeMode.Scaled)
                    problems.Add(s_Prefabs[s] + ": not on the scaled clock");
                Component number = Tmp(root.transform, "Body/Number");
                if (number == null || FontName(number) != s_StyleSkin[s])
                    problems.Add(s_Prefabs[s] + ": the number's font is not " + s_StyleSkin[s]);
                foreach (FeedbackPlayer p in root.GetComponentsInChildren<FeedbackPlayer>(true))
                    foreach (FeedbackItem item in Items(p))
                    {
                        string label = Label(item);
                        string key = s_Prefabs[s] + "/" + label;
                        if (!(item is EffectItem))
                            continue;
                        bool plain = s_Plain.Contains(item.GetType().Name);
                        FeedbackCategory category = Category(item);
                        if (plain ? category != FeedbackCategory.None : category == FeedbackCategory.None)
                            problems.Add($"{key}: category {category}");
                        if (s_Unscaled.Contains(label) && Response(item) != IntensityResponse.Ignore)
                            problems.Add(key + ": takes the kind's intensity");
                        if (s_Ranges.TryGetValue(key, out Vector2 range))
                        {
                            found.Add(key);
                            (bool use, Vector2 have) = Range(item);
                            if (!use || (have - range).magnitude > 1e-4f)
                                problems.Add($"{key}: range {have} (want {range})");
                        }
                        if (item.GetType().Name == "TMPCountToItem" && item.GetType().GetField("m_ToSource", All).GetValue(item).ToString() != "PlayValue")
                            problems.Add(key + ": counts to its field, not to the play's value");
                    }
                // the direction players: the root's Random Player picks among them
                string[] boards = s == 1 || s == 8 ? new[] { "Arc L1", "Arc L2", "Arc R1", "Arc R2" } : s == 5 ? Enumerable.Range(1, 6).Select(i => "Dir " + i).ToArray() : new string[0];
                if (boards.Length > 0 && player != null)
                {
                    FeedbackItem random = Items(player).FirstOrDefault(i => i.GetType().Name == "RandomPlayerItem");
                    var entries = random == null ? new List<FeedbackPlayer>() : ((System.Collections.IList)random.GetType().GetField("m_Entries", All).GetValue(random))
                        .Cast<object>().Select(e => (FeedbackPlayer)e.GetType().GetField("m_Player", All).GetValue(e)).ToList();
                    if (!entries.Select(e => e != null ? e.name : "").SequenceEqual(boards) || entries.Any(e => e == null || e.transform.parent != root.transform.Find("Body")))
                        problems.Add(s_Prefabs[s] + ": the Random Player's entries are not the direction players under Body");
                }
            }
            Assert.That(found, Is.EquivalentTo(s_Ranges.Keys), "the items by intensity range");
            Assert.That(problems, Is.Empty);
        }

        // ---- every text the scene shows is in the fonts' glyph set: the words, the HP line, the counts' formats, the prefabs'

        [Test]
        public void DN12_TheTextsAreInTheGlyphSet()
        {
            NeedLab();
            Type lab = Type.GetType(LabType);
            var texts = new List<string>((string[])lab.GetField("s_Words", All).GetValue(null)) { "HP 9,999" };
            string folder = Folder() + "/Floaters/";
            foreach (string name in s_Prefabs.Append("HP Meter"))
            {
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(folder + name + ".prefab");
                foreach (Component t in root.GetComponentsInChildren<Component>(true).Where(c => s_Tmp.IsInstanceOfType(c)))
                    texts.Add(Text(t));
                foreach (FeedbackPlayer p in root.GetComponentsInChildren<FeedbackPlayer>(true))
                    foreach (FeedbackItem item in Items(p).Where(i => i.GetType().Name == "TMPCountToItem"))
                        texts.Add(Regex.Replace((string)item.GetType().GetField("m_Format", All).GetValue(item), @"\{0[^}]*\}", "1,234"));
            }
            List<string> outside = texts.Where(t => t.Any(c => Glyphs.IndexOf(c) < 0)).ToList();
            Assert.That(texts.Count, Is.GreaterThan(10));
            Assert.That(outside, Is.Empty, "texts with a character the image fonts lack");
        }

        // ---- every style, every kind: the number, the word, the badge and the icon the kind picks · Console 0

        [UnityTest]
        public IEnumerator DN05_EveryStyleEveryKind()
        {
            ScenePath();
            NeedLab();
            yield return new EnterPlayMode();
            yield return Open();
            (int e0, int w0) = Counts();
            var problems = new List<string>();
            for (int s = 0; s < 9; s++)
            {
                Style(s);
                for (int k = 0; k < 6; k++)
                {
                    Hit(k);
                    yield return Seconds(s == 4 ? 0.45f : 0.4f);
                    Transform f = Newest();
                    string at = s_Prefabs[s] + " · kind " + k;
                    if (f.GetComponent<CanvasGroup>().alpha < 0.99f)
                        problems.Add(at + ": not shown");
                    string number = Text(Tmp(f, "Body/Number"));
                    bool words = s == 2 || s == 8;
                    string want = k == Miss ? (words ? "" : "MISS") : null;
                    if (want != null ? number != want : !Regex.IsMatch(number, s == 7 ? @"^-[0-9][0-9,]*$" : @"^[0-9][0-9,]*$"))
                        problems.Add($"{at}: number '{number}'");
                    Component word = Tmp(f, "Body/Judgment");
                    if (words || s == 5)
                    {
                        bool shows = words ? k != Normal : k == Critical || k == Big;
                        if ((Text(word).Length > 0) != shows || (shows && (Text(word) != s_Words[k] || TextColor(word).a <= 0f)))
                            problems.Add($"{at}: word '{Text(word)}' alpha {TextColor(word).a}");
                    }
                    if (s == 0)
                    {
                        string badge = f.Find("Body/Badge").GetComponent<Image>().sprite.name;
                        string expect = k == Miss ? "Speech" : k == Critical ? "Starburst" : k == Big ? "Explosion" : "Circle";
                        if (badge != expect)
                            problems.Add($"{at}: badge {badge}");
                    }
                    if (s == 6)
                    {
                        Image icon = f.Find("Body/Icon").GetComponent<Image>();
                        string expect = k == Critical || k == Big ? "Diamond" : k == Weak ? "Cracked Shield" : k == Guard ? "Shield" : null;
                        if ((icon.color.a > 0f) != (expect != null) || (expect != null && icon.sprite.name != expect))
                            problems.Add($"{at}: icon {icon.sprite.name} alpha {icon.color.a}");
                    }
                    if (s == 5)
                    {
                        // the element's color reaches the vertices — a COLOR render mode would make them white
                        Component t = Tmp(f, "Body/Number");
                        var mesh = (Mesh)s_Tmp.GetProperty("mesh").GetValue(t);
                        Color32 vertex = mesh.colors32.Length > 0 ? mesh.colors32[0] : default;
                        Color32 color = TextColor(t);
                        if (Mathf.Abs(vertex.r - color.r) > 2 || Mathf.Abs(vertex.g - color.g) > 2 || Mathf.Abs(vertex.b - color.b) > 2)
                            problems.Add($"{at}: vertex {vertex} vs the element {color}");
                    }
                }
            }
            (int e1, int w1) = Counts();
            yield return new ExitPlayMode();
            Assert.That(problems, Is.Empty);
            Assert.That((e1 - e0, w1 - w0), Is.EqualTo((0, 0)), "Console: " + string.Join(" / ", RowsFrom(0).Take(3)));
        }

        // ---- Count To reaches each play's own value; the Rolling Meter counts the damage

        [UnityTest]
        public IEnumerator DN06_CountToTakesThePlayValue()
        {
            ScenePath();
            NeedLab();
            yield return new EnterPlayMode();
            yield return Open();
            SetDamage(Damage);
            Style(3);
            s_NextDamage = 12345;
            Hit(Big);
            Transform first = Newest();
            yield return Seconds(0.15f);
            s_NextDamage = 54321;
            Hit(Big);
            Transform second = Newest();
            yield return Seconds(1.1f);
            string a = Text(Tmp(first, "Body/Number")), b = Text(Tmp(second, "Body/Number"));
            Style(7);
            s_NextDamage = 123;
            Hit(Normal);
            Transform meter = Newest();
            yield return Seconds(0.6f);
            string c = Text(Tmp(meter, "Body/Number"));
            SetDamage(null);
            yield return new ExitPlayMode();
            Assert.That((a, b, c), Is.EqualTo(("12,345", "54,321", "-123")));
        }

        // ---- Multi-Hit Stack: five floaters one line apart, the burst's font, the next font for the next burst

        [UnityTest]
        public IEnumerator DN07_TheStack()
        {
            ScenePath();
            NeedLab();
            yield return new EnterPlayMode();
            yield return Open();
            Style(4);
            int skin = (int)P(s_Lab, "Skin");
            Hit(Normal);
            yield return Seconds(0.33f);
            Transform[] first = Newest(5);
            float[] steps = Steps(first);
            string[] fonts = first.Select(t => FontName(Tmp(t, "Body/Number"))).Distinct().ToArray();
            yield return Seconds(0.2f);
            Hit(Normal);
            yield return Seconds(0.33f);
            string[] next = Newest(5).Select(t => FontName(Tmp(t, "Body/Number"))).Distinct().ToArray();
            yield return new ExitPlayMode();
            Assert.That(first.Distinct().Count(), Is.EqualTo(5), "five floaters");
            Assert.That(steps, Is.All.EqualTo(50f).Within(0.5f), "one line apart");
            Assert.That(fonts, Is.EqualTo(new[] { s_Skins[skin] }), "the burst's font");
            Assert.That(next, Is.EqualTo(new[] { s_Skins[(skin + 1) % s_Skins.Length] }), "the next burst's font");
        }

        // the gaps between the floaters' heights, lowest first
        static float[] Steps(Transform[] floaters)
        {
            float[] ys = floaters.Select(t => ((RectTransform)t).anchoredPosition.y).OrderBy(y => y).ToArray();
            var steps = new float[ys.Length - 1];
            for (int i = 1; i < ys.Length; i++)
                steps[i - 1] = ys[i] - ys[i - 1];
            return steps;
        }

        // ---- the rings: no floater made after the start · the oldest one again, put back before it plays

        [UnityTest]
        public IEnumerator DN08_TheRings()
        {
            ScenePath();
            NeedLab();
            yield return new EnterPlayMode();
            yield return Open();
            int made = (int)P(s_Lab, "Made"), children = Layer().childCount;
            Style(0);
            Hit(Big);
            Transform first = Newest();
            yield return Seconds(0.1f);
            for (int i = 0; i < 11; i++)
            {
                Hit(Normal);
                yield return null;
            }
            Hit(Normal);
            Transform again = Newest();
            yield return Frames(2);
            Image badge = again.Find("Body/Badge").GetComponent<Image>();
            string sprite = badge.sprite.name;
            Color color = badge.color;
            float scale = again.Find("Body/Badge").localScale.x;
            for (int s = 0; s < 9; s++)
            {
                Style(s);
                for (int i = 0; i < 30; i++)
                {
                    Hit(i % 6);
                    yield return null;
                }
            }
            yield return Seconds(0.5f);
            int madeAfter = (int)P(s_Lab, "Made"), childrenAfter = Layer().childCount;
            yield return new ExitPlayMode();
            Assert.That(again, Is.SameAs(first), "the ring's oldest floater");
            Assert.That(sprite, Is.EqualTo("Circle"), "a normal hit on a floater a big hit was playing: the badge back to the circle");
            Assert.That(new[] { color.r, color.g, color.b }, Is.EqualTo(new[] { 0.5f, 0.78f, 1f }).Within(0.01f), "and to its color");
            Assert.That(scale, Is.LessThan(0.9f), "the badge pops in again");
            Assert.That((madeAfter, childrenAfter), Is.EqualTo((made, children)), "no floater made after the start");
        }

        // ---- without TMP Essential Resources: the notice · no floater · the hit still lands · Console 0 (check-samples --no-tmp)

        static int s_DummyPlays;

        static void OnDummy(FeedbackPlayer p, PlaybackHandle h) => s_DummyPlays++;

        [UnityTest]
        public IEnumerator DN09_WithoutTmp()
        {
            ScenePath();
            NeedLab();
            yield return new EnterPlayMode();
            Func<bool> probe = SampleTmp.s_Probe;
            SampleTmp.s_Probe = () => false;
            SampleTmp.Reset();
            (int e0, int w0) = Counts();
            yield return Open();
            yield return Frames(10);
            var dummy = (FeedbackPlayer)F(s_Lab, "m_DummyHit");
            s_DummyPlays = 0;
            dummy.Played += OnDummy;
            for (int s = 0; s < 9; s++)
            {
                Style(s);
                Hit(Critical);
                yield return Frames(3);
            }
            yield return Seconds(0.3f);
            dummy.Played -= OnDummy;
            bool notice = s_Lab.transform.Find("Damage Floaters UI/TMP Notice") != null;
            int made = (int)P(s_Lab, "Made"), floaters = Layer().childCount;
            (int e1, int w1) = Counts();
            SampleTmp.s_Probe = probe;
            SampleTmp.Reset();
            yield return new ExitPlayMode();
            Assert.That((notice, made, floaters, s_DummyPlays), Is.EqualTo((true, 0, 0, 8 + 5)), "the notice · no floater · the hits land (five in Multi-Hit Stack)");
            Assert.That((e1 - e0, w1 - w0), Is.EqualTo((0, 0)), "Console: " + string.Join(" / ", RowsFrom(0).Take(3)));
        }

        // ---- the direction players: both sides over several plays, the same distance and height for a normal hit and a critical

        static IEnumerator Track(Transform body, float seconds)
        {
            s_Top = float.MinValue;
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                s_Top = Mathf.Max(s_Top, ((RectTransform)body).anchoredPosition.y);
                yield return null;
            }
        }

        // one of the six directions of Element Scatter, 150 out at 30 · 50 · 70 degrees from either side
        static bool Fan(Vector2 end)
        {
            foreach (float a in new[] { 30f, 50f, 70f })
                if (Mathf.Abs(Mathf.Abs(end.x) - 150f * Mathf.Cos(a * Mathf.Deg2Rad)) < 1f && Mathf.Abs(end.y - 150f * Mathf.Sin(a * Mathf.Deg2Rad)) < 1f)
                    return true;
            return false;
        }

        [UnityTest]
        public IEnumerator DN11_DirectionsAndAmplitudes()
        {
            ScenePath();
            NeedLab();
            yield return new EnterPlayMode();
            yield return Open();
            var problems = new List<string>();
            var sides = new HashSet<int>();
            foreach (int style in new[] { 1, 5 })
            {
                Style(style);
                foreach (int kind in new[] { Normal, Critical })
                {
                    var bodies = new List<Transform>();
                    for (int i = 0; i < 8; i++)
                    {
                        Hit(kind);
                        bodies.Add(Newest().Find("Body"));
                        yield return Frames(2);
                    }
                    if (style == 1)
                        yield return Track(bodies[bodies.Count - 1], 0.6f);
                    yield return Seconds(1.2f);
                    foreach (Transform b in bodies)
                    {
                        Vector2 end = ((RectTransform)b).anchoredPosition;
                        sides.Add(style * 10 + (end.x > 0 ? 1 : 0));
                        bool known = style == 1
                            ? Mathf.Abs(Mathf.Abs(end.x) - 90f) < 1f || Mathf.Abs(Mathf.Abs(end.x) - 150f) < 1f
                            : Fan(end);
                        if (!known)
                            problems.Add($"{s_Prefabs[style]} kind {kind}: ends at {end}");
                    }
                    if (style == 1 && Mathf.Abs(s_Top - 120f) > 6f)
                        problems.Add($"{s_Prefabs[style]} kind {kind}: the first hop peaks at {s_Top}");
                }
            }
            yield return new ExitPlayMode();
            Assert.That(problems, Is.Empty);
            Assert.That(sides, Is.EquivalentTo(new[] { 10, 11, 50, 51 }), "left and right in both styles");
        }

        // ---- Before: the number shows and fades without a move or a sound

        [UnityTest]
        public IEnumerator DN13_Before()
        {
            ScenePath();
            NeedLab();
            yield return new EnterPlayMode();
            yield return Open();
            SampleState.SetAfter(false);
            var problems = new List<string>();
            for (int s = 0; s < 9; s++)
            {
                Style(s);
                Hit(s == 3 ? Big : Normal);
                Transform f = Newest();
                var root = (RectTransform)f;
                Vector2 start = root.anchoredPosition;
                yield return Seconds(0.5f);
                Transform body = f.Find("Body");
                AudioSource tick = f.Find("Tick") != null ? f.Find("Tick").GetComponent<AudioSource>() : null;
                if (f.GetComponent<CanvasGroup>().alpha < 0.99f || Text(Tmp(f, "Body/Number")).Length == 0)
                    problems.Add(s_Prefabs[s] + ": no number");
                if ((root.anchoredPosition - start).magnitude > 0.01f || ((RectTransform)body).anchoredPosition.magnitude > 0.01f || Mathf.Abs(body.localScale.x - 1f) > 0.001f)
                    problems.Add(s_Prefabs[s] + ": moved");
                if (tick != null && tick.isPlaying)
                    problems.Add(s_Prefabs[s] + ": a tick");
                yield return Seconds(s == 3 || s == 8 ? 1.6f : 1.1f);
                if (f.GetComponent<CanvasGroup>().alpha > 0.01f)
                    problems.Add(s_Prefabs[s] + ": still shown");
            }
            SampleState.SetAfter(true);
            yield return new ExitPlayMode();
            Assert.That(problems, Is.Empty);
        }
    }
}
