using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests
{
    // the Interval stagger in real frames on a text: each character the item's Duration, one Interval after the one before —
    // the play's length counted from the text when it starts (the nominal Characters where none is counted), every motion on
    // the character's own time, the place cut to the play's count. Read after a frame: the canvas update ran
    [PrebuildSetup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    [PostBuildCleanup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    public sealed class TMPIntervalPlayTests
    {
        const float Dt = 1f / 60f;
        // a character's length and the interval: six frames between neighbours
        const float D = 0.2f;
        const float I = 0.1f;
        const int Nominal = 5;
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
            yield return null;
            Time.captureDeltaTime = 0f;
        }

        GameObject Canvas()
        {
            var cgo = new GameObject("Canvas", typeof(RectTransform));
            m_Made.Add(cgo);
            cgo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            return cgo;
        }

        TMP_Text Text(string text, GameObject canvas = null, bool world = false)
        {
            var go = new GameObject("tmp", typeof(RectTransform));
            m_Made.Add(go);
            if (!world)
                go.transform.SetParent((canvas != null ? canvas : Canvas()).transform, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(600f, 80f);
            TMP_Text t = world ? (TMP_Text)go.AddComponent<TextMeshPro>() : go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            return t;
        }

        FeedbackPlayer Player(GameObject go, TargetItem item, Object target, FeedbackMotion motion, float duration)
        {
            item.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = target, m_Path = "", m_Anchor = "" };
            item.m_Motion = motion;
            item.m_Timing.m_Duration = duration;
            var p = go.AddComponent<FeedbackPlayer>();
            p.m_Items.Add(item);
            m_Players.Add(p);
            return p;
        }

        GameObject Host(string name)
        {
            var go = new GameObject(name);
            m_Made.Add(go);
            return go;
        }

        static TargetItem Interval(TargetItem item, float interval = I, int characters = Nominal, bool backward = false)
        {
            TMPCharacterOrder order = backward ? TMPCharacterOrder.Backward : TMPCharacterOrder.Forward;
            switch (item)
            {
                case TMPCharacterOffsetItem o:
                    o.m_StaggerMode = TMPStaggerMode.Interval;
                    o.m_Interval = interval;
                    o.m_Characters = characters;
                    o.m_Order = order;
                    break;
                case TMPCharacterScaleItem s:
                    s.m_StaggerMode = TMPStaggerMode.Interval;
                    s.m_Interval = interval;
                    s.m_Characters = characters;
                    s.m_Order = order;
                    break;
                case TMPCharacterAlphaItem a:
                    a.m_StaggerMode = TMPStaggerMode.Interval;
                    a.m_Interval = interval;
                    a.m_Characters = characters;
                    a.m_Order = order;
                    break;
            }
            return item;
        }

        static TweenMotion Rise()
        {
            TweenParams p = TweenParams.Default;
            p.m_To = new Vector4(0f, 0.5f, 0f, 0f);
            return new TweenMotion { m_Params = p };
        }

        // from 0 to the same end every play — a backward play runs it back
        static TweenMotion RiseFromZero()
        {
            TweenParams p = TweenParams.Default;
            p.m_Mode = TweenMode.FromTo;
            p.m_From = Vector4.zero;
            p.m_To = new Vector4(0f, 0.5f, 0f, 0f);
            return new TweenMotion { m_Params = p };
        }

        // from 0 to the value found — an Alpha's characters shown one by one
        static TweenMotion AppearFromZero()
        {
            TweenParams p = TweenParams.Default;
            p.m_Mode = TweenMode.From;
            p.m_From = Vector4.zero;
            return new TweenMotion { m_Params = p };
        }

        static OscillateMotion Wave(Vector4 a, float hz) => new OscillateMotion { m_Params = new OscillateParams { m_Amplitude = a, m_Frequency = hz } };

        // the uploaded bottom-left corner minus TMP's own — characterInfo's order, a reverse sort mirrored
        static Vector3 Shift(TMP_Text t, int i)
        {
            TMP_CharacterInfo c = t.textInfo.characterInfo[i];
            Vector3[] v = MeshOf(t, c.materialReferenceIndex).vertices;
            int at = c.vertexIndex;
            if (t.geometrySortingOrder == VertexSortingOrder.Reverse)
                at = t.textInfo.meshInfo[c.materialReferenceIndex].vertexCount - 4 - at;
            return v[at] - c.vertex_BL.position;
        }

        static Mesh MeshOf(TMP_Text t, int material)
        {
            if (material == 0)
                return t.mesh;
            TMP_SubMeshUI[] subs = t.GetComponentsInChildren<TMP_SubMeshUI>(true);
            Material wanted = t.textInfo.meshInfo[material].material;
            foreach (TMP_SubMeshUI s in subs)
                if (s.sharedMaterial == wanted)
                    return s.mesh;
            return subs.Length > 0 ? subs[0].mesh : null;
        }

        // a Rise's progress on a character — its offset over the To (0.5 of the character's size)
        static float Risen(TMP_Text t, int i)
        {
            TMP_CharacterInfo c = t.textInfo.characterInfo[i];
            return Shift(t, i).y / (0.5f * (c.ascender - c.descender));
        }

        // the uploaded bottom-left corner's alpha — characterInfo's order, a reverse sort mirrored
        static byte Alpha(TMP_Text t, int i)
        {
            TMP_CharacterInfo c = t.textInfo.characterInfo[i];
            int at = c.vertexIndex;
            if (t.geometrySortingOrder == VertexSortingOrder.Reverse)
                at = t.textInfo.meshInfo[c.materialReferenceIndex].vertexCount - 4 - at;
            return MeshOf(t, c.materialReferenceIndex).colors32[at].a;
        }

        static float Expected(double seconds, int k, double stretch = 1.0)
        {
            double s = seconds - k * I * stretch;
            s = s < 0.0 ? 0.0 : s > D * stretch ? D * stretch : s;
            return (float)(s / (D * stretch));
        }

        // the frame each character first moves, counted from the play
        IEnumerator FirstMoves(FeedbackPlayer p, TMP_Text t, int[] first)
        {
            for (int i = 0; i < first.Length; i++)
                first[i] = -1;
            int frame = 0;
            while (p.IsPlaying && frame < 600)
            {
                yield return null;
                frame++;
                for (int i = 0; i < first.Length; i++)
                    if (first[i] < 0 && Risen(t, i) > 1e-3f)
                        first[i] = frame;
            }
            yield return null;
        }

        // ---- a play's length follows its characters — the neighbours one interval apart, every character at its end when
        // the item ends

        [UnityTest]
        public IEnumerator TF06_APlaysLengthFollowsItsCharacters([Values(2, 5, 7)] int n)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("1234567".Substring(0, n));
            yield return null;
            FeedbackPlayer p = Player(t.gameObject, Interval(new TMPCharacterOffsetItem()), t, Rise(), D);
            PlaybackHandle h = p.Play();
            Assert.That(p.GetDuration(h), Is.EqualTo(D + (n - 1) * I).Within(1e-4f), "the play's length");
            var first = new int[n];
            yield return FirstMoves(p, t, first);
            for (int i = 1; i < n; i++)
                Assert.That(first[i] - first[i - 1], Is.InRange(5, 7), $"{n} characters · {i} moves an interval after {i - 1} ({first[i - 1]} → {first[i]})");
            for (int i = 0; i < n; i++)
                Assert.That(Risen(t, i), Is.EqualTo(1f).Within(1e-3f), $"{n} characters · {i} at its end");
        }

        // ---- a text set in the frame of the play is counted as set — one rebuild in that frame, for one item or two

        [UnityTest]
        public IEnumerator TF06b_ATextSetInTheFrameOfThePlay([Values(1, 2)] int items)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12");
            yield return null;
            yield return null;
            var players = new List<FeedbackPlayer>();
            for (int k = 0; k < items; k++)
            {
                FeedbackPlayer p = Player(Host("host" + k), Interval(k == 0 ? (TargetItem)new TMPCharacterOffsetItem() : new TMPCharacterScaleItem()), t, k == 0 ? (FeedbackMotion)Rise() : Wave(new Vector4(0.2f, 0f, 0f, 0f), 2f), D);
                p.EnsureRuntime();
                players.Add(p);
            }
            yield return null;
            int rebuilds = 0;
            Action<TMP_TextInfo> count = _ => rebuilds++;
            t.OnPreRenderText += count;
            t.SetText("1234567");
            var lengths = new List<float>();
            foreach (FeedbackPlayer p in players)
                lengths.Add(p.GetDuration(p.Play()));
            yield return null;
            t.OnPreRenderText -= count;
            Assert.That(rebuilds, Is.EqualTo(1), "one rebuild in the frame");
            foreach (float length in lengths)
                Assert.That(length, Is.EqualTo(D + 6 * I).Within(1e-4f), "the seven characters set — not the two shown");
        }

        // ---- the nominal length where no count is read: a text outside a canvas, an inactive one, one under an inactive
        // canvas, an inactive world text; a disabled Canvas component still counts (the control)

        [UnityTest]
        public IEnumerator TF06c_TheNominalLengthWhereNothingIsCounted([Values(0, 1, 2, 3, 4)] int place)
        {
            Time.captureDeltaTime = Dt;
            GameObject canvas = place == 0 || place == 4 ? null : Canvas();
            TMP_Text t;
            if (place == 0)
            {
                var go = new GameObject("tmp", typeof(RectTransform));
                m_Made.Add(go);
                t = go.AddComponent<TextMeshProUGUI>();
                t.text = "12";
            }
            else
                t = Text("12", canvas, place == 4);
            yield return null;
            yield return null;
            FeedbackPlayer p = Player(Host("host"), Interval(new TMPCharacterOffsetItem()), t, Rise(), D);
            p.EnsureRuntime();
            switch (place)
            {
                case 1:
                case 4:
                    t.gameObject.SetActive(false);
                    break;
                case 2:
                    canvas.SetActive(false);
                    break;
                case 3:
                    canvas.GetComponent<Canvas>().enabled = false;
                    break;
            }
            yield return null;
            t.SetText("1234567");
            PlaybackHandle h = p.Play();
            float expected = place == 3 ? D + 6 * I : D + (Nominal - 1) * I;
            Assert.That(p.GetDuration(h), Is.EqualTo(expected).Within(1e-4f), place == 3 ? "a disabled Canvas component counts" : "the nominal length");
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        // ---- a play's stretch — the item's Randomize Duration or the player's Duration Multiplier — stretches the interval
        // with the duration

        [UnityTest]
        public IEnumerator TF06d_AStretchStretchesTheIntervalToo([Values(false, true)] bool multiplier)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            yield return null;
            TargetItem item = Interval(new TMPCharacterOffsetItem());
            FeedbackPlayer p = Player(t.gameObject, item, t, Rise(), D);
            if (multiplier)
                p.m_DurationMultiplier = 2f;
            else
            {
                item.m_Random.m_RandomizeDuration = true;
                item.m_Random.m_DurationRange = new Vector2(2f, 2f);
            }
            PlaybackHandle h = p.Play();
            Assert.That(p.GetDuration(h), Is.EqualTo(2f * (D + 4 * I)).Within(1e-4f), "twice the length");
            var first = new int[5];
            yield return FirstMoves(p, t, first);
            for (int i = 1; i < 5; i++)
                Assert.That(first[i] - first[i - 1], Is.InRange(11, 13), $"{i} moves two intervals after {i - 1}");
            for (int i = 0; i < 5; i++)
                Assert.That(Risen(t, i), Is.EqualTo(1f).Within(1e-3f), $"{i} at its end");
        }

        // ---- a seek past the nominal length places each character on its own time · a backward play starts from the last

        [UnityTest]
        public IEnumerator TF07_SeekAndABackwardPlay()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("1234567");
            yield return null;
            FeedbackPlayer p = Player(t.gameObject, Interval(new TMPCharacterOffsetItem()), t, RiseFromZero(), D);
            PlaybackHandle h = p.Play();
            Assert.That(p.GetDuration(h), Is.EqualTo(D + 6 * I).Within(1e-4f));
            yield return null;
            Assert.That(p.Seek(0.7f), Is.True, "a seek past the nominal 0.6 s");
            yield return null;
            for (int k = 0; k < 7; k++)
                Assert.That(Risen(t, k), Is.EqualTo(Expected(0.7 + Dt, k)).Within(2e-3f), $"{k} at its own time");
            int guard = 0;
            while (p.IsPlaying && ++guard < 300)
                yield return null;
            yield return null;
            PlaybackHandle back = p.Play(PlayArgs.Default.WithDirection(PlayerDirection.Backward));
            Assert.That(p.IsPlaying, Is.True, "a backward play is taken");
            Assert.That(p.GetDuration(back), Is.EqualTo(D + 6 * I).Within(1e-4f));
            for (int f = 0; f < 4; f++)
                yield return null;
            Assert.That(Risen(t, 6), Is.LessThan(0.9f), "the last character goes back first");
            Assert.That(Risen(t, 0), Is.EqualTo(1f).Within(1e-3f), "the first waits at its end");
        }

        // ---- characters added during a play (a Count To on the text) move with the last place of the count read

        [UnityTest]
        public IEnumerator TF08_CharactersAddedDuringAPlay()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("1");
            yield return null;
            yield return null;
            FeedbackPlayer p = Player(t.gameObject, new TMPCountToItem { m_From = 1, m_To = 99999, m_Format = "{0:0}" }, t, new TweenMotion { m_Params = TweenParams.Default }, 0.5f);
            TargetItem rise = Interval(new TMPCharacterOffsetItem());
            rise.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = t, m_Path = "", m_Anchor = "" };
            rise.m_Motion = Wave(new Vector4(0f, 0.3f, 0f, 0f), 2f);
            rise.m_Timing.m_Duration = 0.6f;
            p.m_Items.Add(rise);
            p.Play();
            int grown = 0;
            float worst = 0f;
            for (int f = 0; f < 40; f++)
            {
                yield return null;
                int n = t.textInfo.characterCount;
                if (n < 2)
                    continue;
                grown++;
                float y0 = Shift(t, 0).y;
                for (int i = 1; i < n; i++)
                    worst = Mathf.Max(worst, Mathf.Abs(Shift(t, i).y - y0));
            }
            Assert.That(grown, Is.GreaterThan(10), "the text grew during the play");
            Assert.That(worst, Is.LessThan(1e-3f), "every character moves with the one counted at the start");
            LogAssert.NoUnexpectedReceived();
        }

        // ---- a driven play (a Timeline clip) runs the nominal length: fewer characters hold their end, more take the last
        // place

        [UnityTest]
        public IEnumerator TF09_ADrivenPlayRunsTheNominalLength([Values(2, 7)] int n)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("1234567".Substring(0, n));
            yield return null;
            FeedbackPlayer p = Player(t.gameObject, Interval(new TMPCharacterOffsetItem()), t, Rise(), D);
            PlaybackHandle h = p.Play(PlayArgs.Default.WithDriven());
            Assert.That(p.GetDuration(h), Is.EqualTo(D + (Nominal - 1) * I).Within(1e-4f), "the nominal length");
            Assert.That(p.Seek(0.5f), Is.True);
            yield return null;
            for (int k = 0; k < n; k++)
                Assert.That(Risen(t, k), Is.EqualTo(Expected(0.5, Math.Min(k, Nominal - 1))).Within(2e-3f), $"{n} characters · {k} at the place {Math.Min(k, Nominal - 1)}");
        }

        // ---- Share as before: the Interval fields change nothing while the mode is Share

        [UnityTest]
        public IEnumerator TF10_ShareIsUnchanged()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text a = Text("12345");
            TMP_Text b = Text("12345");
            yield return null;
            FeedbackPlayer pa = Player(a.gameObject, new TMPCharacterOffsetItem(), a, Rise(), 0.5f);
            var set = new TMPCharacterOffsetItem { m_Interval = 0.3f, m_Characters = 9 };
            FeedbackPlayer pb = Player(b.gameObject, set, b, Rise(), 0.5f);
            Assert.That(set.m_StaggerMode, Is.EqualTo(TMPStaggerMode.Share), "the default");
            pa.Play();
            pb.Play();
            int differ = 0;
            for (int f = 0; f < 36; f++)
            {
                yield return null;
                for (int i = 0; i < 5; i++)
                {
                    Vector3 x = Shift(a, i), z = Shift(b, i);
                    if (BitConverter.SingleToInt32Bits(x.x) != BitConverter.SingleToInt32Bits(z.x) || BitConverter.SingleToInt32Bits(x.y) != BitConverter.SingleToInt32Bits(z.y))
                        differ++;
                }
            }
            Assert.That(differ, Is.Zero, "the same bits frame by frame");
        }

        // ---- a play's length stretches the item's runs only: its Delay and its repeat gap stay as set

        [UnityTest]
        public IEnumerator TF23_TheDelayAndTheRepeatGapStayAsSet()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t5 = Text("12345");
            TMP_Text t12 = Text("123456789012");
            yield return null;
            var texts = new[] { t5, t12 };
            var lengths = new float[2];
            for (int k = 0; k < 2; k++)
            {
                TargetItem item = Interval(new TMPCharacterOffsetItem(), 0.05f);
                item.m_Timing.m_Delay = 0.5f;
                item.m_Timing.m_RepeatCount = 1;
                item.m_Timing.m_RepeatGap = 0.3f;
                FeedbackPlayer p = Player(Host("host" + k), item, texts[k], Rise(), D);
                lengths[k] = p.GetDuration(p.Play());
            }
            int first = -1;
            for (int f = 1; f <= 90 && first < 0; f++)
            {
                yield return null;
                if (Risen(t12, 0) > 1e-3f)
                    first = f;
            }
            Assert.That(lengths[0], Is.EqualTo(0.5f + 2f * (D + 4 * 0.05f) + 0.3f).Within(1e-4f), "five characters: the nominal length");
            Assert.That(lengths[1], Is.EqualTo(0.5f + 2f * (D + 11 * 0.05f) + 0.3f).Within(1e-4f), "twelve characters: the runs grow, the Delay and the gap do not");
            Assert.That(first, Is.InRange(30, 32), "the first character starts after the 0.5 s Delay");
        }

        // ---- a nominal length of 0 (Duration 0 over one character) still spreads the counted characters an interval apart

        [UnityTest]
        public IEnumerator TF24_ANominalLengthOfZeroStillStaggers()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            yield return null;
            FeedbackPlayer p = Player(t.gameObject, Interval(new TMPCharacterAlphaItem(), 0.05f, 1), t, AppearFromZero(), 0f);
            Assert.That(p.GetDuration(p.Play()), Is.EqualTo(4 * 0.05f).Within(1e-4f), "four intervals");
            for (int f = 0; f < 4; f++)
                yield return null;
            Assert.That(Alpha(t, 0), Is.EqualTo(255), "the first shown");
            Assert.That(Alpha(t, 4), Is.EqualTo(0), "the last not yet");
        }

        // ---- an infinite length — an Interval of +inf, or a Duration of +inf with Infinite off — plays as Share's endless
        // item: the first character moves at once (the control: Share)

        [UnityTest]
        public IEnumerator TF25_AnInfiniteLengthStarts([Values(0, 1, 2)] int kind)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            yield return null;
            TargetItem item = new TMPCharacterOffsetItem();
            if (kind == 0)
                Interval(item, float.PositiveInfinity);
            else if (kind == 1)
                Interval(item, 0.05f);
            FeedbackPlayer p = Player(t.gameObject, item, t, Wave(new Vector4(0f, 0.3f, 0f, 0f), 2f), kind == 0 ? D : float.PositiveInfinity);
            float length = p.GetDuration(p.Play());
            for (int f = 0; f < 10; f++)
                yield return null;
            Assert.That(length, Is.EqualTo(float.PositiveInfinity), "an endless play");
            Assert.That(Mathf.Abs(Risen(t, 0)), Is.GreaterThan(1e-3f), "the first character moves");
        }

        // ---- a stored Interval below 0 or NaN acts as 0: every character together

        [UnityTest]
        public IEnumerator TF26_AnIntervalBelowZeroOrNaNActsAsZero([Values(float.NaN, -0.05f)] float interval)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            yield return null;
            FeedbackPlayer p = Player(t.gameObject, Interval(new TMPCharacterOffsetItem(), interval), t, Rise(), D);
            Assert.That(p.GetDuration(p.Play()), Is.EqualTo(D).Within(1e-4f), "the length at Interval 0");
            for (int f = 0; f < 6; f++)
                yield return null;
            Assert.That(Risen(t, 0), Is.GreaterThan(0.2f), "on its way at 0.1 s");
            for (int k = 1; k < 5; k++)
                Assert.That(Risen(t, k), Is.EqualTo(Risen(t, 0)).Within(1e-3f), $"{k} with the first");
        }

        // ---- a forward play refused once the policy ran (its token canceled by the play the policy stopped) rebuilds no
        // text: the characters are counted when the play is accepted

        sealed class CancelOnEnd : IPlaybackListener
        {
            internal System.Threading.CancellationTokenSource Source;
            public void OnPlaybackEnded(PlaybackHandle handle, PlaybackEnd end) => Source?.Cancel();
        }

        [UnityTest]
        public IEnumerator TF27_ARefusedPlayRebuildsNoText()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12");
            yield return null;
            FeedbackPlayer p = Player(t.gameObject, Interval(new TMPCharacterOffsetItem(), 0.05f), t, Rise(), 0.5f);
            var cancel = new CancelOnEnd();
            p.Play(PlayArgs.Default.WithListener(cancel));
            yield return null;
            using (var source = new System.Threading.CancellationTokenSource())
            {
                cancel.Source = source;
                int rebuilds = 0;
                Action<TMP_TextInfo> count = _ => rebuilds++;
                t.OnPreRenderText += count;
                t.SetText("1234567");
                var args = PlayArgs.Default;
                p.Play(in args, source.Token);
                t.OnPreRenderText -= count;
                Assert.That(source.IsCancellationRequested, Is.True, "the stopped play canceled the token");
                Assert.That(p.IsPlaying, Is.False, "refused");
                Assert.That(rebuilds, Is.Zero, "no rebuild in the call");
            }
        }

        // ---- a backward play whose counted length has no end (one nominal character, an Interval of +inf) is refused

        [UnityTest]
        public IEnumerator TF28_ABackwardPlayOfACountedEndlessLengthIsRefused()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12");
            yield return null;
            FeedbackPlayer p = Player(t.gameObject, Interval(new TMPCharacterOffsetItem(), float.PositiveInfinity, 1), t, Rise(), D);
            p.Play(PlayArgs.Default.WithDirection(PlayerDirection.Backward));
            Assert.That(p.IsPlaying, Is.False, "refused");
        }

        // ---- every motion on the character's own time: an Oscillate's character k is the first one k intervals late · a
        // Wiggle character waits before its turn and moves after it

        [UnityTest]
        public IEnumerator TF30_EveryMotionOnTheCharactersTime([Values(false, true)] bool wiggle)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            yield return null;
            FeedbackMotion motion = wiggle
                ? new WiggleMotion { m_Params = new WiggleParams { m_Amplitude = new Vector4(0f, 0.3f, 0f, 0f), m_Frequency = 3f, m_Octaves = 1 } }
                : (FeedbackMotion)Wave(new Vector4(0f, 0.3f, 0f, 0f), 2f);
            FeedbackPlayer p = Player(t.gameObject, Interval(new TMPCharacterOffsetItem()), t, motion, 0.5f);
            p.Play();
            var y = new List<float[]>();
            for (int f = 0; f < 50; f++)
            {
                yield return null;
                var row = new float[5];
                for (int i = 0; i < 5; i++)
                    row[i] = Shift(t, i).y;
                y.Add(row);
            }
            if (!wiggle)
            {
                float worst = 0f;
                for (int k = 1; k < 5; k++)
                    for (int f = 6 * k + 1; f < 6 * k + 29 && f < y.Count; f++)
                        worst = Mathf.Max(worst, Mathf.Abs(y[f][k] - y[f - 6 * k][0]));
                Assert.That(worst, Is.LessThan(1e-3f), "the character k is the first k intervals late");
            }
            else
            {
                for (int k = 1; k < 5; k++)
                {
                    float before = 0f, after = 0f;
                    for (int f = 1; f < 6 * k - 1; f++)
                        before = Mathf.Max(before, Mathf.Abs(y[f][k] - y[0][k]));
                    for (int f = 6 * k + 1; f < 6 * k + 20 && f < y.Count; f++)
                        after = Mathf.Max(after, Mathf.Abs(y[f][k] - y[0][k]));
                    Assert.That(before, Is.LessThan(1e-4f), $"{k} waits before its turn");
                    Assert.That(after, Is.GreaterThan(1e-3f), $"{k} moves after its turn");
                }
            }
        }

        // ---- Backward from the right · a space takes a place

        [UnityTest]
        public IEnumerator TF31_BackwardAndASpace([Values(false, true)] bool backward)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text(backward ? "12345" : "12 34");
            yield return null;
            FeedbackPlayer p = Player(t.gameObject, Interval(new TMPCharacterOffsetItem(), backward: backward), t, Rise(), D);
            p.Play();
            var first = new int[5];
            yield return FirstMoves(p, t, first);
            if (backward)
            {
                for (int i = 3; i >= 0; i--)
                    Assert.That(first[i] - first[i + 1], Is.InRange(5, 7), $"{i} moves an interval after {i + 1}");
            }
            else
            {
                Assert.That(first[3] - first[0], Is.InRange(17, 19), "the space took a place — the fourth character three intervals after the first");
                Assert.That(first[4] - first[3], Is.InRange(5, 7));
            }
        }

        // ---- a Hold keeps one value for every character (the item's, as a Share stagger)

        [UnityTest]
        public IEnumerator TF32_AHoldKeepsOneValue()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            yield return null;
            FeedbackPlayer p = Player(t.gameObject, Interval(new TMPCharacterOffsetItem()), t, Rise(), D);
            p.Play();
            for (int f = 0; f < 15; f++)
                yield return null;
            p.Stop(StopMode.Hold);
            yield return null;
            yield return null;
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 5; i++)
            {
                min = Mathf.Min(min, Risen(t, i));
                max = Mathf.Max(max, Risen(t, i));
            }
            Assert.That(max - min, Is.LessThan(1e-3f), "one kept value for every character");
            Assert.That(min, Is.GreaterThan(0.01f), "a value the item reached");
        }

        // ---- a Motion Driver (no play, no end): the nominal count and every character an interval later

        [UnityTest]
        public IEnumerator TF36_AMotionDriver()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            yield return null;
            var go = new GameObject("driver");
            go.SetActive(false);
            m_Made.Add(go);
            var d = go.AddComponent<MotionDriver>();
            TargetItem item = Interval(new TMPCharacterOffsetItem());
            item.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = t, m_Path = "", m_Anchor = "" };
            item.m_Motion = Wave(new Vector4(0f, 0.3f, 0f, 0f), 2f);
            d.m_Item = item;
            d.m_Mode = MotionDriverMode.Loop;
            go.SetActive(true);
            var y = new List<float[]>();
            for (int f = 0; f < 40; f++)
            {
                yield return null;
                var row = new float[5];
                for (int i = 0; i < 5; i++)
                    row[i] = Shift(t, i).y;
                y.Add(row);
            }
            float worst = 0f, moved = 0f;
            for (int f = 7; f < 40; f++)
            {
                worst = Mathf.Max(worst, Mathf.Abs(y[f][1] - y[f - 6][0]));
                moved = Mathf.Max(moved, Mathf.Abs(y[f][0]));
            }
            Assert.That(moved, Is.GreaterThan(1e-2f), "the driver moves the characters");
            Assert.That(worst, Is.LessThan(1e-3f), "the second is the first an interval late");
            LogAssert.NoUnexpectedReceived();
        }

        // ---- a repeat keeps the count its play started with — the text grown in between changes no length

        [UnityTest]
        public IEnumerator TF38_ARepeatKeepsThePlaysCount()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12");
            yield return null;
            TargetItem item = Interval(new TMPCharacterOffsetItem());
            item.m_Timing.m_RepeatCount = 1;
            FeedbackPlayer p = Player(t.gameObject, item, t, Wave(new Vector4(0f, 0.3f, 0f, 0f), 2f), D);
            PlaybackHandle h = p.Play();
            Assert.That(p.GetDuration(h), Is.EqualTo(2f * (D + I)).Within(1e-4f), "two runs of two characters");
            int frames = 0;
            float worst = 0f;
            while (p.IsPlaying && frames < 300)
            {
                yield return null;
                frames++;
                if (frames == 3)
                    t.SetText("12345");
                if (frames > 20 && t.textInfo.characterCount == 5)
                {
                    float y1 = Shift(t, 1).y;
                    for (int i = 2; i < 5; i++)
                        worst = Mathf.Max(worst, Mathf.Abs(Shift(t, i).y - y1));
                }
            }
            Assert.That(frames, Is.InRange(34, 39), "the play ends after its two runs");
            Assert.That(worst, Is.LessThan(1e-3f), "the characters past the count move with the last place");
        }

        // ---- the frame allocation: Interval items playing while their text is rebuilt every frame and played every frame (the
        // play's count read — a ForceMeshUpdate of a dirty text) allocate in no more frames past the run's median idle frame
        // than the idle window does (three to spare) · the positive control

        [UnityTest]
        public IEnumerator TF19_FrameAllocation()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("G1 characters");
            var players = new List<FeedbackPlayer>
            {
                Player(t.gameObject, Interval(new TMPCharacterOffsetItem()), t, Wave(new Vector4(0f, 0.2f, 0f, 0f), 2f), 5f),
                Player(t.gameObject, Interval(new TMPCharacterScaleItem()), t, Wave(new Vector4(0.2f, 0f, 0f, 0f), 3f), 5f),
                Player(t.gameObject, Interval(new TMPCharacterAlphaItem()), t, Wave(new Vector4(0.3f, 0f, 0f, 0f), 1f), 5f),
            };
            using ProfilerRecorder rec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            foreach (FeedbackPlayer p in players)
            {
                p.EnsureRuntime();
                p.Play();
            }
            for (int f = 0; f < 20; f++)
            {
                t.characterSpacing = (f & 1) == 0 ? 1f : 0f;
                players[f % 3].Play();
                yield return null;
            }
            foreach (FeedbackPlayer p in players)
                p.Stop(StopMode.Revert);
            for (int f = 0; f < 5; f++)
                yield return null;
            var idle = new List<long>();
            for (int f = 0; f < 31; f++)
            {
                t.characterSpacing = (f & 1) == 0 ? 1f : 0f;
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
            for (int f = 0; f < 120; f++)
            {
                t.characterSpacing = (f & 1) == 0 ? 1f : 0f;
                players[f % 3].Play();
                yield return null;
                long d = rec.LastValue - baseline;
                if (f > 2 && d >= 64)
                {
                    allocating++;
                    over += d;
                }
                TMP_CharacterInfo c = t.textInfo.characterInfo[0];
                Vector3 v0 = t.textInfo.meshInfo[0].vertices[c.vertexIndex];
                if (v0 != c.vertex_BL.position)
                    moved++;
            }
            int positive = 0;
            for (int f = 0; f < 5; f++)
            {
                _ = new byte[8192];
                yield return null;
                if (rec.LastValue - baseline >= 4000)
                    positive++;
            }
            Debug.Log($"PROBE TF19 · baseline {baseline} · idle allocating frames {idleAllocating}/31 · allocating frames {allocating}/117 ({over} B) · positive {positive}/5 · moved {moved}/120");
            Assert.That(moved, Is.GreaterThan(60), "the characters moved in the window — the positive");
            Assert.That(positive, Is.GreaterThanOrEqualTo(4), "the positive control");
            Assert.That(allocating, Is.LessThanOrEqualTo(idleAllocating + 3), "the plays allocate nothing once warm");
        }
    }
}
