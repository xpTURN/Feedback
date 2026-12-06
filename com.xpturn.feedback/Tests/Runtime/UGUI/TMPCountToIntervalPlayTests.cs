using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests
{
    // A Count To's Update Interval in real frames: the text shows the count at the last whole interval since the item's start
    // and To at its end. The count of the examples is 0 → 12345 over 0.233 s, Linear, {0:0}. Frame 0 is the frame the play
    // starts in; the test's coroutine runs before the scheduler's tick, so frame k's text is read after k + 1 yields.
    // Expected texts come from the item times of fixed frames (k × dt in whole microseconds) and 12345 × (the boundary's
    // microseconds ÷ 233000) — never from the package's step
    [PrebuildSetup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    [PostBuildCleanup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    public sealed class TMPCountToIntervalPlayTests
    {
        const float Dt = 1f / 60f;
        const double LengthMicros = 233000.0;
        // every frame's count of the example (frames 0 … 14 at 60 fps)
        const string EveryFrame = "0 883 1766 2649 3532 4415 5298 6181 7064 7947 8830 9714 10597 11480 12345";

        readonly List<FeedbackPlayer> m_Players = new List<FeedbackPlayer>();
        readonly List<Object> m_Made = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            if (TMP_Settings.instance == null || TMP_Settings.defaultFontAsset == null)
                Assert.Ignore("TMP Essential Resources are not in the project");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (FeedbackPlayer p in m_Players)
                if (p != null)
                    p.Stop(StopMode.Revert);
            foreach (Object o in m_Made)
                if (o != null)
                    Object.Destroy(o);
            m_Players.Clear();
            m_Made.Clear();
            FeedbackTimeScale.BaseScale = 1f;
            yield return null;
            Time.captureDeltaTime = 0f;
        }

        sealed class Seen
        {
            internal readonly List<string> Texts = new List<string>();
            internal FeedbackPlayer Player;
            internal int Writes;

            internal string All => string.Join(" ", Texts);

            // the frames whose text differs from the frame before
            internal string Changes
            {
                get
                {
                    var at = new List<string>();
                    for (int k = 1; k < Texts.Count; k++)
                        if (Texts[k] != Texts[k - 1])
                            at.Add(k.ToString(CultureInfo.InvariantCulture));
                    return string.Join(" ", at);
                }
            }
        }

        TextMeshProUGUI Text(Transform canvas = null)
        {
            if (canvas == null)
            {
                var cgo = new GameObject("Canvas", typeof(RectTransform));
                m_Made.Add(cgo);
                cgo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                canvas = cgo.transform;
            }
            var go = new GameObject("tmp", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(400f, 80f);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = "Score";
            return t;
        }

        FeedbackPlayer Counter(TMP_Text t, out TMPCountToItem item, TMPCountSource source = TMPCountSource.PlayValue, double to = 100,
            string format = "{0:0}", EaseType ease = EaseType.Linear, int loops = 1)
        {
            item = new TMPCountToItem { m_From = 0, m_To = to, m_Format = format, m_ToSource = source };
            item.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = t, m_Path = "", m_Anchor = "" };
            TweenParams tp = TweenParams.Default;
            tp.m_To = Vector4.one;
            tp.m_Ease = Ease.Of(ease);
            tp.m_Loops = loops;
            item.m_Motion = new TweenMotion { m_Params = tp };
            item.m_Timing.m_Duration = 0.233f;
            var p = t.gameObject.AddComponent<FeedbackPlayer>();
            p.m_Items.Add(item);
            m_Players.Add(p);
            return p;
        }

        static PlayArgs Value(double value) => PlayArgs.Default.WithValue(value);

        static IEnumerator Settle(float dt)
        {
            Time.captureDeltaTime = dt;
            yield return null;
            yield return null;
        }

        // the play started by start in this frame (frame 0), then the text of frames 0 … last and the text's rebuilds ·
        // before(k) runs in frame k before its tick · after(k) once frame k's text is read
        static IEnumerator Frames(TMP_Text t, int last, Action start, Seen seen, Action<int> before = null, Action<int> after = null)
        {
            Action<TMP_TextInfo> heard = _ => seen.Writes++;
            t.OnPreRenderText += heard;
            start();
            for (int k = 0; k <= last; k++)
            {
                before?.Invoke(k);
                yield return null;
                seen.Texts.Add(t.text);
                after?.Invoke(k);
            }
            t.OnPreRenderText -= heard;
        }

        static MotionEvaluator Prepared(FeedbackPlayer p) => ((ValueTargetBinding<float, FloatOps>)p.Runtime.Binding(0)).PreparedEvaluator;

        // a fresh text and its count of 0 → 12345 (Linear) with an interval, played in its frame 0 by play (a play of 12345 when
        // none), frames 0 … last — at the frame dt set before
        IEnumerator Count(Seen seen, float interval, int last, EaseType ease = EaseType.Linear, int loops = 1, Action<TMPCountToItem> set = null,
            Action<FeedbackPlayer> play = null, Action<int> before = null, Action<int> after = null)
        {
            TextMeshProUGUI t = Text();
            yield return null;
            yield return null;
            FeedbackPlayer p = Counter(t, out TMPCountToItem item, ease: ease, loops: loops);
            item.m_UpdateInterval = interval;
            set?.Invoke(item);
            seen.Player = p;
            yield return Frames(t, last, () =>
            {
                if (play != null)
                    play(p);
                else
                    p.Play(Value(12345));
            }, seen, before, after);
        }

        // a frame's item time: k frames of a fixed dt, in whole microseconds
        static long Micros(int frames, float dt) => (long)Math.Round(frames * (double)dt * 1e6);

        static string Number(double v) => Math.Round(v, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);

        // the text at an item time: To at the end, otherwise the count at the last boundary — to × (the boundary's microseconds
        // ÷ the length), the fraction narrowed to a float as the timeline narrows T
        static string Shown(long micros, long step = 50000, double to = 12345, string prefix = "")
        {
            if (micros >= (long)LengthMicros)
                return prefix + Number(to);
            long q = micros - micros % step;
            return prefix + Number(to * (float)(q / LengthMicros));
        }

        static string Expected(int last, Func<int, string> at)
        {
            var texts = new List<string>();
            for (int k = 0; k <= last; k++)
                texts.Add(at(k));
            return string.Join(" ", texts);
        }

        // the first frame whose item time reaches the end at a dt
        static int EndFrame(float dt)
        {
            int k = 0;
            while (Micros(k, dt) < (long)LengthMicros)
                k++;
            return k;
        }

        // at 60 fps with steps of 50 ms: a frame's text is the text an every-frame count showed in the frame on its last
        // boundary (frames 0 · 3 · 6 · 9 · 12 sit on them) — and the every-frame text from the end on
        static string AtBoundaries(Seen every, int last) => Expected(last, k =>
        {
            long now = Micros(k, Dt);
            if (now >= (long)LengthMicros)
                return every.Texts[k];
            long q = now - now % 50000;
            int b = k;
            while (Micros(b, Dt) != q)
                b--;
            return every.Texts[b];
        });

        // the characters shown, read without the text getter (a player's getter makes a string after a SetText(char[]))
        static int Signature(TMP_Text t)
        {
            TMP_TextInfo info = t.textInfo;
            int s = info.characterCount;
            for (int i = 0; i < info.characterCount; i++)
                s = s * 31 + info.characterInfo[i].character;
            return s;
        }

        // ---- no interval: the count changes every frame — the frames' texts as 0.8.1 shows them, fifteen rebuilds, the
        // Tween's own evaluator

        [UnityTest]
        public IEnumerator TF125_NoIntervalCountsEveryFrame()
        {
            TextMeshProUGUI t = Text();
            yield return Settle(Dt);
            FeedbackPlayer p = Counter(t, out _);
            var seen = new Seen();
            yield return Frames(t, 14, () => p.Play(Value(12345)), seen);
            Assert.That(seen.All, Is.EqualTo(EveryFrame));
            Assert.That(seen.Writes, Is.EqualTo(15), "a rebuild per frame — the play's first 0 too");
            Assert.That(Prepared(p), Is.TypeOf<TweenEvaluator>(), "the Tween's evaluator as it is");
        }

        // ---- an interval of 0.05 at 60 fps: the request's frames — the count at 0 · 50 · 100 · 150 · 200 ms and To at the end,
        // six rebuilds (the play's first 0 among them)

        // the request's table: frames 0 … 14
        const string Stepped60 = "0 0 0 2649 2649 2649 5298 5298 5298 7947 7947 7947 10597 10597 12345";

        [UnityTest]
        public IEnumerator TF126_TheCountStepsEveryInterval()
        {
            Time.captureDeltaTime = Dt;
            var seen = new Seen();
            yield return Count(seen, 0.05f, 15);
            Assert.That(seen.All, Is.EqualTo(Stepped60 + " 12345"));
            Assert.That(seen.All, Is.EqualTo(Expected(15, k => Shown(Micros(k, Dt)))));
            Assert.That(seen.Writes, Is.EqualTo(6));
            Assert.That(Prepared(seen.Player), Is.TypeOf<SteppedEvaluator>());
        }

        // ---- 50 and 144 fps: each frame shows the last boundary at or before its item time — at 144 fps no frame sits on a
        // boundary · a count to 92854 at 144 fps keeps one text through each step (frames 15 … 21 at 100 ms)

        [UnityTest]
        public IEnumerator TF127_OtherFrameRates()
        {
            foreach (float dt in new[] { 1f / 50f, 1f / 144f })
            {
                Time.captureDeltaTime = dt;
                var seen = new Seen();
                int last = EndFrame(dt) + 1;
                yield return Count(seen, 0.05f, last);
                Assert.That(seen.All, Is.EqualTo(Expected(last, k => Shown(Micros(k, dt)))), "dt " + dt);
                Assert.That(seen.Writes, Is.EqualTo(6), "dt " + dt);
            }
            {
                const float dt = 1f / 144f;
                Time.captureDeltaTime = dt;
                var seen = new Seen();
                int last = EndFrame(dt) + 1;
                yield return Count(seen, 0.05f, last, play: p => p.Play(Value(92854)));
                Assert.That(seen.All, Is.EqualTo(Expected(last, k => Shown(Micros(k, dt), to: 92854))));
            }
        }

        // ---- a seek in a paused play lands on the last boundary at or before the time — on a boundary, its own count · back
        // from 0.2 to 0.199, the step below · the end, To

        [UnityTest]
        public IEnumerator TF128_ASeekLandsOnTheLastBoundary()
        {
            Time.captureDeltaTime = Dt;
            TextMeshProUGUI t = Text();
            yield return null;
            yield return null;
            FeedbackPlayer p = Counter(t, out TMPCountToItem item);
            item.m_UpdateInterval = 0.05f;
            p.Play(Value(12345));
            yield return null;
            p.Pause();
            var seen = new List<string>();
            var expected = new List<string>();
            foreach (float at in new[] { 0.12f, 0.05f, 0.15f, 0.2f, 0.199f, 0.1f, 0.049f, 0f, 0.2329f, 0.233f })
            {
                Assert.That(p.Seek(at), Is.True, "seek " + at);
                yield return null;
                seen.Add(t.text);
                expected.Add(Shown((long)Math.Round(at * 1e6)));
            }
            Assert.That(string.Join(" ", seen), Is.EqualTo(string.Join(" ", expected)));
        }

        // ---- the item's own time: a Base Scale of 0.5 set with the play stretches the steps to 0.1 s of real frames (end at 28)
        // · a player Speed of 2 shortens them

        [UnityTest]
        public IEnumerator TF129_TheItemsTimeScales()
        {
            Time.captureDeltaTime = Dt;
            {
                var seen = new Seen();
                float dt = Dt * 0.5f;
                int last = EndFrame(dt) + 1;
                yield return Count(seen, 0.05f, last, play: p =>
                {
                    FeedbackTimeScale.BaseScale = 0.5f;
                    p.Play(Value(12345));
                });
                FeedbackTimeScale.BaseScale = 1f;
                Assert.That(seen.All, Is.EqualTo(Expected(last, k => Shown(Micros(k, dt)))), "Base Scale 0.5");
                Assert.That(seen.Writes, Is.EqualTo(6), "Base Scale 0.5");
            }
            {
                var seen = new Seen();
                float dt = Dt * 2f;
                int last = EndFrame(dt) + 1;
                yield return Count(seen, 0.05f, last, play: p =>
                {
                    p.m_Speed = 2f;
                    p.Play(Value(12345));
                });
                Assert.That(seen.All, Is.EqualTo(Expected(last, k => Shown(Micros(k, dt)))), "Speed 2");
                Assert.That(seen.Writes, Is.EqualTo(6), "Speed 2");
            }
        }

        // ---- To from the field, formatted +{0:0}: the same frames as the play value's

        [UnityTest]
        public IEnumerator TF130_TheFieldsToAndAFormat()
        {
            Time.captureDeltaTime = Dt;
            var seen = new Seen();
            yield return Count(seen, 0.05f, 15, set: item =>
            {
                item.m_ToSource = TMPCountSource.Field;
                item.m_To = 12345;
                item.m_Format = "+{0:0}";
            }, play: p => p.Play());
            Assert.That(seen.All, Is.EqualTo(Expected(15, k => Shown(Micros(k, Dt), prefix: "+"))));
            Assert.That(seen.Writes, Is.EqualTo(6));
        }

        // ---- the edges: an interval of the Duration or more and +∞ show From until To at the end · NaN and below 0 count every
        // frame, unwrapped · 1/30 s is a step of 33333 µs (its sixth boundary 199998 µs) · an eased count shows the eased value at
        // each boundary — the every-frame count's text in the frame on it

        [UnityTest]
        public IEnumerator TF131_TheEdges()
        {
            Time.captureDeltaTime = Dt;
            foreach ((float interval, long step) in new[] { (0.3f, 300000L), (float.PositiveInfinity, long.MaxValue) })
            {
                var seen = new Seen();
                yield return Count(seen, interval, 15);
                Assert.That(seen.All, Is.EqualTo(Expected(15, k => Shown(Micros(k, Dt), step))), "interval " + interval);
                Assert.That(seen.Writes, Is.EqualTo(2), "interval " + interval);
            }
            foreach (float interval in new[] { float.NaN, -1f })
            {
                var seen = new Seen();
                yield return Count(seen, interval, 14);
                Assert.That(seen.All, Is.EqualTo(EveryFrame), "interval " + interval);
                Assert.That(seen.Writes, Is.EqualTo(15), "interval " + interval);
                Assert.That(Prepared(seen.Player), Is.TypeOf<TweenEvaluator>(), "interval " + interval);
            }
            {
                long third = (long)Math.Round((double)(1f / 30f) * 1e6);
                var seen = new Seen();
                yield return Count(seen, 1f / 30f, 15);
                Assert.That(seen.All, Is.EqualTo(Expected(15, k => Shown(Micros(k, Dt), third))), "1/30 s");
                Assert.That(seen.Writes, Is.EqualTo(8), "1/30 s");
            }
            {
                var every = new Seen();
                yield return Count(every, 0f, 15, EaseType.QuadOut);
                var seen = new Seen();
                yield return Count(seen, 0.05f, 15, EaseType.QuadOut);
                Assert.That(seen.All, Is.EqualTo(AtBoundaries(every, 15)), "QuadOut");
                Assert.That(seen.Writes, Is.EqualTo(6), "QuadOut");
            }
        }

        // ---- direction: a backward play shows To, then the boundary below its head — down a step at each boundary, From at the
        // start · a play turned in frame 8 shows the boundary below its head too

        [UnityTest]
        public IEnumerator TF132_Direction()
        {
            Time.captureDeltaTime = Dt;
            {
                var seen = new Seen();
                yield return Count(seen, 0.05f, 16, play: p => p.Play(Value(12345).WithDirection(PlayerDirection.Backward)));
                Assert.That(seen.All, Is.EqualTo(Expected(16, k => Shown(Math.Max(0L, (long)LengthMicros - Micros(k, Dt))))), "backward");
                Assert.That(seen.Writes, Is.EqualTo(6), "backward");
            }
            {
                var seen = new Seen();
                var head = new List<long>();
                yield return Count(seen, 0.05f, 17, before: k =>
                {
                    if (k == 8)
                        seen.Player.PlayFromEvent(false);
                }, after: k => head.Add(seen.Player.Runtime.RecordTime(0, 0, out MotionTime time) ? (long)Math.Round(time.Seconds * 1e6) : -1));
                Assert.That(head[7], Is.EqualTo(Micros(7, Dt)), "the head before the turn");
                Assert.That(seen.All, Is.EqualTo(Expected(17, k => head[k] < 0 ? "0" : Shown(head[k]))), "turned · heads " + string.Join(" ", head));
                Assert.That(seen.Texts[8], Is.EqualTo("5298"), "the turn's frame keeps its step");
                Assert.That(seen.Writes, Is.EqualTo(5), "turned");
            }
        }

        // ---- runs and loops: an extra run after a gap of 0.05 s steps from its own start (its first tick 333 µs in) and To
        // stays through the gap · a Tween of two loops steps on the item's time, its value the loop's value at the boundary

        [UnityTest]
        public IEnumerator TF133_RunsAndLoops()
        {
            Time.captureDeltaTime = Dt;
            {
                const long Second = 283000;
                var seen = new Seen();
                yield return Count(seen, 0.05f, 33, set: item =>
                {
                    item.m_Timing.m_RepeatCount = 1;
                    item.m_Timing.m_RepeatGap = 0.05f;
                });
                Assert.That(seen.All, Is.EqualTo(Expected(33, k =>
                {
                    long now = Micros(k, Dt);
                    return Shown(now < Second ? now : now - Second);
                })), "an extra run");
                Assert.That(seen.Writes, Is.EqualTo(12), "an extra run");
            }
            {
                var every = new Seen();
                yield return Count(every, 0f, 15, loops: 2);
                var seen = new Seen();
                yield return Count(seen, 0.05f, 15, loops: 2);
                Assert.That(seen.All, Is.EqualTo(AtBoundaries(every, 15)), "two loops");
                Assert.That(seen.Writes, Is.EqualTo(6), "two loops");
            }
        }

        // ---- the clock: a Base Scale of 0 from frame 3 to frame 9 stops the item's time — no new boundary, no rebuild · an
        // Unscaled item counts the unscaled time under a Base Scale of 0.5, a Scaled one the scaled time (frames ticked by hand:
        // the batch's unscaled dt is real time)

        [UnityTest]
        public IEnumerator TF134_TheClock()
        {
            Time.captureDeltaTime = Dt;
            {
                var seen = new Seen();
                yield return Count(seen, 0.05f, 21, before: k =>
                {
                    if (k == 3)
                        FeedbackTimeScale.BaseScale = 0f;
                    if (k == 9)
                        FeedbackTimeScale.BaseScale = 1f;
                });
                // frames 4 … 9 begin at a scale of 0
                Assert.That(seen.All, Is.EqualTo(Expected(21, k => Shown(Micros(k <= 3 ? k : k <= 9 ? 3 : k - 6, Dt)))), "stopped");
                Assert.That(seen.Writes, Is.EqualTo(6), "stopped");
            }
            {
                var hand = new FeedbackScheduler(ContextKind.Test);
                TextMeshProUGUI ut = Text(), st = Text();
                FeedbackPlayer up = Counter(ut, out TMPCountToItem unscaled);
                unscaled.m_UpdateInterval = 0.05f;
                unscaled.m_Timing.m_Clock = ItemClock.Unscaled;
                FeedbackPlayer sp = Counter(st, out TMPCountToItem scaled);
                scaled.m_UpdateInterval = 0.05f;
                up.Bind(hand);
                sp.Bind(hand);
                up.Play(Value(12345));
                sp.Play(Value(12345));
                // the play's own text, then a tick a frame — the k-th tick k frames in
                var u = new List<string> { ut.text };
                var s = new List<string> { st.text };
                int last = EndFrame(Dt * 0.5f) + 1;
                for (int k = 1; k <= last; k++)
                {
                    hand.Tick(new FrameTime(Dt * 0.5f, Dt));
                    u.Add(ut.text);
                    s.Add(st.text);
                }
                m_Players.Remove(up);
                m_Players.Remove(sp);
                up.ReleaseRuntime();
                sp.ReleaseRuntime();
                hand.Shutdown();
                Assert.That(string.Join(" ", u), Is.EqualTo(Expected(last, k => Shown(Micros(k, Dt)))), "Unscaled");
                Assert.That(string.Join(" ", s), Is.EqualTo(Expected(last, k => Shown(Micros(k, Dt * 0.5f)))), "Scaled");
            }
        }

        // ---- fifty numbers with an interval counted at once: once warm, the frames allocate nothing (judged in a player — the
        // editor's SetText(char[]) makes TMP's string)

        static void PlayAll(FeedbackPlayer[] players, double value)
        {
            foreach (FeedbackPlayer p in players)
                p.Play(Value(value));
        }

        [UnityTest]
        public IEnumerator TF138_FrameAllocation()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = Dt;
            var cgo = new GameObject("Canvas", typeof(RectTransform));
            m_Made.Add(cgo);
            cgo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var players = new FeedbackPlayer[50];
            TMP_Text first = null;
            for (int i = 0; i < players.Length; i++)
            {
                TextMeshProUGUI t = Text(cgo.transform);
                players[i] = Counter(t, out TMPCountToItem item);
                item.m_UpdateInterval = 0.05f;
                first ??= t;
            }
            using ProfilerRecorder rec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            foreach (FeedbackPlayer p in players)
                p.EnsureRuntime();
            for (int f = 0; f < 32; f++)
            {
                if (f % 16 == 0)
                    PlayAll(players, 500 + f);
                yield return null;
            }
            foreach (FeedbackPlayer p in players)
                p.Stop(StopMode.Revert);
            for (int f = 0; f < 5; f++)
                yield return null;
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
            int allocating = 0, changed = 0;
            long over = 0;
            int last = Signature(first);
            for (int f = 0; f < 120; f++)
            {
                // a new count every 15 frames — each a whole count of six texts
                if (f % 15 == 0)
                    PlayAll(players, 1000 + f * 37);
                yield return null;
                long d = rec.LastValue - baseline;
                if (f > 2 && d >= 64)
                {
                    allocating++;
                    over += d;
                }
                int now = Signature(first);
                if (now != last)
                    changed++;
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
            Debug.Log($"PROBE TF138 · baseline {baseline} · idle allocating frames {idleAllocating}/31 · allocating frames {allocating}/117 ({over} B) · positive {positive}/5 · changed {changed}/120");
            Assert.That(changed, Is.GreaterThanOrEqualTo(40), "the steps showed in the window — the positive");
            if (Application.isEditor)
                Assert.Ignore("the editor's SetText(char[]) makes TMP's m_text string — judged in a player");
            Assert.That(positive, Is.GreaterThanOrEqualTo(4), "the positive control");
            Assert.That(allocating, Is.LessThanOrEqualTo(idleAllocating + 3), "the counts allocate nothing once warm");
        }
    }
}
