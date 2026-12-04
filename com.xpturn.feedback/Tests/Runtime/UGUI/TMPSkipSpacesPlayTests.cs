using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests
{
    // Skip Spaces in real frames on a text: the characters numbered and counted without the spaces and line breaks — an
    // Interval's places, a Spread's alternation and scatter, a Wiggle's own seeds, a Share's shares the same as the text
    // without them · a Reveal that hides characters moves no number and no count. Expected values come from a text of the
    // characters alone, played in the same frames
    [PrebuildSetup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    [PostBuildCleanup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    public sealed class TMPSkipSpacesPlayTests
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

        TMP_Text Text(string text, float y = 0f)
        {
            var cgo = new GameObject("Canvas", typeof(RectTransform));
            m_Made.Add(cgo);
            cgo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var go = new GameObject("tmp", typeof(RectTransform));
            m_Made.Add(go);
            go.transform.SetParent(cgo.transform, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(900f, 240f);
            ((RectTransform)go.transform).anchoredPosition = new Vector2(0f, y);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            return t;
        }

        FeedbackPlayer Player(TargetItem item, Object target, FeedbackMotion motion, float duration)
        {
            var go = new GameObject("host");
            m_Made.Add(go);
            var p = go.AddComponent<FeedbackPlayer>();
            item.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = target, m_Path = "", m_Anchor = "" };
            item.m_Motion = motion;
            item.m_Timing.m_Duration = duration;
            p.m_Items.Add(item);
            m_Players.Add(p);
            return p;
        }

        static TweenMotion To(Vector4 to)
        {
            TweenParams p = TweenParams.Default;
            p.m_Mode = TweenMode.To;
            p.m_To = to;
            return new TweenMotion { m_Params = p };
        }

        static TweenMotion FromTo(float from, float to)
        {
            TweenParams p = TweenParams.Default;
            p.m_Mode = TweenMode.FromTo;
            p.m_From = new Vector4(from, 0f, 0f, 0f);
            p.m_To = new Vector4(to, 0f, 0f, 0f);
            return new TweenMotion { m_Params = p };
        }

        static TMPCharacterOffsetItem Offset(bool skip, TMPStaggerMode mode = TMPStaggerMode.Share, TMPCharacterOrder order = TMPCharacterOrder.Forward)
            => new TMPCharacterOffsetItem { m_SkipSpaces = skip, m_StaggerMode = mode, m_Order = order, m_Interval = 0.1f, m_Stagger = 0.6f };

        static TMPCharacterSpreadItem Spread(bool skip, TMPSpreadPattern pattern)
            => new TMPCharacterSpreadItem { m_SkipSpaces = skip, m_Pattern = pattern, m_Seed = 3, m_Stagger = 0.6f };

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
            yield return null;
        }

        static Vector3[] Corners(TMP_Text t, int i)
        {
            TMP_CharacterInfo c = t.textInfo.characterInfo[i];
            return new[] { c.vertex_BL.position, c.vertex_TL.position, c.vertex_TR.position, c.vertex_BR.position };
        }

        static Vector3[] Uploaded(TMP_Text t, int i)
        {
            TMP_CharacterInfo c = t.textInfo.characterInfo[i];
            Vector3[] v = t.mesh.vertices;
            int at = c.vertexIndex;
            return new[] { v[at], v[at + 1], v[at + 2], v[at + 3] };
        }

        // a drawn character's corners moved from TMP's own quad
        static Vector3[] Moved(TMP_Text t, int i)
        {
            Vector3[] c = Corners(t, i), u = Uploaded(t, i);
            for (int q = 0; q < 4; q++)
                u[q] -= c[q];
            return u;
        }

        static int IndexOf(TMP_Text t, char c)
        {
            for (int i = 0; i < t.textInfo.characterCount; i++)
                if (t.textInfo.characterInfo[i].character == c)
                    return i;
            return -1;
        }

        // the characters a text draws, in characterInfo's order
        static List<int> Drawn(TMP_Text t)
        {
            var drawn = new List<int>();
            for (int i = 0; i < t.textInfo.characterCount; i++)
                if (t.textInfo.characterInfo[i].isVisible)
                    drawn.Add(i);
            return drawn;
        }

        static bool Near(Vector3[] a, Vector3[] b, float tolerance = 1e-3f)
        {
            for (int q = 0; q < 4; q++)
                if (Vector3.Distance(a[q], b[q]) >= tolerance)
                    return false;
            return true;
        }

        // ---- an Interval's places: across a line break (\n · \r\n · <br>) the first word's last letter and the next word's
        // first one interval apart with Skip Spaces — the break's characters apart without it · Backward from the last counted
        // character · the play's length from the counted characters

        [UnityTest]
        public IEnumerator TF80_AnIntervalSkipsTheBreak([Values(0, 1, 2)] int kind, [Values(TMPCharacterOrder.Forward, TMPCharacterOrder.Backward)] TMPCharacterOrder order)
        {
            Time.captureDeltaTime = Dt;
            string brk = kind == 0 ? "\n" : kind == 1 ? "\r\n" : "<br>";
            TMP_Text skip = Text("CRITICAL" + brk + "WEAK", 120f), plain = Text("CRITICAL" + brk + "WEAK", -120f);
            yield return null;
            const float d = 0.2f, interval = 0.1f;
            FeedbackPlayer ps = Player(Offset(true, TMPStaggerMode.Interval, order), skip, To(new Vector4(0f, 1f, 0f, 0f)), d);
            FeedbackPlayer pp = Player(Offset(false, TMPStaggerMode.Interval, order), plain, To(new Vector4(0f, 1f, 0f, 0f)), d);
            PlaybackHandle hs = ps.Play(), hp = pp.Play();
            int n = plain.textInfo.characterCount;
            Assert.That(ps.GetDuration(hs), Is.EqualTo(d + 11 * interval).Within(1e-4f), "twelve letters");
            Assert.That(pp.GetDuration(hp), Is.EqualTo(d + (n - 1) * interval).Within(1e-4f), $"{n} characters");
            int l = IndexOf(skip, 'L'), w = IndexOf(skip, 'W');
            Assert.That(w - l, Is.EqualTo(kind == 1 ? 3 : 2), "the break between them");
            var first = new int[2, 2] { { -1, -1 }, { -1, -1 } };
            int frame = 0;
            while ((ps.IsPlaying || pp.IsPlaying) && frame < 600)
            {
                yield return null;
                frame++;
                TMP_Text[] texts = { skip, plain };
                for (int k = 0; k < 2; k++)
                    for (int m = 0; m < 2; m++)
                    {
                        int i = m == 0 ? l : w;
                        if (first[k, m] < 0 && Vector3.Distance(Uploaded(texts[k], i)[0], Corners(texts[k], i)[0]) > 1e-2f)
                            first[k, m] = frame;
                    }
            }
            int sign = order == TMPCharacterOrder.Forward ? 1 : -1;
            Assert.That(sign * (first[0, 1] - first[0, 0]), Is.InRange(5, 7), "Skip Spaces — W one interval after L (6 frames)");
            Assert.That(sign * (first[1, 1] - first[1, 0]), Is.InRange(6 * (w - l) - 1, 6 * (w - l) + 1), "without — the break's places between them");
        }

        // ---- the numbers: with Skip Spaces "1 234" moves its four digits as "1234" does — an Alternate's up and down, a
        // Scatter's directions, a Wiggle's own seeds, a Share's shares, an oscillation's shares and places counted backward,
        // frame by frame · a Spread's end keeps them through a rebuild · without Skip Spaces the digits after the space move
        // otherwise

        [UnityTest]
        public IEnumerator TF81_TheNumbersSkipTheSpace([Values(0, 1, 2, 3, 4)] int kind)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text spaced = Text("1 234", 160f), digits = Text("1234", 0f), plain = Text("1 234", -160f);
            yield return null;
            FeedbackPlayer Make(bool skip, TMP_Text t)
            {
                switch (kind)
                {
                    case 0:
                        return Player(Spread(skip, TMPSpreadPattern.Alternate), t, To(new Vector4(1f, 0f, 0f, 0f)), 0.3f);
                    case 1:
                        return Player(Spread(skip, TMPSpreadPattern.Scatter), t, To(new Vector4(1f, 30f, 0f, 0f)), 0.3f);
                    case 2:
                        return Player(Offset(skip), t, new WiggleMotion { m_Params = new WiggleParams { m_Amplitude = new Vector4(0.4f, 0.4f, 0f, 0f), m_Frequency = 4f, m_Octaves = 1 } }, 0.3f);
                    default:
                        return Player(Offset(skip, kind == 3 ? TMPStaggerMode.Share : TMPStaggerMode.Interval, TMPCharacterOrder.Backward), t,
                            new OscillateMotion { m_Params = new OscillateParams { m_Amplitude = new Vector4(0f, 0.4f, 0f, 0f), m_Frequency = 3f } }, 0.3f);
                }
            }
            FeedbackPlayer[] players = { Make(true, spaced), Make(true, digits), Make(false, plain) };
            foreach (FeedbackPlayer p in players)
                p.Play(PlayArgs.Default.WithSeed(7u));
            List<int> a = Drawn(spaced), b = Drawn(digits), c = Drawn(plain);
            Assert.That((a.Count, b.Count, c.Count), Is.EqualTo((4, 4, 4)), "four digits drawn");
            var fails = new List<string>();
            int frames = 0, differ = 0;
            void Compare(string when)
            {
                for (int k = 0; k < 4; k++)
                {
                    Vector3[] ma = Moved(spaced, a[k]), mb = Moved(digits, b[k]), mc = Moved(plain, c[k]);
                    if (!Near(ma, mb))
                        fails.Add($"{when} · digit {k}: {ma[0]:F4} · without the space {mb[0]:F4}");
                    if (!Near(mc, mb))
                        differ++;
                }
            }
            while (players[1].IsPlaying && frames < 120)
            {
                yield return null;
                frames++;
                Compare("frame " + frames);
            }
            yield return Ended(players);
            Compare("the end");
            if (kind < 2)
            {
                spaced.ForceMeshUpdate();
                digits.ForceMeshUpdate();
                yield return null;
                yield return null;
                Compare("rebuilt");
            }
            Assert.That(frames, Is.GreaterThan(10), "frames of the move compared");
            Assert.That(fails, Is.Empty);
            Assert.That(differ, Is.GreaterThan(0), "without Skip Spaces the digits after the space move otherwise");
        }

        // ---- a Reveal hides characters while it plays: the characters it shows move as on the same text unrevealed — their
        // shares (Share) and places (Interval, backward) — and the play's length is the whole text's

        [UnityTest]
        public IEnumerator TF84_ARevealMovesNoNumber([Values(TMPStaggerMode.Share, TMPStaggerMode.Interval)] TMPStaggerMode mode)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text revealed = Text("AB CD EF", 100f), whole = Text("AB CD EF", -100f);
            yield return null;
            FeedbackPlayer reveal = Player(new TMPRevealItem(), revealed, FromTo(0f, 1f), 0.8f);
            reveal.Play();
            yield return null;
            yield return null;
            Assert.That(revealed.maxVisibleCharacters, Is.LessThan(8), "the reveal hides characters");
            FeedbackPlayer pr = Player(Offset(true, mode, TMPCharacterOrder.Backward), revealed, To(new Vector4(0f, 1f, 0f, 0f)), 0.4f);
            FeedbackPlayer pw = Player(Offset(true, mode, TMPCharacterOrder.Backward), whole, To(new Vector4(0f, 1f, 0f, 0f)), 0.4f);
            PlaybackHandle hr = pr.Play(), hw = pw.Play();
            Assert.That(pr.GetDuration(hr), Is.EqualTo(pw.GetDuration(hw)).Within(1e-5f), "the play's length — the whole text's");
            var fails = new List<string>();
            int compared = 0, frames = 0;
            while (pw.IsPlaying && frames < 120)
            {
                yield return null;
                frames++;
                for (int i = 0; i < revealed.textInfo.characterCount; i++)
                {
                    if (!revealed.textInfo.characterInfo[i].isVisible)
                        continue;
                    compared++;
                    Vector3[] mr = Moved(revealed, i), mw = Moved(whole, i);
                    if (!Near(mr, mw))
                        fails.Add($"frame {frames} · character {i}: {mr[0]:F4} · unrevealed {mw[0]:F4}");
                }
            }
            yield return Ended(reveal, pr, pw);
            Assert.That(compared, Is.GreaterThan(30), "characters compared while revealed");
            Assert.That(fails, Is.Empty);
        }
    }
}
