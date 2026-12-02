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
    // a play's value in real frames: TMP/Count To under To Source Play Value counts to it (its To without one) · the flow
    // items that play other players hand it on · two plays on one Count To count to the later one's · no allocation once warm
    // in a player
    [PrebuildSetup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    [PostBuildCleanup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    public sealed class PlayValuePlayTests
    {
        const float Dt = 1f / 60f;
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

        TMP_Text Text()
        {
            var cgo = new GameObject("Canvas", typeof(RectTransform));
            m_Made.Add(cgo);
            cgo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var go = new GameObject("tmp", typeof(RectTransform));
            go.transform.SetParent(cgo.transform, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(600f, 80f);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = "0";
            return t;
        }

        FeedbackPlayer Host(params FeedbackItem[] items)
        {
            var go = new GameObject("host");
            m_Made.Add(go);
            var p = go.AddComponent<FeedbackPlayer>();
            p.m_Items.AddRange(items);
            m_Players.Add(p);
            return p;
        }

        static TweenMotion Count()
        {
            TweenParams p = TweenParams.Default;
            p.m_To = Vector4.one;
            return new TweenMotion { m_Params = p };
        }

        // a Count To on its own text: 0 to the To (100), or to the play's value under Play Value
        FeedbackPlayer Counter(TMP_Text t, TMPCountSource source, string format = "{0:0}", float duration = 0.1f)
        {
            var item = new TMPCountToItem { m_From = 0, m_To = 100, m_Format = format, m_ToSource = source, m_Motion = Count() };
            item.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = t, m_Path = "", m_Anchor = "" };
            item.m_Timing.m_Duration = duration;
            return Host(item);
        }

        static IEnumerator Ended(params FeedbackPlayer[] players)
        {
            for (int guard = 0; guard < 600; guard++)
            {
                bool playing = false;
                foreach (FeedbackPlayer p in players)
                    playing |= p.IsPlaying;
                if (!playing)
                    break;
                yield return null;
            }
            yield return null;
        }

        // the characters shown, read without the text getter (a player's getter makes a string after a SetText(char[]))
        static int Signature(TMP_Text t)
        {
            TMP_TextInfo info = t.textInfo;
            int s = info.characterCount;
            for (int i = 0; i < info.characterCount; i++)
                s = s * 31 + info.characterInfo[i].character;
            return s;
        }

        static double Shown(TMP_Text t) => double.Parse(t.text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture);

        // ---- Play Value counts to the play's value — 12345, −3 · a play without one counts to To · Field reads no value · a
        // grouped format · a backward play counts down from the play's value · a seek lands on the play's value's count

        [UnityTest]
        public IEnumerator TF18_TheCountToTakesThePlaysValue()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text();
            TMP_Text field = Text();
            TMP_Text grouped = Text();
            yield return null;
            FeedbackPlayer p = Counter(t, TMPCountSource.PlayValue);
            FeedbackPlayer f = Counter(field, TMPCountSource.Field);
            FeedbackPlayer g = Counter(grouped, TMPCountSource.PlayValue, "{0:#,0}");
            p.Play(PlayArgs.Default.WithValue(12345));
            f.Play(PlayArgs.Default.WithValue(7));
            g.Play(PlayArgs.Default.WithValue(12345));
            yield return Ended(p, f, g);
            Assert.That(t.text, Is.EqualTo("12345"), "Play Value — the play's value");
            Assert.That(field.text, Is.EqualTo("100"), "Field reads no value");
            Assert.That(grouped.text, Is.EqualTo("12,345"), "the format");
            p.Play(PlayArgs.Default.WithValue(-3));
            yield return Ended(p);
            Assert.That(t.text, Is.EqualTo("-3"), "a negative value");
            p.Play();
            yield return Ended(p);
            Assert.That(t.text, Is.EqualTo("100"), "no value — the To");

            p.Play(PlayArgs.Default.WithValue(40).WithDirection(PlayerDirection.Backward));
            yield return null;
            yield return null;
            Assert.That(Shown(t), Is.InRange(1, 40), "backward — down from the play's value, not the To: " + t.text);
            yield return Ended(p);
            Assert.That(t.text, Is.EqualTo("0"), "backward ends at From");

            FeedbackPlayer slow = Counter(Text(), TMPCountSource.PlayValue, "{0:0}", 1f);
            TMP_Text st = (TMP_Text)((TMPCountToItem)slow.m_Items[0]).m_Target.m_Object;
            yield return null;
            slow.Play(PlayArgs.Default.WithValue(10));
            yield return null;
            Assert.That(slow.Seek(0.5f), Is.True, "the seek");
            yield return null;
            Assert.That(Shown(st), Is.InRange(0, 10), "a seek counts the play's value: " + st.text);
        }

        // ---- the flow items hand the value on: Play Player (Pass The Value on · off · a parent without one), Random Player,
        // Player Control's Play, a timed Player Chain — and its copy when the parent turns backward

        [UnityTest]
        public IEnumerator TF17b_PassTheValue([Values(0, 1, 2, 3, 4, 5)] int place)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text();
            yield return null;
            FeedbackPlayer child = Counter(t, TMPCountSource.PlayValue);
            FeedbackItem item;
            string expected = "42";
            bool withValue = true;
            switch (place)
            {
                case 0:
                    item = new PlayPlayerItem { m_Player = child };
                    break;
                case 1:
                {
                    var off = new PlayPlayerItem { m_Player = child };
                    off.m_Play.m_PassValue = false;
                    item = off;
                    expected = "100";
                    break;
                }
                case 2:
                    item = new PlayPlayerItem { m_Player = child };
                    withValue = false;
                    expected = "100";
                    break;
                case 3:
                {
                    var random = new RandomPlayerItem();
                    random.m_Entries.Add(new WeightedPlayer { m_Player = child, m_Weight = 1f });
                    item = random;
                    break;
                }
                case 4:
                {
                    var control = new PlayerControlItem { m_Action = PlayerControlAction.Play };
                    control.m_Players.Add(child);
                    item = control;
                    break;
                }
                default:
                {
                    var chain = new PlayerChainItem();
                    chain.m_Entries.Add(new ChainEntry { m_Player = child, m_Delay = 0.05f, m_Wait = false });
                    chain.m_Entries.Add(new ChainEntry { m_Player = child, m_Delay = 0.6f, m_Wait = false });
                    item = chain;
                    break;
                }
            }
            FeedbackPlayer parent = Host(item);
            yield return null;
            parent.Play(withValue ? PlayArgs.Default.WithValue(42) : PlayArgs.Default);
            if (place < 5)
            {
                yield return Ended(parent, child);
                Assert.That(t.text, Is.EqualTo(expected), "the child's count");
                yield break;
            }
            // the timed chain: its first entry plays at 0.05 s; turned at 0.3 s, it crosses that entry backward from the copy
            for (int i = 0; i < 18; i++)
                yield return null;
            Assert.That(t.text, Is.EqualTo("42"), "the chain's first play");
            parent.PlayFromEvent(false);
            double most = 0;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                most = Math.Max(most, Shown(t));
            }
            Assert.That(most, Is.LessThanOrEqualTo(42), "turned backward, the chain's copy still carries the value");
            Assert.That(t.text, Is.EqualTo("0"), "the backward play ends at From");
        }

        // ---- two plays at once on one Count To (Overlap): both count to the later one's value

        [UnityTest]
        public IEnumerator TF55_TwoPlaysCountToTheLaterValue()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text();
            yield return null;
            FeedbackPlayer p = Counter(t, TMPCountSource.PlayValue, "{0:0}", 0.5f);
            p.m_Policy = PlayPolicy.Overlap;
            p.m_MaxOverlap = 2;
            p.Play(PlayArgs.Default.WithValue(10));
            for (int i = 0; i < 6; i++)
                yield return null;
            p.Play(PlayArgs.Default.WithValue(500));
            yield return null;
            yield return null;
            Assert.That(Shown(t), Is.GreaterThan(10), "the earlier play now counts to the later value: " + t.text);
            yield return Ended(p);
            Assert.That(t.text, Is.EqualTo("500"), "the later play's value");
        }

        // ---- a Count To counting to a new value every frame allocates nothing once warm — judged in a player (the editor's
        // SetText(char[]) makes TMP's string)

        [UnityTest]
        public IEnumerator TF52_FrameAllocation()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text();
            // a play of length 0 shows its value at once — a new number every frame
            FeedbackPlayer p = Counter(t, TMPCountSource.PlayValue, "{0:0}", 0f);
            using ProfilerRecorder rec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            p.EnsureRuntime();
            for (int f = 0; f < 20; f++)
            {
                p.Play(PlayArgs.Default.WithValue(f * 37 + 1));
                yield return null;
            }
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
            int last = Signature(t);
            for (int f = 0; f < 120; f++)
            {
                p.Play(PlayArgs.Default.WithValue(f * 7919 % 100000));
                yield return null;
                long d = rec.LastValue - baseline;
                if (f > 2 && d >= 64)
                {
                    allocating++;
                    over += d;
                }
                int now = Signature(t);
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
            Debug.Log($"PROBE TF52 · baseline {baseline} · idle allocating frames {idleAllocating}/31 · allocating frames {allocating}/117 ({over} B) · positive {positive}/5 · changed {changed}/120");
            Assert.That(changed, Is.GreaterThan(60), "the number changed in the window — the positive");
            if (Application.isEditor)
                Assert.Ignore("the editor's SetText(char[]) makes TMP's m_text string — judged in a player");
            Assert.That(positive, Is.GreaterThanOrEqualTo(4), "the positive control");
            Assert.That(allocating, Is.LessThanOrEqualTo(idleAllocating + 3), "the plays allocate nothing once warm");
        }

        // ---- a play's start reads the text it will put back: a Count To and a Set Text played again and again, the text set
        // before each play — as a string, no allocation; with SetText(char[]), the first read after it makes a string (the
        // documentation says so — judged in a player: the editor's SetText(char[]) makes TMP's string itself)

        static readonly char[] s_Number = "12,345".ToCharArray();

        [UnityTest]
        public IEnumerator TF65_TheTextReadAtAPlaysStart([Values(false, true)] bool chars)
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text(), s = Text();
            FeedbackPlayer count = Counter(t, TMPCountSource.Field, "{0:0}", 0f);
            var set = new TMPTextItem { m_Text = "set", m_Motion = new SetMotion() };
            set.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = s, m_Path = "", m_Anchor = "" };
            FeedbackPlayer text = Host(set);
            using ProfilerRecorder rec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            count.EnsureRuntime();
            text.EnsureRuntime();
            for (int f = 0; f < 20; f++)
            {
                Again(count, t, chars);
                Again(text, s, chars);
                yield return null;
            }
            count.Restore();
            text.Restore();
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
                if (v - baseline >= 32)
                    idleAllocating++;
            int allocating = 0;
            for (int f = 0; f < 120; f++)
            {
                Again(count, t, chars);
                Again(text, s, chars);
                yield return null;
                if (f > 2 && rec.LastValue - baseline >= 32)
                    allocating++;
            }
            int positive = 0;
            for (int f = 0; f < 5; f++)
            {
                _ = new byte[8192];
                yield return null;
                if (rec.LastValue - baseline >= 4000)
                    positive++;
            }
            Debug.Log($"PROBE TF65 chars {chars} · baseline {baseline} · idle allocating frames {idleAllocating}/31 · allocating frames {allocating}/117 · positive {positive}/5");
            if (Application.isEditor)
                Assert.Ignore("the editor's SetText(char[]) makes TMP's string itself — judged in a player");
            Assert.That(positive, Is.GreaterThanOrEqualTo(4), "the positive control");
            if (chars)
                Assert.That(allocating, Is.GreaterThanOrEqualTo(117 - 3), "a string at each play's start — if TMP keeps it now, the documentation's sentence goes");
            else
                Assert.That(allocating, Is.LessThanOrEqualTo(idleAllocating + 3), "a text set as a string: no allocation");
        }

        // the play put back first (a Restore — the play of length 0 has ended, a Revert would not reach it), then the text set
        // again and the play started — a string, or characters
        static void Again(FeedbackPlayer p, TMP_Text t, bool chars)
        {
            p.Restore();
            if (chars)
                t.SetText(s_Number, 0, s_Number.Length);
            else
                t.text = "12,345";
            p.Play();
        }

        // ---- in a player, TMP's text getter gives the text from before a SetText(char[]) after the first read: when other
        // code read the text first, the play puts back that older text (the documentation says so). The editor's
        // SetText(char[]) keeps TMP's string, so there the play puts back the text it set

        [UnityTest]
        public IEnumerator TF66_PuttingBackAfterAnotherRead([Values(false, true)] bool readFirst)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text();
            t.text = "before";
            yield return null;
            FeedbackPlayer p = Counter(t, TMPCountSource.Field, "{0:0}", 0.2f);
            t.SetText(s_Number, 0, s_Number.Length);
            string read = readFirst ? t.text : null;
            p.Play();
            for (int f = 0; f < 20; f++)
                yield return null;
            p.Restore();
            yield return null;
            string after = t.text;
            Debug.Log($"PROBE TF66 read first {readFirst} ('{read}') · put back '{after}' · editor {Application.isEditor}");
            bool older = readFirst && !Application.isEditor;
            Assert.That(after, Is.EqualTo(older ? "before" : "12,345"),
                older ? "a player's later read gives the text from before the SetText — if TMP keeps its string now, the documentation's sentence goes" : "the text the SetText wrote");
        }
    }
}
