using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests
{
    // A Character Tween that ends leaves the side the play reached, as a property's Tween does: its start when a Seek, a
    // turned play or a turned play's Complete takes it back over its start, its end when the play goes on past its end.
    // Seen on a paused play seeked to a time (the frame after shows that time's values) or on frames of 1/60 s. Expected
    // values come from the Tweens' keys (From To, Linear), the characters' Interval places and TMP's own layout
    // (characterInfo's corners — 0 bottom left · 1 top left · 2 top right · 3 bottom right)
    [PrebuildSetup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    [PostBuildCleanup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    public sealed class TMPEndSidePlayTests
    {
        const float Dt = 1f / 60f;
        // an alpha is a byte: within one step of its rounding
        const float AlphaTolerance = 1f / 255f + 1e-4f;
        readonly List<FeedbackPlayer> m_Players = new List<FeedbackPlayer>();
        readonly List<Object> m_Made = new List<Object>();
        GameObject m_Canvas;

        static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
        static readonly Vector2 BottomRight = new Vector2(1f, 0f);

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
            m_Canvas = null;
            yield return null;
            Time.captureDeltaTime = 0f;
        }

        Transform Canvas()
        {
            if (m_Canvas == null)
            {
                m_Canvas = new GameObject("Canvas", typeof(RectTransform));
                m_Made.Add(m_Canvas);
                m_Canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            }
            return m_Canvas.transform;
        }

        TMP_Text Text(string text)
        {
            var go = new GameObject("tmp", typeof(RectTransform));
            m_Made.Add(go);
            go.transform.SetParent(Canvas(), false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(600f, 80f);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            return t;
        }

        CanvasGroup Group()
        {
            var go = new GameObject("group", typeof(RectTransform));
            m_Made.Add(go);
            go.transform.SetParent(Canvas(), false);
            return go.AddComponent<CanvasGroup>();
        }

        FeedbackPlayer Player(params TargetItem[] items)
        {
            var go = new GameObject("host");
            m_Made.Add(go);
            var p = go.AddComponent<FeedbackPlayer>();
            foreach (TargetItem item in items)
                p.m_Items.Add(item);
            m_Players.Add(p);
            return p;
        }

        static T Timed<T>(T item, Object target, FeedbackMotion motion, float duration, float delay) where T : TargetItem
        {
            item.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = target, m_Path = "", m_Anchor = "" };
            item.m_Motion = motion;
            item.m_Timing.m_Duration = duration;
            item.m_Timing.m_Delay = delay;
            return item;
        }

        static TweenMotion FromTo(float from, float to)
        {
            TweenParams p = TweenParams.Default;
            p.m_Mode = TweenMode.FromTo;
            p.m_From = new Vector4(from, 0f, 0f, 0f);
            p.m_To = new Vector4(to, 0f, 0f, 0f);
            return new TweenMotion { m_Params = p };
        }

        static TweenMotion To(float to)
        {
            TweenParams p = TweenParams.Default;
            p.m_Mode = TweenMode.To;
            p.m_To = new Vector4(to, 0f, 0f, 0f);
            return new TweenMotion { m_Params = p };
        }

        // an Interval stagger over five characters
        static TMPCharacterAlphaItem Alpha(TMP_Text t, float from, float to, float duration, float delay, float interval = 0.1f)
            => Timed(new TMPCharacterAlphaItem { m_StaggerMode = TMPStaggerMode.Interval, m_Interval = interval, m_Characters = 5 }, t, FromTo(from, to), duration, delay);

        static CanvasGroupAlphaItem GroupAlpha(CanvasGroup g, float from, float to, float duration, float delay)
            => Timed(new CanvasGroupAlphaItem(), g, FromTo(from, to), duration, delay);

        // every character at once
        static TMPCharacterScaleItem Scale(TMP_Text t, FeedbackMotion motion, float duration, float delay, Vector2 pivot)
            => Timed(new TMPCharacterScaleItem { m_StaggerMode = TMPStaggerMode.Share, m_Stagger = 0f, m_Characters = 5, m_Pivot = pivot }, t, motion, duration, delay);

        // From To from → 0.2 on "ABCDE": 0.1 s per character, Interval 0.1 s, 0.3 s in — 0.3 to 0.8 s. A second item on
        // another text, 1 s after its start, keeps the play going past 0.8 s
        FeedbackPlayer Lone(out TMP_Text t, float from, bool pad = false)
        {
            t = Text("ABCDE");
            return pad ? Player(Alpha(t, from, 0.2f, 0.1f, 0.3f), Alpha(Text("XY"), 1f, 0.5f, 0.1f, 1f)) : Player(Alpha(t, from, 0.2f, 0.1f, 0.3f));
        }

        static IEnumerator Started(FeedbackPlayer p)
        {
            p.Play();
            yield return null;
        }

        static IEnumerator At(FeedbackPlayer p, float time)
        {
            p.Pause();
            Assert.That(p.Seek(time), Is.True, $"seek to {time}");
            yield return null;
        }

        static IEnumerator Frames(int n)
        {
            for (int f = 0; f < n; f++)
                yield return null;
        }

        static IEnumerator Ended(FeedbackPlayer p)
        {
            for (int guard = 0; guard < 600 && p.IsPlaying; guard++)
                yield return null;
            yield return null;
        }

        static List<float> Alphas(TMP_Text t)
        {
            var a = new List<float>();
            Color32[] c = t.mesh.colors32;
            for (int i = 0; i < t.textInfo.characterCount; i++)
            {
                TMP_CharacterInfo ci = t.textInfo.characterInfo[i];
                if (ci.isVisible)
                    a.Add(c[ci.vertexIndex].a / 255f);
            }
            return a;
        }

        static string Row(List<float> values)
        {
            var parts = new string[values.Count];
            for (int i = 0; i < values.Count; i++)
                parts[i] = values[i].ToString("F4");
            return string.Join(", ", parts);
        }

        // the drawn characters' alphas, left to right
        static void ExpectAlphas(List<string> fails, string when, TMP_Text t, params float[] expected)
        {
            List<float> a = Alphas(t);
            if (a.Count != expected.Length)
            {
                fails.Add($"{when}: {a.Count} characters drawn, {expected.Length} expected");
                return;
            }
            for (int i = 0; i < expected.Length; i++)
                if (Mathf.Abs(a[i] - expected[i]) > AlphaTolerance)
                    fails.Add($"{when} · character {i}: {a[i]:F4} against {expected[i]:F4} (row {Row(a)})");
        }

        static void ExpectAll(List<string> fails, string when, TMP_Text t, float expected) => ExpectAlphas(fails, when, t, expected, expected, expected, expected, expected);

        static void ExpectGroup(List<string> fails, string when, CanvasGroup g, float expected)
        {
            if (Mathf.Abs(g.alpha - expected) > 1e-4f)
                fails.Add($"{when}: the group's alpha {g.alpha:F4} against {expected:F4}");
        }

        // character i's uploaded corners against its quad scaled about a point of it — within 1e-4 of its size
        static void ExpectScaled(List<string> fails, string when, TMP_Text t, float scale, Vector2 pivot)
        {
            for (int i = 0; i < 5; i++)
            {
                TMP_CharacterInfo c = t.textInfo.characterInfo[i];
                Vector3[] quad = { c.vertex_BL.position, c.vertex_TL.position, c.vertex_TR.position, c.vertex_BR.position };
                Vector3 bottom = quad[0] + (quad[3] - quad[0]) * pivot.x;
                Vector3 top = quad[1] + (quad[2] - quad[1]) * pivot.x;
                Vector3 p = bottom + (top - bottom) * pivot.y;
                Vector3[] v = t.mesh.vertices;
                float tolerance = (c.ascender - c.descender) * 1e-4f;
                for (int q = 0; q < 4; q++)
                {
                    var e = new Vector3(p.x + (quad[q].x - p.x) * scale, p.y + (quad[q].y - p.y) * scale, quad[q].z);
                    Vector3 u = v[c.vertexIndex + q];
                    if (Vector3.Distance(u, e) > tolerance)
                        fails.Add($"{when} · character {i} · corner {q}: {u:F4} against {e:F4}");
                }
            }
        }

        // ---- a Seek back over the Tween's start: every character at its start — From, also when it is not the look
        // before the play; a Seek forward again shows the forward look

        [UnityTest]
        public IEnumerator TF116_SeekingBackOverTheStartLeavesTheStart()
        {
            Time.captureDeltaTime = Dt;
            var fails = new List<string>();
            {
                FeedbackPlayer p = Lone(out TMP_Text t, 1f);
                yield return null;
                yield return Started(p);
                yield return At(p, 0.45f);
                ExpectAlphas(fails, "1 → 0.2 · 0.45 s", t, 0.2f, 0.6f, 1f, 1f, 1f);
                yield return At(p, 0.1f);
                ExpectAll(fails, "1 → 0.2 · back to 0.1 s", t, 1f);
                yield return At(p, 0.45f);
                ExpectAlphas(fails, "1 → 0.2 · on to 0.45 s", t, 0.2f, 0.6f, 1f, 1f, 1f);
                yield return At(p, 0.1f);
                ExpectAll(fails, "1 → 0.2 · back to 0.1 s again", t, 1f);
            }
            {
                FeedbackPlayer p = Lone(out TMP_Text t, 0.5f);
                yield return null;
                yield return Started(p);
                yield return At(p, 0.45f);
                yield return At(p, 0.1f);
                ExpectAll(fails, "0.5 → 0.2 · back to 0.1 s", t, 0.5f);
            }
            Assert.That(fails, Is.Empty);
        }

        // ---- a Seek back from past the end into the Tween begins it again backward; a Seek on past its end again leaves
        // its end

        [UnityTest]
        public IEnumerator TF117_SeekingOnPastTheEndAgainLeavesTheEnd()
        {
            Time.captureDeltaTime = Dt;
            FeedbackPlayer p = Lone(out TMP_Text t, 1f, pad: true);
            yield return null;
            yield return Started(p);
            var fails = new List<string>();
            yield return At(p, 1f);
            ExpectAll(fails, "1 s", t, 0.2f);
            yield return At(p, 0.55f);
            ExpectAlphas(fails, "back to 0.55 s", t, 0.2f, 0.2f, 0.6f, 1f, 1f);
            yield return At(p, 1f);
            ExpectAll(fails, "on to 1 s", t, 0.2f);
            Assert.That(fails, Is.Empty);
        }

        // ---- a play turned around while the Tween runs goes on backward, with no new play, past the Tween's start to its
        // own: every character at its start

        [UnityTest]
        public IEnumerator TF118_ATurnedPlayLeavesTheStart()
        {
            Time.captureDeltaTime = Dt;
            FeedbackPlayer p = Lone(out TMP_Text t, 1f);
            int played = 0, completed = 0;
            p.Played += (_, __) => played++;
            p.Completed += (_, __) => completed++;
            yield return null;
            PlaybackHandle h = p.Play();
            yield return Frames(27);
            long before = p.Position(h);
            p.PlayFromEvent(false);
            yield return null;
            var fails = new List<string>();
            if (!p.IsPlaying || p.Position(h) >= before)
                fails.Add($"the play did not turn: playing {p.IsPlaying}, {before} µs then {p.Position(h)} µs");
            yield return Ended(p);
            if (played != 1 || completed != 1)
                fails.Add($"{played} plays and {completed} completions, one each expected");
            ExpectAll(fails, "the turned play's end", t, 1f);
            Assert.That(fails, Is.Empty);
        }

        // ---- the turned play stopped with Complete while the Tween runs: every character at its start

        [UnityTest]
        public IEnumerator TF119_ATurnedPlaysCompleteLeavesTheStart()
        {
            Time.captureDeltaTime = Dt;
            FeedbackPlayer p = Lone(out TMP_Text t, 1f);
            yield return null;
            p.Play();
            yield return Frames(27);
            p.PlayFromEvent(false);
            yield return Frames(3);
            p.Stop(StopMode.Complete);
            yield return null;
            var fails = new List<string>();
            ExpectAll(fails, "Complete of the turned play", t, 1f);
            Assert.That(fails, Is.Empty);
        }

        // ---- a property's Tween on the same times (a Canvas Group's alpha, started with the Character Tween) leaves the
        // side the play reached in each of these

        [UnityTest]
        public IEnumerator TF120_APropertysTweenLeavesTheSameSide()
        {
            Time.captureDeltaTime = Dt;
            var fails = new List<string>();
            {
                CanvasGroup g = Group();
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(Alpha(t, 0.5f, 0.2f, 0.1f, 0.3f), GroupAlpha(g, 0.5f, 0.2f, 0.5f, 0f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.45f);
                ExpectGroup(fails, "0.45 s", g, 0.41f);
                yield return At(p, 0.1f);
                ExpectGroup(fails, "back to 0.1 s", g, 0.5f);
            }
            {
                CanvasGroup g = Group();
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(Alpha(t, 0.5f, 0.2f, 0.1f, 0.3f), GroupAlpha(g, 0.5f, 0.2f, 0.5f, 0f), Alpha(Text("XY"), 1f, 0.5f, 0.1f, 1f));
                yield return null;
                yield return Started(p);
                yield return At(p, 1f);
                yield return At(p, 0.55f);
                ExpectGroup(fails, "1 s, back to 0.55 s", g, 0.35f);
                yield return At(p, 1f);
                ExpectGroup(fails, "on to 1 s", g, 0.2f);
            }
            {
                CanvasGroup g = Group();
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(Alpha(t, 0.5f, 0.2f, 0.1f, 0.3f), GroupAlpha(g, 0.5f, 0.2f, 0.5f, 0f));
                yield return null;
                p.Play();
                yield return Frames(27);
                p.PlayFromEvent(false);
                yield return Ended(p);
                ExpectGroup(fails, "the turned play's end", g, 0.5f);
            }
            {
                CanvasGroup g = Group();
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(Alpha(t, 0.5f, 0.2f, 0.1f, 0.3f), GroupAlpha(g, 0.5f, 0.2f, 0.5f, 0f));
                yield return null;
                p.Play();
                yield return Frames(27);
                p.PlayFromEvent(false);
                yield return Frames(3);
                p.Stop(StopMode.Complete);
                yield return null;
                ExpectGroup(fails, "Complete of the turned play", g, 0.5f);
            }
            {
                CanvasGroup g = Group();
                CanvasGroupAlphaItem endless = GroupAlpha(g, 0.5f, 0.2f, 0.5f, 0f);
                endless.m_Timing.m_Infinite = true;
                FeedbackPlayer p = Player(endless);
                yield return null;
                p.Play();
                yield return Frames(40);
                p.Stop(StopMode.Complete);
                yield return null;
                ExpectGroup(fails, "Complete of an endless Tween", g, 0.5f);
            }
            Assert.That(fails, Is.Empty);
        }

        // ---- the start a Tween leaves is in its own shape: a scale kept about the centre, then a scale To 1.5 about the
        // bottom right seeked back over its start — its start value about its own corner, as its first frame drew it

        [UnityTest]
        public IEnumerator TF121_TheStartKeepsTheTweensShape()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            FeedbackPlayer p = Player(Scale(t, FromTo(1f, 0.5f), 0.1f, 0f, Centre), Scale(t, To(1.5f), 0.1f, 0.3f, BottomRight));
            yield return null;
            yield return Started(p);
            var fails = new List<string>();
            yield return At(p, 0.2f);
            ExpectScaled(fails, "0.2 s", t, 0.5f, Centre);
            yield return At(p, 0.35f);
            ExpectScaled(fails, "0.35 s", t, 1f, BottomRight);
            yield return At(p, 0.2f);
            ExpectScaled(fails, "back to 0.2 s", t, 0.5f, BottomRight);
            Assert.That(fails, Is.Empty);
        }

        // ---- a chain 0 → 0.5 → 1 from 0.3 s seeked back from inside both Tweens to before the chain: every character at
        // the first Tween's start

        [UnityTest]
        public IEnumerator TF122_AChainSeekedBackLeavesItsFirstStart()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("ABCDE");
            FeedbackPlayer p = Player(Alpha(t, 0f, 0.5f, 0.1f, 0.3f), Alpha(t, 0.5f, 1f, 0.1f, 0.1f));
            yield return null;
            yield return Started(p);
            var fails = new List<string>();
            yield return At(p, 0.55f);
            ExpectAlphas(fails, "0.55 s", t, 1f, 0.75f, 0.25f, 0f, 0f);
            yield return At(p, 0.1f);
            ExpectAll(fails, "back to 0.1 s", t, 0f);
            Assert.That(fails, Is.Empty);
        }

        // ---- an endless Tween stays at its start and cannot be seeked: Complete leaves where it stayed

        [UnityTest]
        public IEnumerator TF123_AnEndlessTweensCompleteLeavesWhereItStayed()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("ABCDE");
            TMPCharacterAlphaItem endless = Alpha(t, 0.5f, 0.2f, 0.5f, 0f, 0f);
            endless.m_Timing.m_Infinite = true;
            FeedbackPlayer p = Player(endless);
            yield return null;
            p.Play();
            yield return Frames(40);
            var fails = new List<string>();
            ExpectAll(fails, "running", t, 0.5f);
            p.Pause();
            if (p.Seek(0.1f))
                fails.Add("an endless play took a Seek");
            p.Resume();
            yield return null;
            p.Stop(StopMode.Complete);
            yield return null;
            ExpectAll(fails, "Complete", t, 0.5f);
            Assert.That(fails, Is.Empty);
        }

        // ---- the sides that were already right: a Tween begun backward by a Seek and ended backward is at its start, a
        // forward play's Complete at the end, a backward play's Complete at the start

        [UnityTest]
        public IEnumerator TF124_TheSidesTheEndAlreadyLeft()
        {
            Time.captureDeltaTime = Dt;
            var fails = new List<string>();
            {
                FeedbackPlayer p = Lone(out TMP_Text t, 1f, pad: true);
                yield return null;
                yield return Started(p);
                yield return At(p, 1f);
                yield return At(p, 0.55f);
                yield return At(p, 0.1f);
                ExpectAll(fails, "1 s, back to 0.55 s, back to 0.1 s", t, 1f);
            }
            {
                FeedbackPlayer p = Lone(out TMP_Text t, 1f);
                yield return null;
                p.Play();
                yield return Frames(27);
                p.Stop(StopMode.Complete);
                yield return null;
                ExpectAll(fails, "Complete of a forward play", t, 0.2f);
            }
            {
                FeedbackPlayer p = Lone(out TMP_Text t, 1f);
                yield return null;
                p.Play(PlayArgs.Default.WithDirection(PlayerDirection.Backward));
                yield return Frames(24);
                p.Stop(StopMode.Complete);
                yield return null;
                ExpectAll(fails, "Complete of a backward play", t, 1f);
            }
            Assert.That(fails, Is.Empty);
        }
    }
}
