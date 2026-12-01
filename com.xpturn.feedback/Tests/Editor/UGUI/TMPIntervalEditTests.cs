using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using xpTURN.Feedback.Editor;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests.Editor
{
    // the Interval stagger in the editor: the inspector's fields and labels by the mode · Preset JSON by the same rule · a
    // replay carries the play's count
    public sealed class TMPIntervalEditTests
    {
        const string Dir = "Assets/__TMPIntervalTests";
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

        static IEnumerable<TargetItem> Items()
        {
            yield return new TMPCharacterOffsetItem();
            yield return new TMPCharacterScaleItem();
            yield return new TMPCharacterAlphaItem();
        }

        static void SetInterval(TargetItem item, float interval, int characters)
        {
            switch (item)
            {
                case TMPCharacterOffsetItem o:
                    o.m_StaggerMode = TMPStaggerMode.Interval;
                    o.m_Interval = interval;
                    o.m_Characters = characters;
                    break;
                case TMPCharacterScaleItem s:
                    s.m_StaggerMode = TMPStaggerMode.Interval;
                    s.m_Interval = interval;
                    s.m_Characters = characters;
                    break;
                case TMPCharacterAlphaItem a:
                    a.m_StaggerMode = TMPStaggerMode.Interval;
                    a.m_Interval = interval;
                    a.m_Characters = characters;
                    break;
            }
        }

        // ---- the inspector: Stagger under Share, Interval and Characters under Interval, Order under both · the labels ·
        // Preset JSON refuses a field the mode hides, and an Interval item goes there and back

        [Test]
        public void TF34_TheInspectorAndPresetJson()
        {
            foreach (TargetItem item in Items())
            {
                string name = item.GetType().Name;
                Assert.That(ItemRules.Visible(item, "m_Stagger"), Is.True, name + " · Share — Stagger");
                Assert.That(ItemRules.Visible(item, "m_Interval"), Is.False, name + " · Share — no Interval");
                Assert.That(ItemRules.Visible(item, "m_Characters"), Is.False, name + " · Share — no Characters");
                Assert.That(ItemRules.Visible(item, "m_Order"), Is.True, name + " · Share — Order");
                Assert.That(ItemRules.Visible(item, "m_StaggerMode"), Is.True, name + " · the mode");
                SetInterval(item, 0.1f, 7);
                Assert.That(ItemRules.Visible(item, "m_Stagger"), Is.False, name + " · Interval — no Stagger");
                Assert.That(ItemRules.Visible(item, "m_Interval"), Is.True, name + " · Interval — Interval");
                Assert.That(ItemRules.Visible(item, "m_Characters"), Is.True, name + " · Interval — Characters");
                Assert.That(ItemRules.Visible(item, "m_Order"), Is.True, name + " · Interval — Order");
                Assert.That(ItemRules.Label(item, "m_Interval"), Is.EqualTo("Interval (s)"));
                Assert.That(ItemRules.Label(item, "m_Characters"), Is.EqualTo("Characters (sets the length)"));
            }

            AssetDatabase.CreateFolder("Assets", "__TMPIntervalTests");
            const string hidden = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Character Scale/Tween\", \"Interval\": 0.1}]}";
            FeedbackPresetJsonResult refused = FeedbackPresetJson.Import(hidden, Dir + "/Refused.asset");
            Assert.That(refused.Succeeded, Is.False, "Interval under Share is refused");
            Assert.That(refused.ToString(), Does.Contain("Interval"), refused.ToString());

            const string json = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Character Scale/Tween\", \"Stagger Mode\": \"Interval\", \"Interval\": 0.1, \"Characters\": 7}]}";
            FeedbackPresetJsonResult r = FeedbackPresetJson.Import(json, Dir + "/Interval.asset");
            Assert.That(r.Succeeded, Is.True, r.ToString());
            var scale = (TMPCharacterScaleItem)r.Preset.m_Items[0];
            Assert.That(scale.m_StaggerMode, Is.EqualTo(TMPStaggerMode.Interval));
            Assert.That(scale.m_Interval, Is.EqualTo(0.1f));
            Assert.That(scale.m_Characters, Is.EqualTo(7));
            string written = FeedbackPresetJson.Export(r.Preset);
            Assert.That(written, Does.Contain("\"Stagger Mode\": \"Interval\""), written);
            Assert.That(written, Does.Contain("\"Characters\": 7"), written);
            Assert.That(written, Does.Not.Contain("\"Stagger\":"), "a hidden field is not written — " + written);
            FeedbackPresetJsonResult back = FeedbackPresetJson.Import(written, Dir + "/Back.asset");
            Assert.That(back.Succeeded, Is.True, back.ToString());
            var again = (TMPCharacterScaleItem)back.Preset.m_Items[0];
            Assert.That(again.m_StaggerMode, Is.EqualTo(TMPStaggerMode.Interval));
            Assert.That(again.m_Interval, Is.EqualTo(0.1f));
            Assert.That(again.m_Characters, Is.EqualTo(7));
        }

        // ---- a replay (a graph's shadow) carries the count its play read; the shadow prepares no Character item

        [Test]
        public void TF35_AReplayCarriesTheCount()
        {
            if (TMP_Settings.instance == null || TMP_Settings.defaultFontAsset == null)
                Assert.Ignore("TMP Essential Resources are not in the project");
            var canvas = new GameObject("Canvas", typeof(RectTransform));
            m_Made.Add(canvas);
            canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var go = new GameObject("tmp", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(600f, 80f);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = "1234567";
            var item = new TMPCharacterOffsetItem
            {
                m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = t, m_Path = "", m_Anchor = "" },
                m_Motion = new TweenMotion { m_Params = TweenParams.Default },
            };
            item.m_Timing.m_Duration = 0.2f;
            SetInterval(item, 0.1f, 5);
            var p = go.AddComponent<FeedbackPlayer>();
            p.m_Items.Add(item);

            var live = new FeedbackScheduler(ContextKind.Preview);
            m_Schedulers.Add(live);
            var runtime = new PlayerRuntime(p, p.m_Items, p, live, null, false);
            Assert.That(runtime.Binding(0), Is.Not.Null, "a live runtime prepares the item");
            PlaybackHandle h = runtime.Play(PlayArgs.Default.WithSeed(1u), default);
            PlaybackRecord played = runtime.Record(0);
            Assert.That(played.Counts[0], Is.EqualTo(7), "the play's count");
            Assert.That(runtime.GetDuration(h), Is.EqualTo(0.8f).Within(1e-4f), "the play's length");

            FeedbackScheduler dry = SlotGraphModel.DryScheduler(SettingsValues.Load(ContextKind.Test));
            m_Schedulers.Add(dry);
            var shadow = new PlayerRuntime(p, p.m_Items, p, dry, null, false);
            Assert.That(shadow.Binding(0), Is.Null, "a dry runtime prepares no Character item");
            PlaybackHandle copy = shadow.Replay(played);
            Assert.That(shadow.Record(0).Counts[0], Is.EqualTo(7), "the shadow's count");
            Assert.That(shadow.GetDuration(copy), Is.EqualTo(0.8f).Within(1e-4f), "the shadow's length");
            shadow.Release(PlaybackEnd.Stopped);
            runtime.Release(PlaybackEnd.Stopped);
        }
    }
}
