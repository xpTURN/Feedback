using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests.Editor
{
    // a Progress Bar's move curves, on a test scheduler ticked by hand: a Custom ease follows its move's curve — each pair its
    // own, past 1 too · no curve or no keys moves linearly, another ease reads none · a move ends on the value whatever the
    // curve's last key, every built-in ease as before · the settings carry the curves by reference for one move · a bar or
    // a user's settings saved without the curves move linearly
    public sealed class ProgressBarCurveTests
    {
        const float Step = 1f / 60f;
        const string Dir = "Assets/__ProgressBarCurveTests";

        readonly List<Object> m_Made = new List<Object>();
        readonly List<FeedbackScheduler> m_Schedulers = new List<FeedbackScheduler>();

        [TearDown]
        public void TearDown()
        {
            foreach (FeedbackScheduler s in m_Schedulers)
                if (!s.IsShutdown)
                    s.Shutdown();
            m_Schedulers.Clear();
            for (int i = m_Made.Count - 1; i >= 0; i--)
                if (m_Made[i] != null)
                    Object.DestroyImmediate(m_Made[i]);
            m_Made.Clear();
            if (AssetDatabase.IsValidFolder(Dir))
                AssetDatabase.DeleteAsset(Dir);
        }

        FeedbackScheduler Sched()
        {
            var s = new FeedbackScheduler(ContextKind.Test);
            m_Schedulers.Add(s);
            return s;
        }

        GameObject Canvas()
        {
            var go = new GameObject("bar canvas", typeof(RectTransform));
            m_Made.Add(go);
            go.AddComponent<Canvas>();
            return go;
        }

        static ProgressBar Bar(GameObject canvas)
        {
            var root = new GameObject("bar", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            ((RectTransform)root.transform).sizeDelta = new Vector2(200f, 20f);
            RectTransform Child(string name)
            {
                var c = new GameObject(name, typeof(RectTransform));
                c.transform.SetParent(root.transform, false);
                var r = (RectTransform)c.transform;
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = Vector2.zero;
                r.offsetMax = Vector2.zero;
                r.pivot = new Vector2(0f, 0.5f);
                c.AddComponent<Image>();
                return r;
            }
            RectTransform dec = Child("dec"), inc = Child("inc"), fg = Child("fg");
            var bar = root.AddComponent<ProgressBar>();
            bar.m_Foreground = fg;
            bar.m_DelayedDecrease = dec;
            bar.m_DelayedIncrease = inc;
            bar.m_Fill = ProgressBarFill.LocalScale;
            bar.m_From = ScreenSide.Left;
            return bar;
        }

        static int Bits(float v) => BitConverter.SingleToInt32Bits(v);

        static bool NoCurve(AnimationCurve c) => c == null || c.length == 0;

        // one bar's move as the bar runs it — the wait counted down first, then the time; the end on the value; each value kept
        // in a field, as the bar keeps it
        sealed class Expect
        {
            readonly float[] m_Kept = new float[3];
            readonly float m_From, m_To, m_Duration;
            readonly Func<float, float> m_Ease;

            internal Expect(float from, float to, float wait, float duration, Func<float, float> ease)
            {
                m_From = from;
                m_To = to;
                m_Duration = duration;
                m_Ease = ease;
                m_Kept[0] = wait;
                m_Kept[2] = from;
            }

            internal float Shown => m_Kept[2];

            internal void Step(float dt)
            {
                if (m_Kept[0] > 0f)
                {
                    m_Kept[0] -= dt;
                    return;
                }
                m_Kept[1] += dt;
                float t = m_Duration > 0f ? Mathf.Clamp01(m_Kept[1] / m_Duration) : 1f;
                m_Kept[2] = Mathf.LerpUnclamped(m_From, m_To, t >= 1f ? 1f : m_Ease(t));
            }
        }

        static float Linear(float t) => t;
        static Func<float, float> Of(AnimationCurve c) => t => c.Evaluate(t);

        static AnimationCurve Drop() => new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 0.88f), new Keyframe(1f, 1f));
        static AnimationCurve Lag() => new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.6f, 0.12f), new Keyframe(1f, 1f));
        static AnimationCurve Swell() => new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1.1f), new Keyframe(1f, 1f));

        // the bars' values against what the moves give, frame by frame — bit for bit
        static void Run(FeedbackScheduler s, ProgressBar bar, int frames, string phase, List<string> fails, params Expect[] moves)
        {
            for (int f = 0; f < frames; f++)
            {
                s.Tick(Step);
                for (int i = 0; i < moves.Length; i++)
                {
                    if (moves[i] == null)
                        continue;
                    moves[i].Step(Step);
                    if (Bits(bar.ShownOf(i)) != Bits(moves[i].Shown))
                        fails.Add($"{phase} {f} bar {i}: {bar.ShownOf(i):R} (want {moves[i].Shown:R})");
                }
            }
        }

        // ---- a Custom ease follows its move's curve: on a loss the foreground and the increase bar the Move Curve, the decrease
        // bar the Decrease Move Curve after its delay · on a gain the foreground the Increase Move Curve (past 1 and back) after
        // its delay, the decrease bar the Move Curve — the values at each frame the curve's, bit for bit

        [Test]
        public void TF74_ACustomEaseFollowsItsCurve()
        {
            ProgressBar bar = Bar(Canvas());
            FeedbackScheduler s = Sched();
            AnimationCurve drop = Drop(), lag = Lag(), swell = Swell();
            bar.m_MoveDuration = 0.25f;
            bar.m_DecreaseMoveDuration = 0.4f;
            bar.m_IncreaseMoveDuration = 0.3f;
            bar.m_DecreaseDelay = 0.1f;
            bar.m_IncreaseDelay = 0.1f;
            bar.m_MoveEase = bar.m_DecreaseMoveEase = bar.m_IncreaseMoveEase = EaseType.Custom;
            bar.m_MoveCurve = drop;
            bar.m_DecreaseMoveCurve = lag;
            bar.m_IncreaseMoveCurve = swell;
            bar.SetValueImmediate(1f);
            bar.Bind(s);
            var fails = new List<string>();
            bar.SetValue(0.3f);
            Run(s, bar, 50, "loss", fails, new Expect(1f, 0.3f, 0f, 0.25f, Of(drop)), new Expect(1f, 0.3f, 0.1f, 0.4f, Of(lag)), new Expect(1f, 0.3f, 0f, 0.25f, Of(drop)));
            float fg = bar.ShownOf(0), dec = bar.ShownOf(1);
            bar.SetValue(0.9f);
            float highest = 0f;
            var gain = new[] { new Expect(fg, 0.9f, 0.1f, 0.3f, Of(swell)), new Expect(dec, 0.9f, 0f, 0.25f, Of(drop)) };
            for (int f = 0; f < 40; f++)
            {
                Run(s, bar, 1, "gain " + f, fails, gain);
                highest = Mathf.Max(highest, bar.ShownOf(0));
            }
            Assert.That(fails, Is.Empty);
            Assert.That(highest, Is.GreaterThan(0.9f), "the Increase Move Curve past 1 passes the value");
            Assert.That(new[] { bar.ShownOf(0), bar.ShownOf(1), bar.ShownOf(2) }, Is.All.EqualTo(0.9f).Within(1e-6f), "and the moves end on it");
        }

        // ---- no curve or a curve of no keys under Custom moves as Linear, bit for bit · another ease with a curve reads none

        [Test]
        public void TF75_NoCurveMovesLinearly()
        {
            GameObject canvas = Canvas();
            ProgressBar Make(EaseType ease, AnimationCurve curve)
            {
                ProgressBar b = Bar(canvas);
                b.m_MoveEase = b.m_DecreaseMoveEase = b.m_IncreaseMoveEase = ease;
                b.m_MoveCurve = b.m_DecreaseMoveCurve = b.m_IncreaseMoveCurve = curve;
                b.SetValueImmediate(1f);
                return b;
            }
            ProgressBar linear = Make(EaseType.Linear, null), none = Make(EaseType.Custom, null), empty = Make(EaseType.Custom, new AnimationCurve());
            ProgressBar quad = Make(EaseType.QuadIn, null), quadCurve = Make(EaseType.QuadIn, Swell());
            FeedbackScheduler s = Sched();
            var bars = new[] { linear, none, empty, quad, quadCurve };
            foreach (ProgressBar b in bars)
                b.Bind(s);
            var fails = new List<string>();
            int quadDiffers = 0;
            foreach (float to in new[] { 0.3f, 0.8f })
            {
                foreach (ProgressBar b in bars)
                    b.SetValue(to);
                for (int f = 0; f < 70; f++)
                {
                    s.Tick(Step);
                    for (int i = 0; i < 3; i++)
                    {
                        if (Bits(none.ShownOf(i)) != Bits(linear.ShownOf(i)) || Bits(empty.ShownOf(i)) != Bits(linear.ShownOf(i)))
                            fails.Add($"to {to} · {f} bar {i}: no curve {none.ShownOf(i):R} · no keys {empty.ShownOf(i):R} · Linear {linear.ShownOf(i):R}");
                        if (Bits(quadCurve.ShownOf(i)) != Bits(quad.ShownOf(i)))
                            fails.Add($"to {to} · {f} bar {i}: QuadIn with a curve {quadCurve.ShownOf(i):R} · QuadIn {quad.ShownOf(i):R}");
                        if (Bits(quad.ShownOf(i)) != Bits(linear.ShownOf(i)))
                            quadDiffers++;
                    }
                }
            }
            Assert.That(fails, Is.Empty);
            Assert.That(quadDiffers, Is.GreaterThan(0), "QuadIn is not Linear — the comparison sees an ease");
        }

        // ---- a move ends on the value: a curve whose last key is 0.9 ends where a Linear bar ends, and the move ends · every
        // ease — the built-in ones and Custom — ends there too, down and up

        [Test]
        public void TF76_AMoveEndsOnTheValue()
        {
            GameObject canvas = Canvas();
            var short_ = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 0.9f));
            var eases = (EaseType[])Enum.GetValues(typeof(EaseType));
            var bars = new List<ProgressBar>();
            ProgressBar linear = Bar(canvas), curve = Bar(canvas);
            curve.m_MoveEase = curve.m_DecreaseMoveEase = curve.m_IncreaseMoveEase = EaseType.Custom;
            curve.m_MoveCurve = curve.m_DecreaseMoveCurve = curve.m_IncreaseMoveCurve = short_;
            bars.Add(linear);
            bars.Add(curve);
            foreach (EaseType e in eases)
            {
                ProgressBar b = Bar(canvas);
                b.m_MoveEase = b.m_DecreaseMoveEase = b.m_IncreaseMoveEase = e;
                bars.Add(b);
            }
            FeedbackScheduler s = Sched();
            foreach (ProgressBar b in bars)
            {
                b.SetValueImmediate(1f);
                b.Bind(s);
            }
            int ended = 0;
            curve.MoveEnded += _ => ended++;
            var fails = new List<string>();
            foreach (float to in new[] { 0.35f, 0.75f })
            {
                foreach (ProgressBar b in bars)
                    b.SetValue(to);
                for (int f = 0; f < 90; f++)
                    s.Tick(Step);
                for (int k = 1; k < bars.Count; k++)
                    for (int i = 0; i < 3; i++)
                        if (Bits(bars[k].ShownOf(i)) != Bits(linear.ShownOf(i)))
                            fails.Add($"to {to} · {(k == 1 ? "the 0.9 curve" : eases[k - 2].ToString())} bar {i}: {bars[k].ShownOf(i):R} (Linear {linear.ShownOf(i):R})");
            }
            Assert.That(eases.Length, Is.EqualTo(33), "the eases");
            Assert.That(fails, Is.Empty);
            Assert.That(linear.ShownOf(0), Is.EqualTo(0.75f).Within(1e-6f), "on the value");
            Assert.That(ended, Is.EqualTo(2), "the curve's moves ended");
        }

        // ---- the settings carry the curves: read and written as the same curves · Default and default have none, a new bar
        // either none or no keys · SetValue with settings follows their curve for that move only, the fields kept

        [Test]
        public void TF77_TheSettingsCarryTheCurves()
        {
            Assert.That(new[] { ProgressBarSettings.Default.MoveCurve, ProgressBarSettings.Default.DecreaseMoveCurve, ProgressBarSettings.Default.IncreaseMoveCurve }, Is.All.Null, "Default — no curves");
            ProgressBarSettings none = default;
            Assert.That(new[] { none.MoveCurve, none.DecreaseMoveCurve, none.IncreaseMoveCurve }, Is.All.Null, "default — no curves");
            ProgressBar fresh = Bar(Canvas());
            ProgressBarSettings f0 = fresh.Settings;
            Assert.That(NoCurve(f0.MoveCurve) && NoCurve(f0.DecreaseMoveCurve) && NoCurve(f0.IncreaseMoveCurve), Is.True, "a new bar — no curve or no keys");

            AnimationCurve drop = Drop(), lag = Lag(), swell = Swell();
            ProgressBar bar = Bar(Canvas());
            ProgressBarSettings with = ProgressBarSettings.Default;
            with.MoveCurve = drop;
            with.DecreaseMoveCurve = lag;
            with.IncreaseMoveCurve = swell;
            bar.Settings = with;
            ProgressBarSettings read = bar.Settings;
            Assert.That(read.MoveCurve, Is.SameAs(drop));
            Assert.That(read.DecreaseMoveCurve, Is.SameAs(lag));
            Assert.That(read.IncreaseMoveCurve, Is.SameAs(swell));
            Assert.That(bar.m_MoveCurve, Is.SameAs(drop), "the fields");
            Assert.That(bar.m_DecreaseMoveCurve, Is.SameAs(lag), "the fields");
            Assert.That(bar.m_IncreaseMoveCurve, Is.SameAs(swell), "the fields");
            bar.Settings = ProgressBarSettings.Default;
            Assert.That(new[] { bar.m_MoveCurve, bar.m_DecreaseMoveCurve, bar.m_IncreaseMoveCurve }, Is.All.Null, "written back to none");

            FeedbackScheduler s = Sched();
            bar.SetValueImmediate(1f);
            bar.Bind(s);
            ProgressBarSettings hit = ProgressBarSettings.Default;
            hit.MoveEase = EaseType.Custom;
            hit.MoveCurve = swell;
            hit.DecreaseMoveEase = EaseType.Custom;
            hit.DecreaseMoveCurve = drop;
            hit.DecreaseDelay = 0.1f;
            var fails = new List<string>();
            bar.SetValue(0.4f, hit);
            Run(s, bar, 50, "with settings", fails, new Expect(1f, 0.4f, 0f, 0.25f, Of(swell)), new Expect(1f, 0.4f, 0.1f, 0.25f, Of(drop)));
            Assert.That((bar.m_MoveEase, bar.m_MoveCurve, bar.m_DecreaseMoveCurve), Is.EqualTo((EaseType.Linear, (AnimationCurve)null, (AnimationCurve)null)), "the fields stay");
            float fg = bar.ShownOf(0);
            bar.SetValue(0.1f);
            Run(s, bar, 30, "the next move", fails, new Expect(fg, 0.1f, 0f, 0.25f, Linear));
            Assert.That(fails, Is.Empty);
        }

        // ---- a bar and a user's settings saved without the curves — a scene and a prefab written now with Custom eases and
        // curves, the curves taken out of the files and read again: no curve or no keys, the other fields as saved — and they
        // move as a Linear bar, bit for bit

        static readonly string[] s_Curves = { "m_MoveCurve", "m_DecreaseMoveCurve", "m_IncreaseMoveCurve", "MoveCurve", "DecreaseMoveCurve", "IncreaseMoveCurve" };

        // a field's line and the block under it (a curve is written on the lines below its name)
        static string TakeOut(string yaml, string field, out int taken)
        {
            string[] lines = yaml.Split('\n');
            var kept = new StringBuilder();
            taken = 0;
            var key = new Regex("^([ \\t]*)" + field + ":");
            for (int i = 0; i < lines.Length; i++)
            {
                Match m = key.Match(lines[i]);
                if (m.Success)
                {
                    taken++;
                    int indent = m.Groups[1].Value.Length;
                    while (i + 1 < lines.Length && lines[i + 1].Length > 0 && Indent(lines[i + 1]) > indent)
                        i++;
                    continue;
                }
                kept.Append(lines[i]);
                if (i + 1 < lines.Length)
                    kept.Append('\n');
            }
            return kept.ToString();
        }

        static int Indent(string line)
        {
            int n = 0;
            while (n < line.Length && (line[n] == ' ' || line[n] == '\t'))
                n++;
            // a list's dash under a key is a step deeper than the key
            return n < line.Length && line[n] == '-' ? n + 1 : n;
        }

        static Type HolderType() => Type.GetType("xpTURN.Feedback.Tests.ProgressBarSettingsHolder, xpTURN.Feedback.Tests.UGUI");

        [Test]
        public void TF78_SavedBarsAndSettingsMoveLinearly()
        {
            Type holderType = HolderType();
            Assert.That(holderType, Is.Not.Null, "the settings holder");
            FieldInfo held = holderType.GetField("m_Settings");
            AssetDatabase.CreateFolder("Assets", "__ProgressBarCurveTests");
            string scenePath = Dir + "/Saved.unity", prefabPath = Dir + "/Saved.prefab";
            Scene active = SceneManager.GetActiveScene();
            File.WriteAllText(Path.GetFullPath(scenePath), "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
            AssetDatabase.ImportAsset(scenePath, ImportAssetOptions.ForceUpdate);
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                var canvas = new GameObject("saved canvas", typeof(RectTransform));
                canvas.AddComponent<Canvas>();
                SceneManager.MoveGameObjectToScene(canvas, scene);
                ProgressBar bar = Bar(canvas);
                bar.m_MoveEase = bar.m_DecreaseMoveEase = bar.m_IncreaseMoveEase = EaseType.Custom;
                bar.m_MoveCurve = Drop();
                bar.m_DecreaseMoveCurve = Lag();
                bar.m_IncreaseMoveCurve = Swell();
                bar.m_MoveDuration = 0.3f;
                Component holder = canvas.AddComponent(holderType);
                ProgressBarSettings settings = ProgressBarSettings.Default;
                settings.MoveEase = settings.DecreaseMoveEase = EaseType.Custom;
                settings.MoveCurve = Drop();
                settings.DecreaseMoveCurve = Lag();
                settings.DecreaseDelay = 0.77f;
                held.SetValue(holder, settings);
                Assert.That(PrefabUtility.SaveAsPrefabAsset(canvas, prefabPath), Is.Not.Null);
                Assert.That(EditorSceneManager.SaveScene(scene), Is.True);
                EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.SaveAssets();

                foreach (string path in new[] { scenePath, prefabPath })
                {
                    string yaml = File.ReadAllText(Path.GetFullPath(path));
                    foreach (string field in s_Curves)
                    {
                        yaml = TakeOut(yaml, field, out int n);
                        Assert.That(n, Is.EqualTo(1), $"{path} · {field} saved once");
                    }
                    File.WriteAllText(Path.GetFullPath(path), yaml);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }

                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                ProgressBar fromScene = null;
                Component holderFromScene = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    fromScene ??= root.GetComponentInChildren<ProgressBar>(true);
                    holderFromScene ??= root.GetComponentInChildren(holderType, true);
                }
                var copy = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
                m_Made.Add(copy);
                ProgressBar fromPrefab = copy.GetComponentInChildren<ProgressBar>(true);
                var readSettings = new[] { (ProgressBarSettings)held.GetValue(holderFromScene), (ProgressBarSettings)held.GetValue(copy.GetComponent(holderType)) };

                Assert.That(fromScene, Is.Not.Null);
                Assert.That(fromScene, Is.Not.SameAs(bar), "read from the file");
                foreach (ProgressBar b in new[] { fromScene, fromPrefab })
                    Assert.That(NoCurve(b.m_MoveCurve) && NoCurve(b.m_DecreaseMoveCurve) && NoCurve(b.m_IncreaseMoveCurve), Is.True, b.name + " — no curve or no keys");
                foreach (ProgressBar b in new[] { fromScene, fromPrefab })
                    Assert.That((b.m_MoveEase, b.m_IncreaseMoveEase, b.m_MoveDuration), Is.EqualTo((EaseType.Custom, EaseType.Custom, 0.3f)), "the other fields as saved");
                foreach (ProgressBarSettings r in readSettings)
                {
                    Assert.That(NoCurve(r.MoveCurve) && NoCurve(r.DecreaseMoveCurve) && NoCurve(r.IncreaseMoveCurve), Is.True, "the settings — no curve or no keys");
                    Assert.That((r.MoveEase, r.DecreaseMoveEase, r.DecreaseDelay), Is.EqualTo((EaseType.Custom, EaseType.Custom, 0.77f)), "the settings' other fields as saved");
                }

                GameObject canvasNow = Canvas();
                ProgressBar linear = Bar(canvasNow), linearShort = Bar(canvasNow), bySettings = Bar(canvasNow);
                linear.m_MoveDuration = 0.3f;
                FeedbackScheduler s = Sched();
                var bars = new[] { linear, linearShort, fromScene, fromPrefab, bySettings };
                foreach (ProgressBar b in bars)
                {
                    b.SetValueImmediate(1f);
                    b.Bind(s);
                }
                var fails = new List<string>();
                foreach (float to in new[] { 0.3f, 0.8f })
                {
                    linear.SetValue(to);
                    fromScene.SetValue(to);
                    fromPrefab.SetValue(to);
                    linearShort.SetValue(to, LinearOf(readSettings[0]));
                    bySettings.SetValue(to, readSettings[0]);
                    for (int f = 0; f < 90; f++)
                    {
                        s.Tick(Step);
                        for (int i = 0; i < 3; i++)
                        {
                            if (Bits(fromScene.ShownOf(i)) != Bits(linear.ShownOf(i)) || Bits(fromPrefab.ShownOf(i)) != Bits(linear.ShownOf(i)))
                                fails.Add($"to {to} · {f} bar {i}: scene {fromScene.ShownOf(i):R} · prefab {fromPrefab.ShownOf(i):R} · Linear {linear.ShownOf(i):R}");
                            if (Bits(bySettings.ShownOf(i)) != Bits(linearShort.ShownOf(i)))
                                fails.Add($"to {to} · {f} bar {i}: the saved settings {bySettings.ShownOf(i):R} · Linear {linearShort.ShownOf(i):R}");
                        }
                    }
                }
                Assert.That(fails, Is.Empty);
            }
            finally
            {
                if (active.IsValid())
                    SceneManager.SetActiveScene(active);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        static ProgressBarSettings LinearOf(ProgressBarSettings s)
        {
            s.MoveEase = s.DecreaseMoveEase = s.IncreaseMoveEase = EaseType.Linear;
            s.MoveCurve = s.DecreaseMoveCurve = s.IncreaseMoveCurve = null;
            return s;
        }
    }
}
