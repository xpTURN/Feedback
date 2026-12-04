using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests
{
    // a Progress Bar in real frames: with Follow Base Scale it runs through a hit stop at the game's base scale (the same bits as
    // an Unscaled bar of twice its time — real time is the wall clock here) while a Scaled bar stands · moves with settings,
    // curves too, allocate nothing once warm in a player
    public sealed class ProgressBarPlayTests
    {
        const float Dt = 1f / 60f;
        readonly List<Object> m_Made = new List<Object>();
        TimeScaleHandle m_Stop;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            FeedbackScheduler.Default.Context.TimeScaleIfMade?.Release(m_Stop);
            m_Stop = default;
            foreach (Object o in m_Made)
                if (o != null)
                    Object.Destroy(o);
            m_Made.Clear();
            FeedbackTimeScale.BaseScale = 1f;
            yield return null;
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
        }

        GameObject Canvas()
        {
            var go = new GameObject("bar canvas", typeof(RectTransform));
            m_Made.Add(go);
            go.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            return go;
        }

        static ProgressBar Bar(GameObject canvas, bool all)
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
            RectTransform dec = all ? Child("dec") : null, inc = all ? Child("inc") : null, fg = Child("fg");
            root.SetActive(false);
            var bar = root.AddComponent<ProgressBar>();
            bar.m_Foreground = fg;
            bar.m_DelayedDecrease = dec;
            bar.m_DelayedIncrease = inc;
            root.SetActive(true);
            return bar;
        }

        static int Bits(float v) => BitConverter.SingleToInt32Bits(v);

        // ---- the base scale 0.5 through a hit stop: the follow bar of 1 s keeps the bits of the Unscaled bar of 2 s every frame,
        // and moves in each stopped frame; the Scaled bar stands in them

        [UnityTest]
        public IEnumerator TF22_FollowBaseScaleRunsThroughAHitStop()
        {
            Time.captureDeltaTime = Dt;
            GameObject canvas = Canvas();
            ProgressBar unscaled = Bar(canvas, false), follow = Bar(canvas, false), scaled = Bar(canvas, false);
            unscaled.m_MoveDuration = 2f;
            follow.m_MoveDuration = 1f;
            follow.m_FollowBaseScale = true;
            scaled.m_MoveDuration = 2f;
            scaled.m_Unscaled = false;
            FeedbackTimeScale.BaseScale = 0.5f;
            yield return null;
            bool running = unscaled.Running && follow.Running && scaled.Running;
            foreach (ProgressBar b in new[] { unscaled, follow, scaled })
                b.SetValue(0f);
            int frames = 0, same = 0, stopped = 0, followMoved = 0, scaledMoved = 0;
            var diffs = new List<string>();
            for (int f = 0; f < 40; f++)
            {
                if (f == 5)
                    m_Stop = FeedbackScheduler.Default.Context.TimeScale.Request(0f, 0.25);
                // the loop moves the bars after the frame's scripts (PreLateUpdate): what is read after the yield moved on this
                // frame's scaled time
                float scaledTime = Time.deltaTime;
                float before = follow.ShownOf(0), beforeScaled = scaled.ShownOf(0);
                yield return null;
                frames++;
                if (Bits(follow.ShownOf(0)) == Bits(unscaled.ShownOf(0)))
                    same++;
                else if (diffs.Count < 5)
                    diffs.Add($"{f}: follow {follow.ShownOf(0):R} · unscaled {unscaled.ShownOf(0):R}");
                // a frame whose scaled time is 0
                if (scaledTime == 0f)
                {
                    stopped++;
                    if (follow.ShownOf(0) != before)
                        followMoved++;
                    if (scaled.ShownOf(0) != beforeScaled)
                        scaledMoved++;
                }
            }
            Debug.Log($"PROBE TF22 · frames {frames} · same {same} · stopped {stopped} · follow moved {followMoved} · scaled moved {scaledMoved} · scaled {scaled.ShownOf(0)} · follow {follow.ShownOf(0)}");
            Assert.That(running, Is.True, "three runners");
            Assert.That(same, Is.EqualTo(frames), string.Join("\n", diffs));
            Assert.That(stopped, Is.GreaterThanOrEqualTo(3), "the hit stop's frames");
            Assert.That(followMoved, Is.EqualTo(stopped), "the follow bar moves through the hit stop");
            Assert.That(scaledMoved, Is.Zero, "the Scaled bar stands in it");
            Assert.That(scaled.ShownOf(0), Is.LessThan(1f), "the Scaled bar moved outside it");
            Assert.That(follow.ShownOf(0), Is.GreaterThan(0f), "the follow bar is still on its way — every stopped frame counted");
        }

        // ---- moves with settings — a light and a heavy hit, each with its eases — and the settings written between them: the
        // frames allocate nothing once warm (judged in a player and in the 6000.3+ batch editor)

        [UnityTest]
        public IEnumerator TF21b_FrameAllocation()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = Dt;
            GameObject canvas = Canvas();
            // the scaled bar on the captured frame time moves every frame of the window; the follow bar takes the base-scale path
            ProgressBar bar = Bar(canvas, true), follow = Bar(canvas, false);
            bar.m_Unscaled = false;
            follow.m_FollowBaseScale = true;
            ProgressBarSettings light = ProgressBarSettings.Default, heavy = light;
            heavy.MoveEase = EaseType.QuadOut;
            heavy.DecreaseMoveDuration = 0.8f;
            heavy.DecreaseMoveEase = EaseType.BackOut;
            heavy.IncreaseMoveEase = EaseType.ElasticOut;
            heavy.DecreaseDelay = 0.1f;
            using ProfilerRecorder rec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            for (int f = 0; f < 30; f++)
            {
                foreach (ProgressBar b in new[] { bar, follow })
                {
                    b.SetValue(f % 2 == 0 ? 0.2f : 0.9f, f % 3 == 0 ? heavy : light);
                    b.Settings = f % 2 == 0 ? heavy : light;
                }
                yield return null;
            }
            var idle = new List<long>();
            for (int f = 0; f < 31; f++)
            {
                yield return null;
                idle.Add(rec.LastValue);
            }
            idle.Sort();
            long baseline = idle[15];
            int idleAllocating = 0;
            foreach (long v in idle)
                if (v - baseline >= 64)
                    idleAllocating++;
            int allocating = 0, moved = 0;
            long over = 0;
            float last = bar.ShownOf(0) + bar.ShownOf(1) * 3f + bar.ShownOf(2) * 7f;
            for (int f = 0; f < 120; f++)
            {
                if (f % 10 == 0)
                {
                    bar.SetValue((f / 10) % 2 == 0 ? 0.15f : 0.85f, (f / 10) % 3 == 0 ? heavy : light);
                    follow.SetValue((f / 10) % 2 == 0 ? 0.15f : 0.85f, light);
                }
                if (f % 10 == 5)
                {
                    bar.Settings = (f / 10) % 2 == 0 ? heavy : light;
                    bar.SetValue((f / 10) % 2 == 0 ? 0.6f : 0.4f);
                    follow.SetValue((f / 10) % 2 == 0 ? 0.6f : 0.4f);
                }
                yield return null;
                long d = rec.LastValue - baseline;
                if (f > 2 && d >= 64)
                {
                    allocating++;
                    over += d;
                }
                float now = bar.ShownOf(0) + bar.ShownOf(1) * 3f + bar.ShownOf(2) * 7f;
                if (now != last)
                    moved++;
                last = now;
            }
            int positive = 0;
            for (int f = 0; f < 5; f++)
            {
                _ = new byte[8192];
                yield return null;
                if (rec.LastValue - baseline >= 4000)
                    positive++;
            }
            Debug.Log($"PROBE TF21b · baseline {baseline} · idle allocating frames {idleAllocating}/31 · allocating frames {allocating}/117 ({over} B) · positive {positive}/5 · moved {moved}/120");
            Assert.That(moved, Is.GreaterThan(90), "the bars moved in the window — the positive");
            if (Application.isEditor && !Application.isBatchMode)
                Assert.Ignore("a non-batch editor's windows allocate in the frames the scene changes — judged in batch and in a player");
