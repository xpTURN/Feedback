using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using xpTURN.Feedback.Editor;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests.Editor
{
    // a play's value: PlayArgs keeps it through every copy · Play refuses one that is not finite · a play's record, a graph's
    // copy and its shadow carry it · the inspector and Preset JSON for To Source and Pass The Value · items saved without the
    // fields added since read their defaults
    public sealed class PlayValueTests
    {
        const string Dir = "Assets/__PlayValueTests";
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

        FeedbackPlayer Host()
        {
            var go = new GameObject("host");
            m_Made.Add(go);
            var item = new PositionItem
            {
                m_Target = new TargetRef { m_Mode = TargetRefMode.Self, m_Path = "", m_Anchor = "" },
                m_Motion = new TweenMotion { m_Params = TweenParams.Default },
            };
            item.m_Timing.m_Duration = 0.5f;
            var p = go.AddComponent<FeedbackPlayer>();
            p.m_Items.Add(item);
            return p;
        }

        PlayerRuntime Runtime(FeedbackPlayer p)
        {
            var scheduler = new FeedbackScheduler(ContextKind.Preview);
            m_Schedulers.Add(scheduler);
            return new PlayerRuntime(p, p.m_Items, p, scheduler, null, false);
        }

        // ---- the value: none by default · every copy keeps it, public and internal · it leaves the other arguments alone

        [Test]
        public void TF17_AValueThroughEveryCopy()
        {
            Assert.That(PlayArgs.Default.HasValue, Is.False, "none by default");
            PlayArgs a = PlayArgs.Default.WithValue(12.5);
            Assert.That(a.HasValue, Is.True);
            Assert.That(a.Value, Is.EqualTo(12.5));
            var copies = new (string, Func<PlayArgs, PlayArgs>)[]
            {
                ("intensity", x => x.WithIntensity(2f)), ("seed", x => x.WithSeed(3u)), ("position", x => x.WithPosition(Vector3.one)),
                ("direction", x => x.WithDirection(PlayerDirection.Backward)), ("listener", x => x.WithListener(null)), ("preset", x => x.WithPreset(null)),
                ("player list", x => x.WithPlayerList()), ("variant", x => x.WithVariant("k")), ("unconditional", x => x.WithUnconditional()),
                ("driven", x => x.WithDriven()),
            };
            foreach ((string name, Func<PlayArgs, PlayArgs> copy) in copies)
            {
                PlayArgs b = copy(a);
                Assert.That(b.HasValue && b.Value == 12.5, Is.True, name + " keeps the value");
            }
            PlayArgs c = PlayArgs.Default.WithIntensity(2f).WithSeed(3u).WithPosition(Vector3.one).WithDirection(PlayerDirection.Backward).WithVariant("k").WithValue(-4);
            Assert.That(c.Intensity, Is.EqualTo(2f));
            Assert.That(c.HasSeed && c.Seed == 3u, Is.True);
            Assert.That(c.HasPosition && c.Position == Vector3.one, Is.True);
            Assert.That(c.HasDirection && c.Direction == PlayerDirection.Backward, Is.True);
            Assert.That(c.VariantKey, Is.EqualTo("k"));
            Assert.That(c.Value, Is.EqualTo(-4.0));
        }

        // ---- a value that is not finite is refused with a warning, once per player; a large finite one is taken

        [Test]
        public void TF51_ANonFiniteValueIsRefused()
        {
            foreach (double v in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                PlayerRuntime runtime = Runtime(Host());
                LogAssert.Expect(LogType.Warning, new Regex("value"));
                Assert.That(runtime.Play(PlayArgs.Default.WithValue(v), default), Is.EqualTo(default(PlaybackHandle)), v + " refused");
                runtime.Release(PlaybackEnd.Stopped);
            }
            PlayerRuntime taken = Runtime(Host());
            Assert.That(taken.Play(PlayArgs.Default.WithValue(1e30), default), Is.Not.EqualTo(default(PlaybackHandle)), "a large finite value");
            Assert.That(taken.Record(0).HasValue && taken.Record(0).Value == 1e30, Is.True, "the play's record holds it");
            taken.Release(PlaybackEnd.Stopped);
        }

        // ---- a graph's copy of a play and its shadow carry the value

        [Test]
        public void TF17c_AShadowAndTheGraphsCopyCarryTheValue()
        {
            FeedbackPlayer p = Host();
            PlayerRuntime live = Runtime(p);
            Assert.That(live.Play(PlayArgs.Default.WithValue(7.5).WithSeed(1u), default), Is.Not.EqualTo(default(PlaybackHandle)));
            Assert.That(live.Record(0).HasValue && live.Record(0).Value == 7.5, Is.True, "the play's record");
            var follow = new RecordFollow(p, p);
            follow.Begin(live, 0);
            try
            {
                Assert.That(follow.Copy.HasValue && follow.Copy.Value == 7.5, Is.True, "the graph's copy");
                Assert.That(follow.Shadow, Is.Not.Null, "the shadow");
                PlaybackRecord shadow = follow.Shadow.Record(follow.ShadowRecord);
                Assert.That(shadow.HasValue && shadow.Value == 7.5, Is.True, "the shadow's record");
            }
            finally
            {
                follow.Drop();
                live.Release(PlaybackEnd.Stopped);
            }
        }

        // ---- the inspector: To Source shown · To renamed under Play Value (the Tween's own To keeps its name) · Pass The Value ·
        // Preset JSON both ways

        [Test]
        public void TF53_TheInspectorAndPresetJson()
        {
            var count = new TMPCountToItem();
            Assert.That(ItemRules.Visible(count, "m_ToSource"), Is.True, "To Source");
            Assert.That(ItemRules.FieldLabel(count, "m_To"), Is.Null, "Field — To");
            count.m_ToSource = TMPCountSource.PlayValue;
            Assert.That(ItemRules.FieldLabel(count, "m_To"), Is.EqualTo("To (without a play value)"));
            Assert.That(ItemRules.Label(count, "m_To"), Is.Null, "the Tween's own To keeps its name");
            var play = new PlayPlayerItem();
            Assert.That(play.m_Play.m_PassValue, Is.True, "Pass The Value on by default");
            Assert.That(ItemRules.Visible(play, "m_Play.m_PassValue"), Is.True);
            Assert.That(ItemRules.Label(play, "m_Play.m_PassValue"), Is.EqualTo("Pass The Value"));

            AssetDatabase.CreateFolder("Assets", "__PlayValueTests");
            const string json = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Count To/Tween\", \"To Source\": \"Play Value\"},"
                + " {\"Feedback\": \"Flow/Play Player\", \"Play\": {\"Pass Value\": false}}]}";
            FeedbackPresetJsonResult r = FeedbackPresetJson.Import(json, Dir + "/Value.asset");
            Assert.That(r.Succeeded, Is.True, r.ToString());
            string written = FeedbackPresetJson.Export(r.Preset);
            FeedbackPresetJsonResult back = FeedbackPresetJson.Import(written, Dir + "/Back.asset");
            Assert.That(back.Succeeded, Is.True, back.ToString());
            foreach (FeedbackPreset preset in new[] { r.Preset, back.Preset })
            {
                Assert.That(((TMPCountToItem)preset.m_Items[0]).m_ToSource, Is.EqualTo(TMPCountSource.PlayValue), written);
                Assert.That(((PlayPlayerItem)preset.m_Items[1]).m_Play.m_PassValue, Is.False, written);
            }
        }

        // ---- items saved without the fields added since — a preset written now, those lines taken out of its file and the file
        // read again: each field reads its default (Pass The Value on · To Source Field · a Character Scale's centre pivot,
        // Share, 0.05 s, 5 characters)

        static readonly string[] s_Added = { "m_PassValue", "m_ToSource", "m_Pivot", "m_StaggerMode", "m_Interval", "m_Characters" };

        [Test]
        public void TF54_SavedItemsReadTheirNewFieldsDefaults()
        {
            AssetDatabase.CreateFolder("Assets", "__PlayValueTests");
            string path = Dir + "/Saved.asset";
            var preset = ScriptableObject.CreateInstance<FeedbackPreset>();
            var play = new PlayPlayerItem();
            play.m_Play.m_PassValue = false;
            preset.m_Items.Add(play);
            preset.m_Items.Add(new TMPCountToItem { m_ToSource = TMPCountSource.PlayValue });
            preset.m_Items.Add(new TMPCharacterScaleItem
            {
                m_Pivot = Vector2.zero, m_StaggerMode = TMPStaggerMode.Interval, m_Interval = 0.2f, m_Characters = 9,
            });
            AssetDatabase.CreateAsset(preset, path);
            AssetDatabase.SaveAssets();
            Resources.UnloadAsset(preset);
            string yaml = File.ReadAllText(path);
            int taken = 0;
            foreach (string field in s_Added)
            {
                var line = new Regex("(?m)^[ \\t]*" + field + ":[^\\n]*\\n");
                int n = line.Matches(yaml).Count;
                Assert.That(n, Is.GreaterThan(0), field + " was saved");
                taken += n;
                yaml = line.Replace(yaml, "");
            }
            Assert.That(taken, Is.EqualTo(s_Added.Length), "one line each");
            File.WriteAllText(path, yaml);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var read = AssetDatabase.LoadAssetAtPath<FeedbackPreset>(path);
            Assert.That(read, Is.Not.Null);
            Assert.That(((PlayPlayerItem)read.m_Items[0]).m_Play.m_PassValue, Is.True, "Pass The Value — on");
            Assert.That(((TMPCountToItem)read.m_Items[1]).m_ToSource, Is.EqualTo(TMPCountSource.Field), "To Source — Field");
            var scale = (TMPCharacterScaleItem)read.m_Items[2];
            Assert.That(scale.m_Pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)), "the pivot — the centre");
            Assert.That(scale.m_StaggerMode, Is.EqualTo(TMPStaggerMode.Share), "Share");
            Assert.That(scale.m_Interval, Is.EqualTo(0.05f), "the interval");
            Assert.That(scale.m_Characters, Is.EqualTo(5), "the characters");
        }
    }
}
