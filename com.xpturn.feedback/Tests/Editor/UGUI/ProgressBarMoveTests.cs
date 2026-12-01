using System;
using System.Collections.Generic;
using System.IO;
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
    // a Progress Bar's moves, on a test scheduler ticked by hand: each move paired with its delay — the moves made at once, the
    // decrease bar's after Decrease Delay, the foreground's after Increase Delay — with its own time and ease · a new bar moves
    // as before, bit for bit · a move keeps the time and ease it started with · an ease past its end · the settings of one
    // move · the clock on the game's base scale · a bar saved without the fields reads their defaults
    public sealed class ProgressBarMoveTests
    {
        const float Step = 1f / 60f;
        const string ScenePath = "Assets/ProgressBarMoveTests.unity";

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
            if (File.Exists(Path.GetFullPath(ScenePath)))
                AssetDatabase.DeleteAsset(ScenePath);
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

        // one bar's move as the bar runs it — the wait counted down first, then the time; each value kept in a field, as the bar
        // keeps it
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

            internal float Step(float dt)
            {
                if (m_Kept[0] > 0f)
                {
                    m_Kept[0] -= dt;
                    return m_Kept[2];
                }
                m_Kept[1] += dt;
                float t = m_Duration > 0f ? Mathf.Clamp01(m_Kept[1] / m_Duration) : 1f;
                m_Kept[2] = Mathf.LerpUnclamped(m_From, m_To, m_Ease(t));
                return m_Kept[2];
            }
        }

        static float Linear(float t) => t;
        static float QuadIn(float t) => t * t;
        static float QuadOut(float t) => 1f - (1f - t) * (1f - t);
        static float SineIn(float t) => 1f - MathF.Cos(t * MathF.PI * 0.5f);

        static ProgressBarSettings Paired() => new ProgressBarSettings
        {
            MoveDuration = 0.1f,
            MoveEase = EaseType.QuadIn,
            DecreaseMoveDuration = 0.5f,
            DecreaseMoveEase = EaseType.QuadOut,
            DecreaseDelay = 0.2f,
            IncreaseMoveDuration = 0.3f,
            IncreaseMoveEase = EaseType.SineIn,
            IncreaseDelay = 0.15f,
        };

        // ---- each move with its delay's time and ease: a loss — the foreground at once, the decrease bar after its delay, the
        // increase bar at once under the foreground (the same bits) · a gain — the increase bar at once, the foreground after its
        // delay, the decrease bar at once under the increase bar

        [Test]
        public void TF20_EachMovePairedWithItsDelay()
        {
            ProgressBar bar = Bar(Canvas());
            FeedbackScheduler s = Sched();
            bar.Settings = Paired();
            bar.SetValueImmediate(1f);
            bar.Bind(s);
            var fails = new List<string>();
            bar.SetValue(0.4f);
            var fg = new Expect(1f, 0.4f, 0f, 0.1f, QuadIn);
            var dec = new Expect(1f, 0.4f, 0.2f, 0.5f, QuadOut);
            bool waited = false;
            for (int f = 0; f < 60; f++)
            {
                s.Tick(Step);
                fg.Step(Step);
                dec.Step(Step);
                if (Mathf.Abs(bar.ShownOf(0) - fg.Shown) > 1e-5f)
                    fails.Add($"loss {f}: foreground {bar.ShownOf(0)} (want {fg.Shown})");
                if (Mathf.Abs(bar.ShownOf(1) - dec.Shown) > 1e-5f)
                    fails.Add($"loss {f}: decrease bar {bar.ShownOf(1)} (want {dec.Shown})");
                if (Bits(bar.ShownOf(2)) != Bits(bar.ShownOf(0)))
                    fails.Add($"loss {f}: the increase bar {bar.ShownOf(2)} leaves the foreground {bar.ShownOf(0)}");
                if (f == 5)
                    waited = bar.ShownOf(1) == 1f && bar.ShownOf(0) < 1f;
            }
            bar.SetValue(0.9f);
            float snapped = bar.ShownOf(2);
            fg = new Expect(fg.Shown, 0.9f, 0.15f, 0.3f, SineIn);
            dec = new Expect(dec.Shown, 0.9f, 0f, 0.1f, QuadIn);
            for (int f = 0; f < 60; f++)
            {
                s.Tick(Step);
                fg.Step(Step);
                dec.Step(Step);
                if (Mathf.Abs(bar.ShownOf(0) - fg.Shown) > 1e-5f)
                    fails.Add($"gain {f}: foreground {bar.ShownOf(0)} (want {fg.Shown})");
                if (Mathf.Abs(bar.ShownOf(1) - dec.Shown) > 1e-5f)
                    fails.Add($"gain {f}: decrease bar {bar.ShownOf(1)} (want {dec.Shown})");
            }
            Assert.That(waited, Is.True, "the decrease bar keeps the loss for its delay while the foreground moves");
            Assert.That(snapped, Is.EqualTo(0.9f), "a gain — the increase bar at once");
            Assert.That(fails, Is.Empty);
            Assert.That(new[] { bar.ShownOf(0), bar.ShownOf(1), bar.ShownOf(2) }, Is.All.EqualTo(0.9f).Within(1e-6f), "the end");
        }

        // ---- a bar with the new fields at their defaults moves as today's code did, bit for bit — every bar, both ways, with Move
        // Duration as it is and changed (the delayed moves below 0 take it)

        [Test]
        public void TF60_DefaultsMoveAsBefore([Values(0.25f, 0.4f)] float duration)
        {
            ProgressBar bar = Bar(Canvas());
            FeedbackScheduler s = Sched();
            bar.m_MoveDuration = duration;
            bar.SetValueImmediate(1f);
            bar.Bind(s);
            var fails = new List<string>();
            // today's code: Lerp(From, To, Clamp01(time / Move Duration)) for every bar, the wait first
            void Run(string phase, float[] from, float to, float[] waits, bool snapIncrease)
            {
                float[] wait = (float[])waits.Clone(), time = new float[3], shown = (float[])from.Clone();
                for (int f = 0; f < 90; f++)
                {
                    s.Tick(Step);
                    for (int i = 0; i < 3; i++)
                    {
                        if (snapIncrease && i == 2)
                        {
                            shown[i] = to;
                            continue;
                        }
                        if (wait[i] > 0f)
                        {
                            wait[i] -= Step;
                            continue;
                        }
                        time[i] += Step;
                        shown[i] = Mathf.Lerp(from[i], to, Mathf.Clamp01(time[i] / duration));
                    }
                    for (int i = 0; i < 3; i++)
                        if (Bits(bar.ShownOf(i)) != Bits(shown[i]))
                            fails.Add($"{phase} {f} bar {i}: {bar.ShownOf(i):R} (want {shown[i]:R})");
                }
            }
            bar.SetValue(0.3f);
            Run("loss", new[] { 1f, 1f, 1f }, 0.3f, new[] { 0f, 0.5f, 0f }, false);
            float[] after = { bar.ShownOf(0), bar.ShownOf(1), bar.ShownOf(2) };
            bar.SetValue(0.9f);
            Run("gain", after, 0.9f, new[] { 0.5f, 0f, 0f }, true);
            Assert.That(fails, Is.Empty);
        }

        // ---- a move keeps the time and ease it started with — a change of the settings or a field during it applies from the
        // next move

        [Test]
        public void TF62_AMoveKeepsWhatItStartedWith()
        {
            ProgressBar bar = Bar(Canvas());
            FeedbackScheduler s = Sched();
            bar.SetValueImmediate(1f);
            bar.Bind(s);
            var fails = new List<string>();
            bar.SetValue(0.5f);
            var fg = new Expect(1f, 0.5f, 0f, 0.25f, Linear);
            for (int f = 0; f < 30; f++)
            {
                if (f == 4)
                {
                    ProgressBarSettings slow = bar.Settings;
                    slow.MoveDuration = 1f;
                    slow.MoveEase = EaseType.QuadIn;
                    bar.Settings = slow;
                }
                s.Tick(Step);
                fg.Step(Step);
                if (Mathf.Abs(bar.ShownOf(0) - fg.Shown) > 1e-6f)
                    fails.Add($"first {f}: {bar.ShownOf(0)} (want {fg.Shown})");
            }
            bar.SetValue(0.2f);
            fg = new Expect(fg.Shown, 0.2f, 0f, 1f, QuadIn);
            for (int f = 0; f < 70; f++)
            {
                if (f == 4)
                    bar.m_MoveDuration = 3f;
                s.Tick(Step);
                fg.Step(Step);
                if (Mathf.Abs(bar.ShownOf(0) - fg.Shown) > 1e-6f)
                    fails.Add($"second {f}: {bar.ShownOf(0)} (want {fg.Shown})");
            }
            Assert.That(fails, Is.Empty);
            Assert.That(bar.ShownOf(0), Is.EqualTo(0.2f).Within(1e-6f), "the second move ended on its own second");
        }

        // ---- an ease past its end passes the value and comes back to it · past the bar's end the fill stops at the range

        [Test]
        public void TF63_AnEasePastItsEnd()
        {
            ProgressBar bar = Bar(Canvas());
            FeedbackScheduler s = Sched();
            ProgressBarSettings back = ProgressBarSettings.Default;
            back.DecreaseDelay = 0f;
            back.DecreaseMoveDuration = 0.5f;
            back.DecreaseMoveEase = EaseType.BackOut;
            bar.Settings = back;
            bar.SetValueImmediate(1f);
            bar.Bind(s);
            bar.SetValue(0.5f);
            float lowest = 1f;
            for (int f = 0; f < 45; f++)
            {
                s.Tick(Step);
                lowest = Mathf.Min(lowest, bar.ShownOf(1));
            }
            float end = bar.ShownOf(1);
            bar.SetValueImmediate(1f);
            bar.SetValue(0f);
            float below = 1f;
            bool clamped = true;
            for (int f = 0; f < 45; f++)
            {
                s.Tick(Step);
                below = Mathf.Min(below, bar.ShownOf(1));
                if (bar.ShownOf(1) < 0f && bar.m_DelayedDecrease.localScale.x != 0f)
                    clamped = false;
            }
            Assert.That(lowest, Is.LessThan(0.49f), "BackOut goes past the value");
            Assert.That(end, Is.EqualTo(0.5f).Within(1e-6f), "and ends on it");
            Assert.That(below, Is.LessThan(0f), "past the bar's end");
            Assert.That(clamped, Is.True, "the fill stops at the range");
        }

        // ---- the settings: Default is a new bar's · read and written as one (below 0 kept) · SetValue with settings moves with
        // them for that move only and leaves the fields · default is every move at once

        [Test]
        public void TF21_TheSettingsOfOneMove()
        {
            ProgressBar fresh = Bar(Canvas());
            ProgressBarSettings d = ProgressBarSettings.Default, f0 = fresh.Settings;
            Assert.That((d.MoveDuration, d.MoveEase, d.DecreaseMoveDuration, d.DecreaseMoveEase, d.IncreaseMoveDuration, d.IncreaseMoveEase, d.DecreaseDelay, d.IncreaseDelay),
                Is.EqualTo((f0.MoveDuration, f0.MoveEase, f0.DecreaseMoveDuration, f0.DecreaseMoveEase, f0.IncreaseMoveDuration, f0.IncreaseMoveEase, f0.DecreaseDelay, f0.IncreaseDelay)),
                "Default is a new bar's");

            ProgressBar bar = Bar(Canvas());
            bar.Settings = Paired();
            ProgressBarSettings read = bar.Settings, want = Paired();
            Assert.That((read.MoveDuration, read.MoveEase, read.DecreaseMoveDuration, read.DecreaseMoveEase, read.IncreaseMoveDuration, read.IncreaseMoveEase, read.DecreaseDelay, read.IncreaseDelay),
                Is.EqualTo((want.MoveDuration, want.MoveEase, want.DecreaseMoveDuration, want.DecreaseMoveEase, want.IncreaseMoveDuration, want.IncreaseMoveEase, want.DecreaseDelay, want.IncreaseDelay)),
                "read and written as one");
            Assert.That((bar.m_MoveDuration, bar.m_DecreaseMoveDuration, bar.m_IncreaseDelay), Is.EqualTo((0.1f, 0.5f, 0.15f)), "the fields");
            bar.Settings = ProgressBarSettings.Default;
            Assert.That(bar.m_DecreaseMoveDuration, Is.EqualTo(-1f), "below 0 kept");

            FeedbackScheduler s = Sched();
            bar.SetValueImmediate(1f);
            bar.Bind(s);
            ProgressBarSettings slow = ProgressBarSettings.Default;
            slow.MoveDuration = 0.5f;
            slow.MoveEase = EaseType.QuadOut;
            slow.DecreaseDelay = 0.1f;
            var fails = new List<string>();
            bar.SetValue(0.4f, slow);
            // the decrease bar's move takes Move Duration (below 0) and its own ease (Linear)
            var fg = new Expect(1f, 0.4f, 0f, 0.5f, QuadOut);
            var dec = new Expect(1f, 0.4f, 0.1f, 0.5f, Linear);
            for (int f = 0; f < 50; f++)
            {
                s.Tick(Step);
                fg.Step(Step);
                dec.Step(Step);
                if (Mathf.Abs(bar.ShownOf(0) - fg.Shown) > 1e-5f || Mathf.Abs(bar.ShownOf(1) - dec.Shown) > 1e-5f)
                    fails.Add($"with settings {f}: {bar.ShownOf(0)} · {bar.ShownOf(1)} (want {fg.Shown} · {dec.Shown})");
            }
            Assert.That((bar.m_MoveDuration, bar.m_MoveEase, bar.m_DecreaseDelay), Is.EqualTo((0.25f, EaseType.Linear, 0.5f)), "the fields stay");
            bar.SetValue(0.1f);
            fg = new Expect(fg.Shown, 0.1f, 0f, 0.25f, Linear);
            for (int f = 0; f < 30; f++)
            {
                s.Tick(Step);
                fg.Step(Step);
                if (Mathf.Abs(bar.ShownOf(0) - fg.Shown) > 1e-5f)
                    fails.Add($"the next move {f}: {bar.ShownOf(0)} (want {fg.Shown})");
            }
            bar.SetValue(0.8f, default);
            s.Tick(Step);
            Assert.That(fails, Is.Empty);
            Assert.That(new[] { bar.ShownOf(0), bar.ShownOf(1), bar.ShownOf(2) }, Is.All.EqualTo(0.8f).Within(1e-6f), "default — every move at once");
        }

        // ---- the clock: with Follow Base Scale an Unscaled bar runs on real time times the base scale — the same bits as a bar of
        // twice the times on real time at base 0.5, delays and bump too · a Scaled bar ignores it · with no time-scale service it
        // reads the engine's scale and makes none

        [Test]
        public void TF64_TheClockOnTheBaseScale()
        {
            GameObject canvas = Canvas();
            ProgressBar Make(bool unscaled, bool follow, float k)
            {
                ProgressBar b = Bar(canvas);
                b.m_Unscaled = unscaled;
                b.m_FollowBaseScale = follow;
                b.m_MoveDuration = 0.3f * k;
                b.m_DecreaseDelay = 0.2f * k;
                b.m_DecreaseMoveDuration = 0.5f * k;
                b.m_IncreaseDelay = 0.1f * k;
                b.m_BumpDuration = 0.2f * k;
                b.SetValueImmediate(1f);
                return b;
            }
            FeedbackScheduler s = Sched();
            s.Context.TimeScale.SetBaseScale(0.5f);
            ProgressBar twice = Make(true, false, 2f), follow = Make(true, true, 1f), scaled = Make(false, false, 1f), scaledFollow = Make(false, true, 1f);
            var bars = new[] { twice, follow, scaled, scaledFollow };
            foreach (ProgressBar b in bars)
                b.Bind(s);
            var fails = new List<string>();
            var frame = new FrameTime(0.05f, 0.1f);
            void Run(string phase)
            {
                for (int f = 0; f < 40; f++)
                {
                    s.Tick(frame);
                    for (int i = 0; i < 3; i++)
                    {
                        if (Bits(follow.ShownOf(i)) != Bits(twice.ShownOf(i)))
                            fails.Add($"{phase} {f} bar {i}: follow {follow.ShownOf(i):R} · twice the times on real time {twice.ShownOf(i):R}");
                        if (Bits(scaledFollow.ShownOf(i)) != Bits(scaled.ShownOf(i)))
                            fails.Add($"{phase} {f} bar {i}: scaled with follow {scaledFollow.ShownOf(i):R} · scaled {scaled.ShownOf(i):R}");
                    }
                    if (Bits(follow.transform.localScale.x) != Bits(twice.transform.localScale.x))
                        fails.Add($"{phase} {f} bump: {follow.transform.localScale.x:R} · {twice.transform.localScale.x:R}");
                }
            }
            foreach (ProgressBar b in bars)
                b.SetValue(0.3f);
            Run("loss");
            foreach (ProgressBar b in bars)
                b.SetValue(0.9f);
            Run("gain");
            Assert.That(fails, Is.Empty);
            Assert.That(follow.ShownOf(0), Is.EqualTo(0.9f).Within(1e-6f), "the follow bar got there");

            FeedbackScheduler bare = Sched();
            ProgressBar unscaled = Make(true, false, 1f), engine = Make(true, true, 1f);
            unscaled.Bind(bare);
            engine.Bind(bare);
            unscaled.SetValue(0.2f);
            engine.SetValue(0.2f);
            var same = new List<string>();
            for (int f = 0; f < 30; f++)
            {
                bare.Tick(frame);
                if (Bits(engine.ShownOf(0)) != Bits(unscaled.ShownOf(0)))
                    same.Add($"{f}: {engine.ShownOf(0):R} · {unscaled.ShownOf(0):R}");
            }
            Assert.That(bare.Context.TimeScaleIfMade, Is.Null, "the bar makes no time-scale service");
            if (Time.timeScale == 1f)
                Assert.That(same, Is.Empty, "no service — the engine's scale (1 here)");
        }

        // ---- a bar saved without the fields added since — a scene written now, those lines taken out of its file and the scene
        // opened again: each field reads its default (Follow Base Scale off · Linear eases · the delayed moves below 0), the others
        // keep what was saved

        static readonly string[] s_Added = { "m_FollowBaseScale", "m_MoveEase", "m_DecreaseMoveDuration", "m_DecreaseMoveEase", "m_IncreaseMoveDuration", "m_IncreaseMoveEase" };

        [Test]
        public void TF61_SavedBarsReadTheirNewFieldsDefaults()
        {
            Scene active = SceneManager.GetActiveScene();
            File.WriteAllText(Path.GetFullPath(ScenePath), "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
            AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var canvas = new GameObject("saved canvas", typeof(RectTransform));
                canvas.AddComponent<Canvas>();
                SceneManager.MoveGameObjectToScene(canvas, scene);
                ProgressBar bar = Bar(canvas);
                bar.name = "saved bar";
                bar.m_FollowBaseScale = true;
                bar.m_MoveEase = EaseType.QuadOut;
                bar.m_DecreaseMoveDuration = 0.7f;
                bar.m_DecreaseMoveEase = EaseType.BackOut;
                bar.m_IncreaseMoveDuration = 0.9f;
                bar.m_IncreaseMoveEase = EaseType.SineIn;
                bar.m_DecreaseDelay = 0.8f;
                Assert.That(EditorSceneManager.SaveScene(scene), Is.True);
                EditorSceneManager.CloseScene(scene, true);
                string yaml = File.ReadAllText(Path.GetFullPath(ScenePath));
                int taken = 0;
                foreach (string field in s_Added)
                {
                    var line = new Regex("(?m)^[ \\t]*" + field + ":[^\\n]*\\n");
                    int n = line.Matches(yaml).Count;
                    Assert.That(n, Is.EqualTo(1), field + " was saved once");
                    taken += n;
                    yaml = line.Replace(yaml, "");
                }
                Assert.That(taken, Is.EqualTo(s_Added.Length), "one line each");
                File.WriteAllText(Path.GetFullPath(ScenePath), yaml);
                AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                ProgressBar read = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                    read ??= root.GetComponentInChildren<ProgressBar>(true);
                Assert.That(read, Is.Not.Null);
                Assert.That(read, Is.Not.SameAs(bar), "read from the file");
                Assert.That(read.m_FollowBaseScale, Is.False, "Follow Base Scale — off");
                Assert.That((read.m_MoveEase, read.m_DecreaseMoveEase, read.m_IncreaseMoveEase), Is.EqualTo((EaseType.Linear, EaseType.Linear, EaseType.Linear)), "the eases — Linear");
                Assert.That((read.m_DecreaseMoveDuration, read.m_IncreaseMoveDuration), Is.EqualTo((-1f, -1f)), "the delayed moves — Move Duration's");
                Assert.That((read.m_DecreaseDelay, read.m_MoveDuration), Is.EqualTo((0.8f, 0.25f)), "the other fields as saved");
            }
            finally
            {
                if (active.IsValid())
                    SceneManager.SetActiveScene(active);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