#if UNITY_6000_3_OR_NEWER || !UNITY_EDITOR
            Assert.That(positive, Is.GreaterThanOrEqualTo(4), "the positive control");
            Assert.That(allocating, Is.LessThanOrEqualTo(idleAllocating + 3), "moves with settings allocate nothing once warm");
#else
            Assert.Ignore("6000.0's editor loop allocates in FlushDirty in each frame the scene changed — the IL2CPP player judges the allocation");
#endif
        }

        // ---- moves with curves — each hit's settings carry a Custom ease's curve for the three moves, the bar's own fields
        // another — and the settings written between them: the frames allocate nothing once warm (judged in a player and in
        // the 6000.3+ batch editor)

        [UnityTest]
        public IEnumerator TF79_CurvesAllocateNothing()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = Dt;
            GameObject canvas = Canvas();
            ProgressBar bar = Bar(canvas, true);
            bar.m_Unscaled = false;
            var drop = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 0.85f), new Keyframe(1f, 1f));
            var lag = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.6f, 0.1f), new Keyframe(1f, 1f));
            var swell = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1.1f), new Keyframe(1f, 1f));
            bar.m_MoveEase = EaseType.Custom;
            bar.m_MoveCurve = swell;
            ProgressBarSettings hit = ProgressBarSettings.Default;
            hit.MoveEase = hit.DecreaseMoveEase = hit.IncreaseMoveEase = EaseType.Custom;
            hit.MoveCurve = drop;
            hit.DecreaseMoveCurve = lag;
            hit.IncreaseMoveCurve = swell;
            hit.DecreaseDelay = hit.IncreaseDelay = 0.05f;
            using ProfilerRecorder rec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            for (int f = 0; f < 30; f++)
            {
                bar.SetValue(f % 2 == 0 ? 0.2f : 0.9f, hit);
                ProgressBarSettings own = bar.Settings;
                bar.Settings = own;
                yield return null;
            }
            var idle = new List<long>();
            for (int f = 0; f < 31; f++)
            {
                yield return null;
                idle.Add(rec.LastValue);
            }
            idle.Sort();
            long baseline = idle[15];
            int idleAllocating = 0;
            foreach (long v in idle)
                if (v - baseline >= 64)
                    idleAllocating++;
            int allocating = 0, moved = 0;
            long over = 0;
            float last = bar.ShownOf(0) + bar.ShownOf(1) * 3f + bar.ShownOf(2) * 7f;
            for (int f = 0; f < 120; f++)
            {
                if (f % 10 == 0)
                    bar.SetValue((f / 10) % 2 == 0 ? 0.15f : 0.85f, hit);
                if (f % 10 == 5)
                {
                    ProgressBarSettings own = bar.Settings;
                    bar.Settings = own;
                    bar.SetValue((f / 10) % 2 == 0 ? 0.6f : 0.4f);
                }
                yield return null;
                long d = rec.LastValue - baseline;
                if (f > 2 && d >= 64)
                {
                    allocating++;
                    over += d;
                }
                float now = bar.ShownOf(0) + bar.ShownOf(1) * 3f + bar.ShownOf(2) * 7f;
                if (now != last)
                    moved++;
                last = now;
            }
            int positive = 0;
            for (int f = 0; f < 5; f++)
            {
                _ = new byte[8192];
                yield return null;
                if (rec.LastValue - baseline >= 4000)
                    positive++;
            }
            Debug.Log($"PROBE TF79 · baseline {baseline} · idle allocating frames {idleAllocating}/31 · allocating frames {allocating}/117 ({over} B) · positive {positive}/5 · moved {moved}/120");
            Assert.That(moved, Is.GreaterThan(90), "the bars moved in the window — the positive");
            Assert.That(bar.Settings.MoveCurve, Is.SameAs(swell), "the bar's own curve stays");
            if (Application.isEditor && !Application.isBatchMode)
                Assert.Ignore("a non-batch editor's windows allocate in the frames the scene changes — judged in batch and in a player");
#if UNITY_6000_3_OR_NEWER || !UNITY_EDITOR
            Assert.That(positive, Is.GreaterThanOrEqualTo(4), "the positive control");
            Assert.That(allocating, Is.LessThanOrEqualTo(idleAllocating + 3), "moves with curves allocate nothing once warm");
#else
            Assert.Ignore("6000.0's editor loop allocates in FlushDirty in each frame the scene changed — the IL2CPP player judges the allocation");
#endif
        }
    }
}
