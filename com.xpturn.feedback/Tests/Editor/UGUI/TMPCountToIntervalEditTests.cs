using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using xpTURN.Feedback.Editor;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests.Editor
{
    // a Count To's Update Interval in the editor and on disk: the field in the body with its label · Preset JSON's key there and
    // back, the default left out, below 0 refused · a Count To saved without it — a preset, a prefab and a prefab's instance in
    // a scene — reads 0 and keeps what was saved · the graph's line steps as the play does, and a followed play's record keeps
    // to it
    public sealed class TMPCountToIntervalEditTests
    {
        const string Dir = "Assets/__TMPCountToIntervalTests";
        const string Label = "Update Interval (s · 0 = every frame)";
        readonly List<Object> m_Made = new List<Object>();
        readonly List<FeedbackScheduler> m_Schedulers = new List<FeedbackScheduler>();
        readonly List<View> m_Views = new List<View>();

        [SetUp]
        public void SetUp()
        {
            PlayerRuntime.ResetSession();
            PlayModeEdits.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (View v in m_Views)
                RecordWatch.Remove(v);
            m_Views.Clear();
            foreach (Object o in m_Made)
                if (o is GameObject go && go != null && go.TryGetComponent(out FeedbackPlayer p))
                    p.ReleaseRuntime();
            foreach (Object o in m_Made)
                if (o != null)
                    Object.DestroyImmediate(o);
            m_Made.Clear();
            foreach (FeedbackScheduler s in m_Schedulers)
                if (!s.IsShutdown)
                    s.Shutdown();
            m_Schedulers.Clear();
            PlayModeEdits.Clear();
            if (AssetDatabase.IsValidFolder(Dir))
                AssetDatabase.DeleteAsset(Dir);
        }

        static TMPCountToItem Count(float interval, double from = 0) => new TMPCountToItem
        {
            m_From = from, m_To = 100, m_Format = "{0:0}", m_UpdateInterval = interval, m_Motion = new TweenMotion { m_Params = TweenParams.Default },
        };

        // ---- the field in the body (not the advanced half) with its label · Preset JSON's "Update Interval" in and out — 0
        // left out — and below 0 refused

        [Test]
        public void TF135_TheInspectorAndPresetJson()
        {
            var count = new TMPCountToItem();
            Assert.That(count.m_UpdateInterval, Is.EqualTo(0f), "a new Count To counts every frame");
            Assert.That(ItemRules.Visible(count, "m_UpdateInterval"), Is.True);
            Assert.That(ItemRules.Advanced("m_UpdateInterval"), Is.False, "in the body");
            Assert.That(ItemRules.Label(count, "m_UpdateInterval"), Is.EqualTo(Label));
            Assert.That(ItemRules.FieldLabel(count, "m_UpdateInterval"), Is.EqualTo(Label));

            AssetDatabase.CreateFolder("Assets", "__TMPCountToIntervalTests");
            const string json = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Count To/Tween\", \"Update Interval\": 0.05},"
                + " {\"Feedback\": \"TMP/Count To/Tween\"}]}";
            FeedbackPresetJsonResult r = FeedbackPresetJson.Import(json, Dir + "/Interval.asset");
            Assert.That(r.Succeeded, Is.True, r.ToString());
            string written = FeedbackPresetJson.Export(r.Preset);
            Assert.That(Regex.Matches(written, "\"Update Interval\"").Count, Is.EqualTo(1), "written for the first only — " + written);
            FeedbackPresetJsonResult back = FeedbackPresetJson.Import(written, Dir + "/Back.asset");
            Assert.That(back.Succeeded, Is.True, back.ToString());
            foreach (FeedbackPreset preset in new[] { r.Preset, back.Preset })
            {
                Assert.That(((TMPCountToItem)preset.m_Items[0]).m_UpdateInterval, Is.EqualTo(0.05f), written);
                Assert.That(((TMPCountToItem)preset.m_Items[1]).m_UpdateInterval, Is.EqualTo(0f), written);
            }

            const string below = "{\"Format\": 1, \"Items\": [{\"Feedback\": \"TMP/Count To/Tween\", \"Update Interval\": -0.1}]}";
            FeedbackPresetJsonResult refused = FeedbackPresetJson.Import(below, Dir + "/Refused.asset");
            Assert.That(refused.Succeeded, Is.False, "below 0 is refused");
            Assert.That(refused.ToString(), Does.Contain("Update Interval"), refused.ToString());
        }

        // ---- a Count To saved without the field — a preset, a prefab and its instance in a scene (From overridden), written
        // now with an interval, that line taken out of each file and read again: 0, the rest as saved

        [Test]
        public void TF136_SavedCountsReadNoInterval()
        {
            AssetDatabase.CreateFolder("Assets", "__TMPCountToIntervalTests");
            string presetPath = Dir + "/Saved.asset", prefabPath = Dir + "/Saved.prefab", scenePath = Dir + "/Saved.unity";
            var preset = ScriptableObject.CreateInstance<FeedbackPreset>();
            preset.m_Items.Add(Count(0.05f, 3));
            AssetDatabase.CreateAsset(preset, presetPath);
            var go = new GameObject("saved");
            m_Made.Add(go);
            go.AddComponent<FeedbackPlayer>().m_Items.Add(Count(0.1f, 4));
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Assert.That(prefab, Is.Not.Null);

            Scene active = SceneManager.GetActiveScene();
            File.WriteAllText(Path.GetFullPath(scenePath), "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
            AssetDatabase.ImportAsset(scenePath, ImportAssetOptions.ForceUpdate);
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var so = new SerializedObject(instance.GetComponent<FeedbackPlayer>());
                SerializedProperty first = so.FindProperty("m_Items").GetArrayElementAtIndex(0);
                first.FindPropertyRelative("m_From").doubleValue = 5;
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(EditorSceneManager.SaveScene(scene), Is.True);
                EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.SaveAssets();

                var line = new Regex("(?m)^[ \\t]*m_UpdateInterval:[^\\n]*\\n");
                foreach (string path in new[] { presetPath, prefabPath, scenePath })
                {
                    string yaml = File.ReadAllText(Path.GetFullPath(path));
                    Assert.That(line.Matches(yaml).Count, Is.EqualTo(path == scenePath ? 0 : 1), path + " — the field's lines");
                    File.WriteAllText(Path.GetFullPath(path), line.Replace(yaml, ""));
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }

                var readPreset = (TMPCountToItem)AssetDatabase.LoadAssetAtPath<FeedbackPreset>(presetPath).m_Items[0];
                Assert.That((readPreset.m_From, readPreset.m_UpdateInterval), Is.EqualTo((3.0, 0f)), "the preset");
                var readPrefab = (TMPCountToItem)AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<FeedbackPlayer>().m_Items[0];
                Assert.That((readPrefab.m_From, readPrefab.m_UpdateInterval), Is.EqualTo((4.0, 0f)), "the prefab");
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                FeedbackPlayer read = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                    read ??= root.GetComponentInChildren<FeedbackPlayer>(true);
                Assert.That(read, Is.Not.Null);
                var readInstance = (TMPCountToItem)read.m_Items[0];
                Assert.That((readInstance.m_From, readInstance.m_UpdateInterval), Is.EqualTo((5.0, 0f)), "the instance — its From override kept, the prefab's 0 read");
            }
            finally
            {
                if (active.IsValid())
                    SceneManager.SetActiveScene(active);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        // a graph's stand-in: the item series the watch feeds
        sealed class View : IRecordView
        {
            internal FeedbackPlayer P;
            internal ItemGraphModel Item;
            internal readonly RecordSeries Series = new RecordSeries();
            internal RecordFollow Follow;

            public FeedbackPlayer Player => P;

            public Object Owner => P;

            public void Began(RecordFollow follow)
            {
                Follow = follow;
                Series.Clear();
            }

            public void Framed(RecordFollow follow)
            {
                if (Item != null)
                    Series.Item(Item, follow, 0, 0);
            }

            internal RecordRing Ring => Series.Ring;

            internal int ComparedCount => Enumerable.Range(0, Ring.Count).Count(i => Ring.Compared(i, out _));
        }

        static int Bits(float v) => BitConverter.SingleToInt32Bits(v);

        static float ValueAt(MotionEvaluator e, long micros)
        {
            var state = new MotionState();
            e.Begin(ref state, Vector4.zero, new MotionBegin { Intensity = 1f });
            var time = new MotionTime(Mathf.Clamp01((float)(micros / 233000.0)), micros / 1e6);
            e.Evaluate(in state, in time, out MotionSample sample);
            return sample.Value.x;
        }

        // ---- the graph: the line of a Count To with an interval of 0.05 holds the value of the last boundary — 0.03 s the
        // start's, 0.12 s the T of 100 ms, 0.232 s the T of 200 ms, the end 1 — the evaluator the play prepares is the line's
        // kind · a followed play's record keeps to its line (no difference marked)

        [Test]
        public void TF137_TheGraphSteps()
        {
            if (TMP_Settings.instance == null || TMP_Settings.defaultFontAsset == null)
                Assert.Ignore("TMP Essential Resources are not in the project");
            var canvas = new GameObject("Canvas", typeof(RectTransform));
            m_Made.Add(canvas);
            canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var go = new GameObject("tmp", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(400f, 80f);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = "Score";
            TMPCountToItem item = Count(0.05f);
            item.m_To = 12345;
            item.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = t, m_Path = "", m_Anchor = "" };
            TweenParams tp = TweenParams.Default;
            tp.m_To = Vector4.one;
            tp.m_Ease = Ease.Of(EaseType.Linear);
            item.m_Motion = new TweenMotion { m_Params = tp };
            item.m_Timing.m_Duration = 0.233f;

            var channels = new List<GraphChannel>();
            FeedbackImplementations.Create(item).Describe(channels);
            Assert.That(channels.Count, Is.EqualTo(1));
            MotionEvaluator line = channels[0].Evaluator;
            Assert.That(line, Is.TypeOf<SteppedEvaluator>(), "the line's evaluator");
            Assert.That(Bits(ValueAt(line, 30000)), Is.EqualTo(Bits(0f)), "0.03 s");
            Assert.That(Bits(ValueAt(line, 120000)), Is.EqualTo(Bits((float)(100000 / 233000.0))), "0.12 s");
            Assert.That(Bits(ValueAt(line, 232000)), Is.EqualTo(Bits((float)(200000 / 233000.0))), "0.232 s");
            Assert.That(Bits(ValueAt(line, 233000)), Is.EqualTo(Bits(1f)), "the end");

            var p = go.AddComponent<FeedbackPlayer>();
            p.m_Items.Add(item);
            var s = new FeedbackScheduler(ContextKind.Test);
            m_Schedulers.Add(s);
            s.Context.UseSettings(SettingsValues.Load(ContextKind.Test));
            p.Bind(s);
            p.EnsureRuntime();
            var v = new View { P = p };
            RecordWatch.Add(v);
            m_Views.Add(v);
            p.Play(PlayArgs.Default.WithSeed(13u));
            Assert.That(((ValueTargetBinding<float, FloatOps>)p.Runtime.Binding(0)).PreparedEvaluator, Is.TypeOf<SteppedEvaluator>(), "the play's evaluator");
            Vector4? start = null;
            int k = v.Follow.ProgramItem(0);
            if (k >= 0 && v.Follow.Live.Binding(k) != null && v.Follow.Live.Binding(k).TryGetStartValue(v.Follow.Record, out Vector4 sv))
                start = sv;
            v.Item = ItemGraphModel.Build(p.m_Items, 0, p, p, new GraphInputs(1f, 1u, false, false, false), 0, 200, start, v.Follow);
            for (int n = 0; n < 20; n++)
            {
                s.RunRevert();
                s.RunUpdate(new FrameTime(1f / 60f, 1f / 60f));
                s.RunLateApply();
            }
            Assert.That(v.Ring.Count, Is.GreaterThan(10));
            Assert.That(v.ComparedCount, Is.GreaterThan(5));
            Assert.That(v.Ring.Differs, Is.False, "the record against its line");
        }
    }
}
