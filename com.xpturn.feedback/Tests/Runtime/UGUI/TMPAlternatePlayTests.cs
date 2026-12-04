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
    // a Spread's Alternate pattern with its down ratio in real frames on a text: the first character from the left down by
    // X × Alternate Down Ratio, the next up by X × Alternate Ratio · below 0 (and NaN) the down ratio is Alternate Ratio's —
    // the same bits as a down ratio equal to it. Expected values come from TMP's own quad and the character's size
    [PrebuildSetup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    [PostBuildCleanup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    public sealed class TMPAlternatePlayTests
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

        TMP_Text Text(string text)
        {
            var cgo = new GameObject("Canvas", typeof(RectTransform));
            m_Made.Add(cgo);
            cgo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var go = new GameObject("tmp", typeof(RectTransform));
            m_Made.Add(go);
            go.transform.SetParent(cgo.transform, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(900f, 120f);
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

        static TweenMotion To(float x)
        {
            TweenParams p = TweenParams.Default;
            p.m_Mode = TweenMode.To;
            p.m_To = new Vector4(x, 30f, 0f, 0f);
            return new TweenMotion { m_Params = p };
        }

        static TMPCharacterSpreadItem Alternate(float ratio, float down, TMPStaggerMode mode = TMPStaggerMode.Share)
            => new TMPCharacterSpreadItem { m_Pattern = TMPSpreadPattern.Alternate, m_AlternateRatio = ratio, m_AlternateDownRatio = down, m_StaggerMode = mode, m_Interval = 0.05f };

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

        // the uploaded quad — characterInfo's order
        static Vector3[] Uploaded(TMP_Text t, int i)
        {
            TMP_CharacterInfo c = t.textInfo.characterInfo[i];
            Vector3[] v = t.mesh.vertices;
            int at = c.vertexIndex;
            return new[] { v[at], v[at + 1], v[at + 2], v[at + 3] };
        }

        static float Size(TMP_Text t, int i) => t.textInfo.characterInfo[i].ascender - t.textInfo.characterInfo[i].descender;

        static IEnumerable<int> Visible(TMP_Text t)
        {
            for (int i = 0; i < t.textInfo.characterCount; i++)
                if (t.textInfo.characterInfo[i].isVisible)
                    yield return i;
        }

        static bool SameBits(Vector3 a, Vector3 b) => BitConverter.SingleToInt32Bits(a.x) == BitConverter.SingleToInt32Bits(b.x)
            && BitConverter.SingleToInt32Bits(a.y) == BitConverter.SingleToInt32Bits(b.y) && BitConverter.SingleToInt32Bits(a.z) == BitConverter.SingleToInt32Bits(b.z);

        static void Near(Vector3 actual, Vector3 expected, string what)
            => Assert.That(Vector3.Distance(actual, expected), Is.LessThan(1e-3f), what + " — " + actual.ToString("F4") + " against " + expected.ToString("F4"));

        // ---- at a Tween To X's end the first character from the left is X × Down down, the next X × Alternate Ratio up — with
        // either stagger · Down 0 leaves the first, the third, … where they were, the others up

        [UnityTest]
        public IEnumerator TF70_TheDownRatioMovesTheFirstDown([Values(TMPStaggerMode.Share, TMPStaggerMode.Interval)] TMPStaggerMode mode)
        {
            Time.captureDeltaTime = Dt;
            const float x = 2f;
            TMP_Text one = Text("Ag1g"), zero = Text("Ag1g");
            yield return null;
            FeedbackPlayer p1 = Player(Alternate(0.4f, 1f, mode), one, To(x), 0.1f);
            FeedbackPlayer p0 = Player(Alternate(0.4f, 0f, mode), zero, To(x), 0.1f);
            p1.Play();
            p0.Play();
            yield return Ended(p1, p0);
            int n = 0;
            foreach (int i in Visible(one))
            {
                Vector3[] c = Corners(one, i), u = Uploaded(one, i);
                var moved = new Vector3(0f, ((i & 1) == 0 ? -x : 0.4f * x) * Size(one, i), 0f);
                for (int q = 0; q < 4; q++)
                    Near(u[q], c[q] + moved, $"Down 1 · character {i} · corner {q}");
                n++;
            }
            foreach (int i in Visible(zero))
            {
                Vector3[] c = Corners(zero, i), u = Uploaded(zero, i);
                var moved = new Vector3(0f, (i & 1) == 0 ? 0f : 0.4f * x * Size(zero, i), 0f);
                for (int q = 0; q < 4; q++)
                    Near(u[q], c[q] + moved, $"Down 0 · character {i} · corner {q}");
            }
            Assert.That(n, Is.EqualTo(4), "four characters drawn");
        }

        // ---- Down below 0, NaN and equal to Alternate Ratio move the same bits, frame by frame — the ratio's move up and down;
        // another Down moves the first and the third elsewhere

        [UnityTest]
        public IEnumerator TF71_TheDefaultMovesAsBefore()
        {
            Time.captureDeltaTime = Dt;
            const float x = 1.5f, ratio = 0.4f;
            TMP_Text below = Text("Ag1g"), nan = Text("Ag1g"), same = Text("Ag1g"), other = Text("Ag1g");
            yield return null;
            var players = new[]
            {
                Player(Alternate(ratio, -1f), below, To(x), 0.3f),
                Player(Alternate(ratio, float.NaN), nan, To(x), 0.3f),
                Player(Alternate(ratio, ratio), same, To(x), 0.3f),
                Player(Alternate(ratio, ratio + 0.1f), other, To(x), 0.3f),
            };
            foreach (FeedbackPlayer p in players)
                p.Play();
            var fails = new List<string>();
            int frames = 0, differ = 0;
            for (; frames < 120 && players[0].IsPlaying; frames++)
            {
                yield return null;
                foreach (int i in Visible(below))
                {
                    Vector3[] b = Uploaded(below, i), n = Uploaded(nan, i), s = Uploaded(same, i), o = Uploaded(other, i);
                    for (int q = 0; q < 4; q++)
                    {
                        if (!SameBits(b[q], n[q]) || !SameBits(b[q], s[q]))
                            fails.Add($"frame {frames} · character {i} · corner {q}: {b[q]:R} · NaN {n[q]:R} · equal {s[q]:R}");
                        if (!SameBits(b[q], o[q]))
                            differ++;
                    }
                }
            }
            yield return Ended(players);
            Assert.That(frames, Is.GreaterThan(10), "frames of the move compared");
            Assert.That(fails, Is.Empty);
            Assert.That(differ, Is.GreaterThan(0), "another Down — another move");
            foreach (int i in Visible(below))
            {
                Vector3[] c = Corners(below, i), u = Uploaded(below, i);
                var moved = new Vector3(0f, ((i & 1) == 0 ? -1f : 1f) * x * ratio * Size(below, i), 0f);
                for (int q = 0; q < 4; q++)
                    Near(u[q], c[q] + moved, $"below 0 · character {i} · corner {q}");
            }
        }
    }
}
