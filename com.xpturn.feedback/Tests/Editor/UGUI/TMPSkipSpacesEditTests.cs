using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using xpTURN.Feedback.Editor;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests.Editor
{
    // Skip Spaces in the editor: an Interval play's length from the counted characters — a Reveal's hidden ones counted,
    // none the nominal length · off by default, shown on the seven items under both modes, Preset JSON's "Skip Spaces" there
    // and back, an item saved without it off · the characters it counts are those TMP draws
    public sealed class TMPSkipSpacesEditTests
    {
        const string Dir = "Assets/__TMPSkipSpacesTests";
        readonly List<Object> m_Made = new List<Object>();
        readonly List<FeedbackScheduler> m_Schedulers = new List<FeedbackScheduler>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in m_Made)
                if (o != null)
                    Object.DestroyImmediate(o);
            m_Made.Clear();
            foreach (FeedbackScheduler s in m_Schedulers)
                if (!s.IsShutdown)
                    s.Shutdown();
            m_Schedulers.Clear();
            if (AssetDatabase.IsValidFolder(Dir))
                AssetDatabase.DeleteAsset(Dir);
        }

        static void NeedsTmp()
        {
            if (TMP_Settings.instance == null || TMP_Settings.defaultFontAsset == null)
                Assert.Ignore("TMP Essential Resources are not in the project");
        }

        TextMeshProUGUI Text(string text, Vector2 size)
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform));
            m_Made.Add(canvas);
            canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var go = new GameObject("tmp", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            ((RectTransform)go.transform).sizeDelta = size;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            return t;
        }

        static IEnumerable<TargetItem> Staggered()
        {
            yield return new TMPCharacterOffsetItem();
            yield return new TMPCharacterScaleItem();
            yield return new TMPCharacterAlphaItem();
            yield return new TMPCharacterScaleXYItem();
            yield return new TMPCharacterRotationItem();
            yield return new TMPCharacterColorItem();
            yield return new TMPCharacterSpreadItem();
        }

        // the package's rule (its Math assembly's internal)
        static readonly System.Func<char, bool> Counts = (System.Func<char, bool>)System.Type.GetType("xpTURN.Feedback.CharacterStagger, xpTURN.Feedback.Math")
            .GetMethod("Counts", BindingFlags.Static | BindingFlags.NonPublic).CreateDelegate(typeof(System.Func<char, bool>));

        static void Set(TargetItem item, string field, object value)
            => item.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(item, value);

        // ---- an Interval play's length: Duration + (n − 1) × Interval for the n counted characters — a line break left out,
        // the characters a Reveal hides counted · none counted (spaces only) the nominal Characters · off, every character

        [Test]
        public void TF82_ThePlaysLengthCountsTheCharacters()
        {
            NeedsTmp();
            const float d = 0.2f, interval = 0.1f;
            float Length(string text, bool skip, int maxVisible = -1)
            {
                TextMeshProUGUI t = Text(text, new Vector2(600f, 160f));
                if (maxVisible >= 0)
                    t.maxVisibleCharacters = maxVisible;
                var item = new TMPCharacterOffsetItem
                {
                    m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = t, m_Path = "", m_Anchor = "" },
                    m_Motion = new TweenMotion { m_Params = TweenParams.Default },
                    m_StaggerMode = TMPStaggerMode.Interval,
                    m_Interval = interval,
                    m_Characters = 5,
                    m_SkipSpaces = skip,
                };
                item.m_Timing.m_Duration = d;
                var p = t.gameObject.AddComponent<FeedbackPlayer>();
                p.m_Items.Add(item);
                var live = new FeedbackScheduler(ContextKind.Preview);
                m_Schedulers.Add(live);
                var runtime = new PlayerRuntime(p, p.m_Items, p, live, null, false);
                Assert.That(runtime.Binding(0), Is.Not.Null, "a live runtime prepares the item");
                PlaybackHandle h = runtime.Play(PlayArgs.Default.WithSeed(1u), default);
                float length = runtime.GetDuration(h);
                runtime.Release(PlaybackEnd.Stopped);
                return length;
            }
            Assert.That(Length("CRITICAL\nWEAK", true), Is.EqualTo(d + 11 * interval).Within(1e-4f), "twelve letters");
            Assert.That(Length("CRITICAL\nWEAK", false), Is.EqualTo(d + 12 * interval).Within(1e-4f), "thirteen characters");
            Assert.That(Length("AB CD", true, 0), Is.EqualTo(d + 3 * interval).Within(1e-4f), "a Reveal at 0 — four letters");
            Assert.That(Length("AB CD", true, 2), Is.EqualTo(d + 3 * interval).Within(1e-4f), "a Reveal at 2 — four letters");
            Assert.That(Length("   ", true), Is.EqualTo(d + 4 * interval).Within(1e-4f), "spaces only — the nominal five");
            Assert.That(Length("   ", false), Is.EqualTo(d + 2 * interval).Within(1e-4f), "off — three spaces");
        }

        // ---- off by default and shown on the seven items under both modes · Preset JSON's "Skip Spaces" in and out, left out
        // when off · an item saved without it reads off

        [Test]
        public void TF83_OffByDefaultAndSaved()
        {
            foreach (TargetItem item in Staggered())
            {
                string name = item.GetType().Name;
                Assert.That(((ITMPCharacterStagger)item).SkipSpaces, Is.False, name + " — off");
                Assert.That(ItemRules.Visible(item, "m_SkipSpaces"), Is.True, name + " · Share — shown");
                Set(item, "m_StaggerMode", TMPStaggerMode.Interval);
                Assert.That(ItemRules.Visible(item, "m_SkipSpaces"), Is.True, name + " · Interval — shown");
            }

            AssetDatabase.CreateFolder("Assets", "__TMPSkipSpacesTests");
            const string json = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Character Offset/Tween\", \"Skip Spaces\": true},"
                + " {\"Feedback\": \"TMP/Character Spread/Tween\", \"Pattern\": \"Alternate\"}]}";
            FeedbackPresetJsonResult r = FeedbackPresetJson.Import(json, Dir + "/Skip.asset");
            Assert.That(r.Succeeded, Is.True, r.ToString());
            string written = FeedbackPresetJson.Export(r.Preset);
            Assert.That(Regex.Matches(written, "\"Skip Spaces\"").Count, Is.EqualTo(1), "written for the first only — " + written);
            FeedbackPresetJsonResult back = FeedbackPresetJson.Import(written, Dir + "/Back.asset");
            Assert.That(back.Succeeded, Is.True, back.ToString());
            foreach (FeedbackPreset preset in new[] { r.Preset, back.Preset })
            {
                Assert.That(((TMPCharacterOffsetItem)preset.m_Items[0]).m_SkipSpaces, Is.True);
                Assert.That(((TMPCharacterSpreadItem)preset.m_Items[1]).m_SkipSpaces, Is.False);
            }

            string path = Dir + "/Saved.asset";
            var saved = ScriptableObject.CreateInstance<FeedbackPreset>();
            foreach (TargetItem item in Staggered())
            {
                Set(item, "m_SkipSpaces", true);
                saved.m_Items.Add(item);
            }
            AssetDatabase.CreateAsset(saved, path);
            AssetDatabase.SaveAssets();
            string yaml = File.ReadAllText(Path.GetFullPath(path));
            var line = new Regex("(?m)^[ \\t]*m_SkipSpaces:[^\\n]*\\n");
            Assert.That(line.Matches(yaml).Count, Is.EqualTo(7), "saved on each");
            File.WriteAllText(Path.GetFullPath(path), line.Replace(yaml, ""));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            foreach (TargetItem item in AssetDatabase.LoadAssetAtPath<FeedbackPreset>(path).m_Items)
                Assert.That(((ITMPCharacterStagger)item).SkipSpaces, Is.False, item.GetType().Name + " saved without it — off");
        }

        // ---- the characters Skip Spaces counts are those TMP draws — a line break of each kind, a tab, a no-break space, a
        // zero-width space, a soft hyphen in a line and at a break, a sprite, a clear or sizeless character · a character TMP
        // hides (beyond Max Visible Characters, another page) counted all the same

        [Test]
        public void TF85_TheCountedCharactersAreTheDrawnOnes()
        {
            NeedsTmp();
            var cases = new List<(string text, Vector2 size)>
            {
                ("AB\r\nCD", new Vector2(600f, 160f)),
                ("CRITICAL<br>WEAK", new Vector2(600f, 160f)),
                ("A\tB C\u00A0D\u2002E", new Vector2(600f, 160f)),
                ("A\u200BB\u00ADC", new Vector2(600f, 160f)),
                ("A<sprite=0>B", new Vector2(600f, 160f)),
                ("A<alpha=#00>B</alpha>C<size=0>D</size>E", new Vector2(600f, 160f)),
                ("Extraordinary\u00ADcircumstances", Vector2.zero),
            };
            var fails = new StringBuilder();
            foreach ((string text, Vector2 size) in cases)
            {
                TextMeshProUGUI t = Text(text, size);
                // the soft hyphen's case: room for either part with a hyphen, not both — the line broken there
                if (size == Vector2.zero)
                    ((RectTransform)t.transform).sizeDelta = new Vector2(Mathf.Max(t.GetPreferredValues("Extraordinary-").x, t.GetPreferredValues("circumstances").x) + 4f, 400f);
                t.ForceMeshUpdate();
                if (size == Vector2.zero)
                {
                    TMP_CharacterInfo soft = t.textInfo.characterInfo[13];
                    Debug.Log($"PROBE TF85 soft hyphen at a break · lines {t.textInfo.lineCount} · U+{(int)soft.character:X4} · drawn {soft.isVisible} · line {soft.lineNumber}");
                    Assert.That((soft.lineNumber, t.textInfo.characterInfo[14].lineNumber), Is.EqualTo((0, 1)), "broken at the soft hyphen");
                }
                TMP_TextInfo info = t.textInfo;
                for (int i = 0; i < info.characterCount; i++)
                {
                    TMP_CharacterInfo ch = info.characterInfo[i];
                    if (Counts(ch.character) != ch.isVisible)
                        fails.Append($"\"{Regex.Escape(text)}\" · {i} U+{(int)ch.character:X4}: counted {Counts(ch.character)} · drawn {ch.isVisible}\n");
                }
            }
            Assert.That(fails.ToString(), Is.Empty);

            int Counted(TMP_TextInfo info)
            {
                int n = 0;
                for (int i = 0; i < info.characterCount; i++)
                    if (Counts(info.characterInfo[i].character))
                        n++;
                return n;
            }
            TextMeshProUGUI hidden = Text("AB CD", new Vector2(600f, 160f));
            hidden.maxVisibleCharacters = 1;
            hidden.ForceMeshUpdate();
            Assert.That(Counted(hidden.textInfo), Is.EqualTo(4), "beyond Max Visible Characters — counted");
            TextMeshProUGUI paged = Text("AAAA BBBB CCCC DDDD EEEE FFFF", new Vector2(600f, 160f));
            paged.fontSize = 24f;
            // a page a line: room for two words across and one line down
            Vector2 two = paged.GetPreferredValues("AAAA BBBB");
            ((RectTransform)paged.transform).sizeDelta = new Vector2(two.x + 4f, two.y * 1.5f);
            paged.overflowMode = TextOverflowModes.Page;
            paged.ForceMeshUpdate();
            Assert.That(paged.textInfo.pageCount, Is.GreaterThan(1), "pages");
            int first = Counted(paged.textInfo);
            paged.pageToDisplay = 2;
            paged.ForceMeshUpdate();
            Assert.That(Counted(paged.textInfo), Is.EqualTo(first), "another page — the same count");
            Assert.That(first, Is.EqualTo(24), "every page's letters");
        }
    }
}
