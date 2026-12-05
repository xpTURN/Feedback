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
    // a Spread's Step pattern, its Pitch, Place Order and Pivot in real frames on a text. Expected values come from TMP's own
    // layout (characterInfo's corners and centres — 0 bottom left · 1 top left · 2 top right · 3 bottom right) and the
    // test's own turns and moves
    [PrebuildSetup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    [PostBuildCleanup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    public sealed class TMPStepPitchPlayTests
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

        TMP_Text Text(string text, float width = 900f, float height = 240f)
        {
            var cgo = new GameObject("Canvas", typeof(RectTransform));
            m_Made.Add(cgo);
            cgo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var go = new GameObject("tmp", typeof(RectTransform));
            m_Made.Add(go);
            go.transform.SetParent(cgo.transform, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, height);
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

        static TweenMotion To(float x, float y)
        {
            TweenParams p = TweenParams.Default;
            p.m_Mode = TweenMode.To;
            p.m_To = new Vector4(x, y, 0f, 0f);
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

        static OscillateMotion Wave(float x, float hz) => new OscillateMotion { m_Params = new OscillateParams { m_Amplitude = new Vector4(x, 0f, 0f, 0f), m_Frequency = hz } };

        static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
        static readonly Vector2 BottomRight = new Vector2(1f, 0f);
        static readonly Vector2 BottomLeft = new Vector2(0f, 0f);

        static TMPCharacterSpreadItem Step(TMPCharacterOrder place, float turn, float limit, Vector2 move, float pitch, Vector2 pivot, bool skip = true)
            => new TMPCharacterSpreadItem
            {
                m_Pattern = TMPSpreadPattern.Step, m_PlaceOrder = place, m_StepTurn = turn, m_StepTurnLimit = limit, m_StepMove = move, m_Pitch = pitch,
                m_Pivot = pivot, m_SkipSpaces = skip,
            };

        // a fan: the character k from the right turned 16k° (cut to 32°) about its bottom right, 0.119k down and
        // its centre 0.735 character sizes from the next
        static TMPCharacterSpreadItem Fan() => Step(TMPCharacterOrder.Backward, 16f, 32f, new Vector2(0f, -0.119f), 0.735f, BottomRight);

        static TMPCharacterSpreadItem Zigzag() => new TMPCharacterSpreadItem
        {
            m_Pattern = TMPSpreadPattern.Alternate, m_AlternateDownRatio = 0f, m_AlternateRatio = -0.105f, m_PlaceOrder = TMPCharacterOrder.Backward, m_Pitch = 0.644f,
        };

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

        // TMP's own quad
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

        // the centre TMP laid the character out at — its quad's, a space's at its origin
        static float CentreX(TMP_Text t, int i) => (t.textInfo.characterInfo[i].bottomLeft.x + t.textInfo.characterInfo[i].topRight.x) * 0.5f;

        // the point of a quad — its centre as (v0 + v2) / 2, another the bilinear point of its corners
        static Vector3 Point(Vector3[] c, Vector2 pivot)
        {
            if (pivot == Centre)
                return (c[0] + c[2]) * 0.5f;
            Vector3 bottom = c[0] + (c[3] - c[0]) * pivot.x;
            Vector3 top = c[1] + (c[2] - c[1]) * pivot.x;
            return bottom + (top - bottom) * pivot.y;
        }

        static Vector3 Turned(Vector3 r, Vector3 p, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            return new Vector3(p.x + cos * (r.x - p.x) - sin * (r.y - p.y), p.y + sin * (r.x - p.x) + cos * (r.y - p.y), r.z);
        }

        static float Angle(Vector3 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

        static Vector3 MovedCentre(TMP_Text t, int i)
        {
            Vector3[] u = Uploaded(t, i);
            return (u[0] + u[2]) * 0.5f;
        }

        static void Near(Vector3 actual, Vector3 expected, string what, float tolerance)
            => Assert.That(Vector3.Distance(actual, expected), Is.LessThan(tolerance), what + " — " + actual.ToString("F4") + " against " + expected.ToString("F4"));

        static bool Counts(char c) => !(char.IsWhiteSpace(c) || char.IsControl(c) || c == '\u200B' || c == '\u00AD');

        // a character's place along its line: k from the line's first by Place Order, the distance D from that first (half of
        // each two neighbours' sizes, summed) and the first's index. With Skip Spaces the counted characters only — a line
        // with none counts every character — and one left out takes the next counted one's place in its line, the line's
        // last one's after the last
        struct Place
        {
            public int K;
            public float D;
            public int Anchor;
        }

        static Place[] Places(TMP_Text t, bool skip, bool backward)
        {
            TMP_TextInfo info = t.textInfo;
            int n = info.characterCount, lines = 0;
            var places = new Place[n];
            for (int i = 0; i < n; i++)
                lines = Math.Max(lines, info.characterInfo[i].lineNumber + 1);
            for (int line = 0; line < lines; line++)
            {
                var members = new List<int>();
                for (int i = 0; i < n; i++)
                    if (info.characterInfo[i].lineNumber == line)
                        members.Add(i);
                var counted = new List<int>();
                foreach (int i in members)
                    if (!skip || Counts(info.characterInfo[i].character))
                        counted.Add(i);
                if (counted.Count == 0)
                    counted = new List<int>(members);
                if (counted.Count == 0)
                    continue;
                var d = new double[counted.Count];
                for (int c = 1; c < counted.Count; c++)
                    d[c] = d[c - 1] + (Size(t, counted[c - 1]) + (double)Size(t, counted[c])) * 0.5;
                int last = counted.Count - 1;
                foreach (int i in members)
                {
                    int at = counted.IndexOf(i);
                    if (at < 0)
                    {
                        at = counted.FindIndex(c => c > i);
                        if (at < 0)
                            at = last;
                    }
                    places[i] = new Place { K = backward ? last - at : at, D = (float)(backward ? d[last] - d[at] : d[at]), Anchor = counted[backward ? last : 0] };
                }
            }
            return places;
        }

        static float Cut(float turn, float limit) => limit > 0f && Math.Abs(turn) > limit ? Math.Sign(turn) * limit : turn;

        // every drawn character of a text under one Spread of X — and a turn about the same pivot that started beside it —
        // against the test's own turns and moves: the step's turn about the pivot, then its move in the character's size,
        // an alternation's up or down and the pitch's move to its centre's place
        static int Expect(TMP_Text t, TMPCharacterSpreadItem s, float x, List<string> fails, string what, float extraTurn = 0f, bool xOnly = false)
        {
            Place[] places = Places(t, s.m_SkipSpaces, s.m_PlaceOrder == TMPCharacterOrder.Backward);
            float dir = (s.m_PlaceOrder == TMPCharacterOrder.Backward ? -1f : 1f) * (t.isRightToLeftText ? -1f : 1f);
            int drawn = 0;
            foreach (int i in Visible(t))
            {
                float size = Size(t, i);
                int k = places[i].K;
                float turn = extraTurn, moveX = 0f, moveY = 0f;
                if (s.m_Pattern == TMPSpreadPattern.Step)
                {
                    turn += x * Cut(k * s.m_StepTurn, s.m_StepTurnLimit);
                    moveX = x * k * s.m_StepMove.x * size;
                    moveY = x * k * s.m_StepMove.y * size;
                }
                else if (s.m_Pattern == TMPSpreadPattern.Alternate)
                {
                    int j = s.m_SkipSpaces ? Ordinal(t, i) : i;
                    float down = s.m_AlternateDownRatio >= 0f ? s.m_AlternateDownRatio : s.m_AlternateRatio;
                    moveY = ((j & 1) == 0 ? -down : s.m_AlternateRatio) * x * size;
                }
                if (s.m_Pitch > 0f)
                    moveX += x * (CentreX(t, places[i].Anchor) + dir * s.m_Pitch * places[i].D - CentreX(t, i));
                Vector3[] c = Corners(t, i), u = Uploaded(t, i);
                Vector3 p = Point(c, s.m_Pivot);
                for (int q = 0; q < 4; q++)
                {
                    Vector3 e = Turned(c[q], p, turn) + new Vector3(moveX, moveY, 0f);
                    float off = xOnly ? Math.Abs(u[q].x - e.x) : Vector3.Distance(u[q], e);
                    if (!(off < 1e-4f * (size > 0f ? size : t.fontSize)))
                        fails.Add($"{what} · character {i} '{t.textInfo.characterInfo[i].character}' (k {k}) · corner {q}: {u[q]:F4} against {e:F4}");
                }
                drawn++;
            }
            return drawn;
        }

        static IEnumerable<int> Visible(TMP_Text t)
        {
            for (int i = 0; i < t.textInfo.characterCount; i++)
                if (t.textInfo.characterInfo[i].isVisible)
                    yield return i;
        }

        static bool SameBits(Vector3 a, Vector3 b) => BitConverter.SingleToInt32Bits(a.x) == BitConverter.SingleToInt32Bits(b.x)
            && BitConverter.SingleToInt32Bits(a.y) == BitConverter.SingleToInt32Bits(b.y) && BitConverter.SingleToInt32Bits(a.z) == BitConverter.SingleToInt32Bits(b.z);

        // the character's number among the counted ones
        static int Ordinal(TMP_Text t, int i)
        {
            int n = 0;
            for (int k = 0; k < i; k++)
                if (Counts(t.textInfo.characterInfo[k].character))
                    n++;
            return n;
        }

        // Scatter's direction and turn sign for seeds 0, 3 and 7 and characters 0 to 9 — the bits of (x, y) and the sign
        static readonly Dictionary<int, (int x, int y, float sign)[]> s_Scatter = new Dictionary<int, (int, int, float)[]>
        {
            [0] = new[]
            {
                (unchecked((int)0xBF67D368), unchecked((int)0xBED93074), 1f), (0x3F47552C, 0x3F20A1A9, -1f), (unchecked((int)0xBE8C87CE), unchecked((int)0xBF762B11), -1f),
                (0x3F7EB27F, unchecked((int)0xBDCE596E), 1f), (unchecked((int)0xBF79E5C4), 0x3E5E405E, 1f), (unchecked((int)0xBEEC8F27), 0x3F63098D, 1f),
                (0x3ECE008C, 0x3F6A5D59, -1f), (unchecked((int)0xBE1585F3), 0x3F7D4193, -1f), (0x3E48D5A6, 0x3F7B0730, 1f),
                (unchecked((int)0xBEE7B201), unchecked((int)0xBF6449AD), 1f),
            },
            [3] = new[]
            {
                (0x3E4EAE50, 0x3F7ABB37, -1f), (0x3E33EDFB, 0x3F7C045C, -1f), (0x3F349A90, unchecked((int)0xBF356F18), 1f),
                (0x3E8EC392, unchecked((int)0xBF75D8C3), -1f), (unchecked((int)0xBC95E920), 0x3F7FF507, -1f), (0x3F1F342C, unchecked((int)0xBF48798D), -1f),
                (unchecked((int)0xBDC0568E), 0x3F7EDE58, -1f), (0x3F21FBEE, unchecked((int)0xBF463C2F), 1f), (unchecked((int)0xBF115879), unchecked((int)0xBF52BD05), -1f),
                (0x3F29BBB5, 0x3F3FA456, 1f),
            },
            [7] = new[]
            {
                (0x3F6B25CD, unchecked((int)0xBECA66BF), -1f), (unchecked((int)0xBF7ECE2F), unchecked((int)0xBDC59E89), -1f), (unchecked((int)0xBF763BEB), unchecked((int)0xBE8C1180), 1f),
                (unchecked((int)0xBF7A1163), 0x3E5B29D8, 1f), (0x3F3C3114, 0x3F2D8D01, 1f), (unchecked((int)0xBF7FADAB), 0x3D4D3F82, -1f),
                (unchecked((int)0xBDB43895), unchecked((int)0xBF7F01C3), -1f), (unchecked((int)0xBF7A9652), unchecked((int)0xBE517575), -1f), (0x3F7CEC51, 0x3E1E492F, 1f),
                (unchecked((int)0xBDCFE30C), 0x3F7EAD7E, 1f),
            },
        };

        static void Turn(float degrees, out float a, out float b, out float c, out float d)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
            a = cos;
            b = -sin;
            c = sin;
            d = cos;
        }

        static Vector2 Mid(Vector3[] c) => (c[0] + c[2]) * 0.5f;

        // one Spread term as the slot folds it — a Scatter's turn about the quad's centre from the identity, the moves after
        // it in the character's size; the values cut where the slot cuts them (a field, an argument, a return)
        static Vector3[] Folded(Vector3[] c, float size, Vector4 value, bool turned, float x, float y, float sign, float ratio)
        {
            var offset = new Vector2(0f, 0f);
            float m00 = 1f, m01 = 0f, m10 = 0f, m11 = 1f, tx = 0f, ty = 0f;
            if (turned)
            {
                offset.x += x * value.x;
                offset.y += y * value.x;
                Turn(sign * value.y, out float a, out float b, out float c2, out float d2);
                Vector2 p = Mid(c);
                float n00 = a * m00 + b * m10, n01 = a * m01 + b * m11, n10 = c2 * m00 + d2 * m10, n11 = c2 * m01 + d2 * m11;
                float ux = tx - p.x, uy = ty - p.y;
                tx = a * ux + b * uy + p.x;
                ty = c2 * ux + d2 * uy + p.y;
                m00 = n00;
                m01 = n01;
                m10 = n10;
                m11 = n11;
            }
            else
                offset.y += ratio * value.x;
            tx += offset.x * size;
            ty += offset.y * size;
            var r = new Vector3[4];
            for (int q = 0; q < 4; q++)
            {
                Vector3 s = c[q];
                r[q] = new Vector3(m00 * s.x + m01 * s.y + tx, m10 * s.x + m11 * s.y + ty, s.z);
            }
            return r;
        }

        // ---- a fan on "12345" set at once (a Tween of length 0): the character k from the right turned
        // min(6 + 16k, 38)° about its bottom right — the step's 16k cut to 32 and a Character Rotation of 6° about the same
        // corner — then moved 0.119k character sizes down and beside to c0 − 0.735ks (c0 the rightmost's centre), whichever
        // of the two started first; seen the frame after the play

        [UnityTest]
        public IEnumerator TF86_TheFan()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text a = Text("12345"), b = Text("12345");
            yield return null;
            FeedbackPlayer sa = Player(Fan(), a, To(1f, 0f), 0f), ra = Player(new TMPCharacterRotationItem { m_Pivot = BottomRight }, a, To(6f, 0f), 0f);
            FeedbackPlayer rb = Player(new TMPCharacterRotationItem { m_Pivot = BottomRight }, b, To(6f, 0f), 0f), sb = Player(Fan(), b, To(1f, 0f), 0f);
            sa.Play();
            ra.Play();
            rb.Play();
            sb.Play();
            yield return null;
            foreach (TMP_Text t in new[] { a, b })
            {
                string what = t == a ? "the spread first" : "the turn first";
                float c0 = CentreX(t, 4);
                int n = 0;
                foreach (int i in Visible(t))
                {
                    int k = 4 - i;
                    float s = Size(t, i);
                    Vector3[] c = Corners(t, i), u = Uploaded(t, i);
                    var move = new Vector3(c0 - 0.735f * k * s - CentreX(t, i), -0.119f * k * s, 0f);
                    float angle = Mathf.Min(6f + 16f * k, 38f);
                    for (int q = 0; q < 4; q++)
                        Near(u[q], Turned(c[q], Point(c, BottomRight), angle) + move, $"{what} · character {i} (k {k}) · corner {q}", 1e-4f * s);
                    n++;
                }
                Assert.That(n, Is.EqualTo(5), "five digits drawn");
            }
        }

        // ---- a zigzag on "12345" set at once: Alternate (Down 0 · Ratio −0.105) with Place Order Backward and Pitch
        // 0.644 — the centre of the character k from the right at c0 − 0.644ks, the second and fourth from the left 0.105
        // character sizes down, no turn

        [UnityTest]
        public IEnumerator TF87_TheZigzag()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            yield return null;
            Player(Zigzag(), t, To(1f, 0f), 0f).Play();
            yield return null;
            float c0 = CentreX(t, 4);
            int n = 0;
            foreach (int i in Visible(t))
            {
                int k = 4 - i;
                float s = Size(t, i);
                Vector3[] c = Corners(t, i), u = Uploaded(t, i);
                var move = new Vector3(c0 - 0.644f * k * s - CentreX(t, i), (i & 1) == 1 ? -0.105f * s : 0f, 0f);
                for (int q = 0; q < 4; q++)
                    Near(u[q], c[q] + move, $"character {i} (k {k}) · corner {q}", 1e-4f * s);
                n++;
            }
            Assert.That(n, Is.EqualTo(5), "five digits drawn");
        }

        // ---- X = 0.5 halves the step's turn — the turn cut to the limit first, then halved — its move and the pitch's ·
        // an Oscillate (an offset write) takes the wave's X for all three, read back from one character's turn

        [UnityTest]
        public IEnumerator TF88_XScalesTheStepAndThePitch()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text half = Text("12345"), wave = Text("12345");
            yield return null;
            TMPCharacterSpreadItem h = Step(TMPCharacterOrder.Backward, 16f, 32f, new Vector2(0.05f, -0.119f), 0.735f, BottomRight);
            TMPCharacterSpreadItem w = Step(TMPCharacterOrder.Backward, 16f, 32f, new Vector2(0.05f, -0.119f), 0.735f, BottomRight);
            w.m_Stagger = 0f;
            FeedbackPlayer ph = Player(h, half, To(0.5f, 0f), 0.1f), pw = Player(w, wave, Wave(1f, 1f), 5f);
            ph.Play();
            pw.Play();
            yield return Ended(ph);
            var fails = new List<string>();
            Assert.That(Expect(half, h, 0.5f, fails, "X 0.5"), Is.EqualTo(5));
            Assert.That(fails, Is.Empty);
            for (int f = 0; f < 6; f++)
                yield return null;
            // the character k = 1 (the fourth): turned 16X, below the limit
            Vector3[] u = Uploaded(wave, 3);
            float x = Angle(u[3] - u[0]) / 16f;
            Assert.That(Math.Abs(x), Is.GreaterThan(0.2f), "a frame with the wave well away from 0 — X " + x);
            Assert.That(Expect(wave, w, x, fails, $"Oscillate X {x}"), Is.EqualTo(5));
            Assert.That(fails, Is.Empty);
        }

        // ---- Place Order Forward counts from the left, the leftmost staying where TMP put it · Step Turn Limit 0 cuts nothing ·
        // a negative turn is cut by its size

        [UnityTest]
        public IEnumerator TF89_ForwardAndTheLimit()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text open = Text("12345"), cut = Text("12345");
            yield return null;
            TMPCharacterSpreadItem o = Step(TMPCharacterOrder.Forward, 20f, 0f, new Vector2(0.05f, -0.1f), 0.6f, BottomLeft);
            TMPCharacterSpreadItem c = Step(TMPCharacterOrder.Forward, -20f, 30f, new Vector2(0f, 0f), 0f, BottomLeft);
            FeedbackPlayer po = Player(o, open, To(1f, 0f), 0.1f), pc = Player(c, cut, To(1f, 0f), 0.1f);
            po.Play();
            pc.Play();
            yield return Ended(po, pc);
            var fails = new List<string>();
            Assert.That(Expect(open, o, 1f, fails, "Forward · no limit"), Is.EqualTo(5));
            Assert.That(Expect(cut, c, 1f, fails, "a negative turn cut"), Is.EqualTo(5));
            Assert.That(fails, Is.Empty);
            Assert.That(MovedCentre(open, 0).x, Is.EqualTo(CentreX(open, 0)).Within(1e-3f), "the leftmost stays");
            Vector3[] last = Uploaded(open, 4);
            Assert.That(Angle(last[3] - last[0]), Is.EqualTo(80f).Within(1e-2f), "the fifth turned 4 × 20°, uncut");
            Vector3[] neg = Uploaded(cut, 4);
            Assert.That(Angle(neg[3] - neg[0]), Is.EqualTo(-30f).Within(1e-2f), "the fifth turned −80° cut to −30°");
        }

        // the fields Scatter and Alternate do not read without a Pitch — Place Order and the step's
        static TMPCharacterSpreadItem Unread(TMPCharacterSpreadItem item)
        {
            item.m_PlaceOrder = TMPCharacterOrder.Backward;
            item.m_StepMove = new Vector2(1f, 1f);
            item.m_StepTurn = 45f;
            item.m_StepTurnLimit = 5f;
            return item;
        }

        // ---- a Spread with no Pitch, its pivot at the centre and Place Order Forward writes the bits of one term: Scatter of
        // three seeds (one numbering without the spaces) turned about the centre and moved, Alternate of two ratios (one
        // without the spaces) moved up and down — at the end and after a rebuild; Place Order and the step's fields change
        // none of them

        [UnityTest]
        public IEnumerator TF90_TheDefaultsKeepTheirBits()
        {
            Time.captureDeltaTime = Dt;
            const string s = "Ag1 gA 7";
            var value = new Vector4(1.25f, 30f, 0f, 0f);
            var cases = new (TMPCharacterSpreadItem item, TMP_Text text)[]
            {
                (new TMPCharacterSpreadItem { m_Pattern = TMPSpreadPattern.Scatter, m_Seed = 0 }, Text(s)),
                (new TMPCharacterSpreadItem { m_Pattern = TMPSpreadPattern.Scatter, m_Seed = 3, m_SkipSpaces = true }, Text(s)),
                (new TMPCharacterSpreadItem { m_Pattern = TMPSpreadPattern.Scatter, m_Seed = 7 }, Text(s)),
                (new TMPCharacterSpreadItem { m_Pattern = TMPSpreadPattern.Alternate, m_AlternateRatio = 0.4f, m_AlternateDownRatio = -1f }, Text(s)),
                (new TMPCharacterSpreadItem { m_Pattern = TMPSpreadPattern.Alternate, m_AlternateRatio = -0.105f, m_AlternateDownRatio = 0f, m_SkipSpaces = true }, Text(s)),
                (Unread(new TMPCharacterSpreadItem { m_Pattern = TMPSpreadPattern.Scatter, m_Seed = 0 }), Text(s)),
                (Unread(new TMPCharacterSpreadItem { m_Pattern = TMPSpreadPattern.Alternate, m_AlternateRatio = 0.4f, m_AlternateDownRatio = -1f }), Text(s)),
            };
            yield return null;
            var players = new FeedbackPlayer[cases.Length];
            for (int n = 0; n < cases.Length; n++)
                players[n] = Player(cases[n].item, cases[n].text, To(value.x, value.y), 0.1f);
            foreach (FeedbackPlayer p in players)
                p.Play();
            yield return Ended(players);
            var fails = new List<string>();
            int checkedCorners = 0;
            void Check(string when)
            {
                foreach ((TMPCharacterSpreadItem item, TMP_Text t) in cases)
                {
                    foreach (int i in Visible(t))
                    {
                        int j = item.m_SkipSpaces ? Ordinal(t, i) : i;
                        bool scatter = item.m_Pattern == TMPSpreadPattern.Scatter;
                        float x = 0f, y = 0f, sign = 0f, ratio = 0f;
                        if (scatter)
                        {
                            (int bx, int by, float bs) = s_Scatter[item.m_Seed][j];
                            x = BitConverter.Int32BitsToSingle(bx);
                            y = BitConverter.Int32BitsToSingle(by);
                            sign = bs;
                        }
                        else
                            ratio = (j & 1) == 0 ? -(item.m_AlternateDownRatio >= 0f ? item.m_AlternateDownRatio : item.m_AlternateRatio) : item.m_AlternateRatio;
                        Vector3[] e = Folded(Corners(t, i), Size(t, i), value, scatter, x, y, sign, ratio), u = Uploaded(t, i);
                        for (int q = 0; q < 4; q++)
                        {
                            if (!SameBits(u[q], e[q]))
                                fails.Add($"{when} · {item.m_Pattern} seed {item.m_Seed} · skip {item.m_SkipSpaces} · character {i} · corner {q}: {u[q]:R} against {e[q]:R}");
                            checkedCorners++;
                        }
                    }
                }
            }
            Check("the end");
            foreach (var c in cases)
                c.text.ForceMeshUpdate();
            yield return null;
            Check("rebuilt");
            Assert.That(checkedCorners, Is.EqualTo(2 * 7 * 6 * 4), "six characters drawn in each text");
            Assert.That(fails, Is.Empty);
        }

        // ---- a Tween's end keeps the step and the pitch in its shape: the text rebuilt as "678" and "1234567" takes them on
        // its new layout — the new rightmost staying, every place counted again

        [UnityTest]
        public IEnumerator TF93_ARebuildPlacesAgain()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            yield return null;
            TMPCharacterSpreadItem fan = Fan();
            FeedbackPlayer p = Player(fan, t, To(1f, 0f), 0.1f);
            p.Play();
            yield return Ended(p);
            var fails = new List<string>();
            Assert.That(Expect(t, fan, 1f, fails, "12345"), Is.EqualTo(5));
            t.text = "678";
            yield return null;
            yield return null;
            Assert.That(Expect(t, fan, 1f, fails, "678"), Is.EqualTo(3));
            Assert.That(MovedCentre(t, 2).x, Is.EqualTo(CentreX(t, 2)).Within(1e-3f), "the new rightmost stays");
            t.text = "1234567";
            yield return null;
            yield return null;
            Assert.That(Expect(t, fan, 1f, fails, "1234567"), Is.EqualTo(7));
            Assert.That(fails, Is.Empty);
        }

        // ---- Skip Spaces: "12 345" places its five digits as "12345" — the same k and the same spacing; without it the
        // space takes a place, the step and the spacing across it one more

        [UnityTest]
        public IEnumerator TF94_TheSpacesTakeNoPlace()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text spaced = Text("12 345"), digits = Text("12345"), kept = Text("12 345");
            yield return null;
            TMPCharacterSpreadItem a = Step(TMPCharacterOrder.Backward, 0f, 0f, new Vector2(0f, -0.1f), 0.7f, Centre);
            TMPCharacterSpreadItem b = Step(TMPCharacterOrder.Backward, 0f, 0f, new Vector2(0f, -0.1f), 0.7f, Centre);
            TMPCharacterSpreadItem c = Step(TMPCharacterOrder.Backward, 0f, 0f, new Vector2(0f, -0.1f), 0.7f, Centre, false);
            FeedbackPlayer pa = Player(a, spaced, To(1f, 0f), 0.1f), pb = Player(b, digits, To(1f, 0f), 0.1f), pc = Player(c, kept, To(1f, 0f), 0.1f);
            pa.Play();
            pb.Play();
            pc.Play();
            yield return Ended(pa, pb, pc);
            var fails = new List<string>();
            Assert.That(Expect(spaced, a, 1f, fails, "Skip Spaces"), Is.EqualTo(5));
            Assert.That(Expect(digits, b, 1f, fails, "no space"), Is.EqualTo(5));
            Assert.That(Expect(kept, c, 1f, fails, "the space placed"), Is.EqualTo(5));
            Assert.That(fails, Is.Empty);
            float s = Size(digits, 1);
            Assert.That(MovedCentre(spaced, 3).x - MovedCentre(spaced, 1).x, Is.EqualTo(MovedCentre(digits, 2).x - MovedCentre(digits, 1).x).Within(1e-3f), "the spacing across the space as in 12345");
            Assert.That(MovedCentre(spaced, 0).y - Corners(spaced, 0)[0].y, Is.EqualTo(MovedCentre(digits, 0).y - Corners(digits, 0)[0].y).Within(1e-3f), "the first digit's step as in 12345");
            Assert.That(MovedCentre(kept, 3).x - MovedCentre(kept, 1).x, Is.EqualTo(2f * 0.7f * s).Within(1e-2f), "the space placed — two pitches across it");
        }

        // ---- the places start again on each line: "CRIT\n12345" places its second line as "CRITICAL\n12345" does, its
        // rightmost staying · Alternate still alternates over the whole text · a wrapped line's last space is that line's
        // last place without Skip Spaces · a last line break adds no line

        [UnityTest]
        public IEnumerator TF95_EachLineItsOwnPlaces()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text shortFirst = Text("CRIT\n12345"), longFirst = Text("CRITICAL\n12345"), alternate = Text("AB\nCDE"), wrapped = Text("11111 22222 33333", 150f, 200f), last = Text("12345\n");
            wrapped.alignment = TextAlignmentOptions.Left;
            yield return null;
            TMPCharacterSpreadItem a = Step(TMPCharacterOrder.Backward, 10f, 0f, new Vector2(0f, -0.1f), 0.7f, Centre);
            TMPCharacterSpreadItem b = Step(TMPCharacterOrder.Backward, 10f, 0f, new Vector2(0f, -0.1f), 0.7f, Centre);
            var alt = new TMPCharacterSpreadItem { m_Pattern = TMPSpreadPattern.Alternate, m_AlternateRatio = 0.3f, m_PlaceOrder = TMPCharacterOrder.Backward, m_Pitch = 0.6f, m_SkipSpaces = true };
            TMPCharacterSpreadItem w = Step(TMPCharacterOrder.Backward, 0f, 0f, new Vector2(0f, 0f), 0.6f, Centre, false);
            TMPCharacterSpreadItem l = Step(TMPCharacterOrder.Backward, 0f, 0f, new Vector2(0f, -0.1f), 0.6f, Centre, false);
            var players = new[]
            {
                Player(a, shortFirst, To(1f, 0f), 0.1f), Player(b, longFirst, To(1f, 0f), 0.1f), Player(alt, alternate, To(1f, 0f), 0.1f),
                Player(w, wrapped, To(1f, 0f), 0.1f), Player(l, last, To(1f, 0f), 0.1f),
            };
            foreach (FeedbackPlayer p in players)
                p.Play();
            yield return Ended(players);
            var fails = new List<string>();
            Assert.That(Expect(shortFirst, a, 1f, fails, "CRIT"), Is.EqualTo(9));
            Assert.That(Expect(longFirst, b, 1f, fails, "CRITICAL"), Is.EqualTo(13));
            Assert.That(Expect(alternate, alt, 1f, fails, "alternate"), Is.EqualTo(5));
            Assert.That(Expect(wrapped, w, 1f, fails, "wrapped"), Is.EqualTo(15));
            Assert.That(Expect(last, l, 1f, fails, "a last line break"), Is.EqualTo(5));
            Assert.That(fails, Is.Empty);
            for (int d = 0; d < 5; d++)
            {
                int i = 5 + d, j = 9 + d;
                Vector3 ms = MovedCentre(shortFirst, i) - (Corners(shortFirst, i)[0] + Corners(shortFirst, i)[2]) * 0.5f;
                Vector3 ml = MovedCentre(longFirst, j) - (Corners(longFirst, j)[0] + Corners(longFirst, j)[2]) * 0.5f;
                Near(ms, ml, $"the second line's digit {d} moved as under a longer first line", 1e-3f);
            }
            Assert.That(MovedCentre(shortFirst, 9).x, Is.EqualTo(CentreX(shortFirst, 9)).Within(1e-3f), "the second line's rightmost stays");
            Assert.That(alternate.textInfo.characterInfo[3].character, Is.EqualTo('C'));
            Assert.That(MovedCentre(alternate, 3).y, Is.LessThan((Corners(alternate, 3)[0].y + Corners(alternate, 3)[2].y) * 0.5f), "C — the third counted, down over the whole text");
            int space = 5;
            Assert.That((wrapped.textInfo.characterInfo[space].character, wrapped.textInfo.characterInfo[space].lineNumber), Is.EqualTo((' ', 0)), "the wrap's space ends the first line");
            Assert.That(Places(wrapped, false, true)[0].Anchor, Is.EqualTo(space), "the first line's last place — its space");
            Assert.That(last.textInfo.lineCount, Is.EqualTo(1), "a last line break adds no line");
        }

        // ---- a text of mixed sizes sets two neighbours' centres the pitch × their sizes' mean apart · an overflow's ellipsis
        // (a character of size 0) half a pitch from the one before, not moved by the step, every vertex finite

        [UnityTest]
        public IEnumerator TF96_MixedSizes()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text mixed = Text("12<size=50%>34</size>5"), cut = Text("1234567890", 80f, 60f);
            cut.textWrappingMode = TextWrappingModes.NoWrap;
            cut.overflowMode = TextOverflowModes.Ellipsis;
            yield return null;
            TMPCharacterSpreadItem m = Step(TMPCharacterOrder.Backward, 0f, 0f, new Vector2(0f, 0f), 0.7f, Centre);
            TMPCharacterSpreadItem e = Step(TMPCharacterOrder.Backward, 10f, 0f, new Vector2(0f, -0.1f), 0.7f, Centre);
            FeedbackPlayer pm = Player(m, mixed, To(1f, 0f), 0.1f), pe = Player(e, cut, To(1f, 0f), 0.1f);
            pm.Play();
            pe.Play();
            yield return Ended(pm, pe);
            var fails = new List<string>();
            Assert.That(Expect(mixed, m, 1f, fails, "mixed"), Is.EqualTo(5));
            Assert.That(fails, Is.Empty);
            Assert.That(Size(mixed, 2), Is.LessThan(Size(mixed, 1) * 0.75f), "the third smaller");
            for (int i = 0; i < 4; i++)
                Assert.That(MovedCentre(mixed, i + 1).x - MovedCentre(mixed, i).x, Is.EqualTo(0.7f * (Size(mixed, i) + Size(mixed, i + 1)) * 0.5f).Within(1e-2f), $"characters {i} and {i + 1}");
            int ellipsis = -1;
            for (int i = 0; i < cut.textInfo.characterCount; i++)
                if (cut.textInfo.characterInfo[i].character == '\u2026')
                    ellipsis = i;
            Assert.That(ellipsis, Is.GreaterThan(0), "the overflow's ellipsis");
            Assert.That(Size(cut, ellipsis), Is.EqualTo(0f), "an ellipsis of size 0");
            int before = ellipsis - 1;
            Assert.That(MovedCentre(cut, ellipsis).x - MovedCentre(cut, before).x, Is.EqualTo(0.7f * Size(cut, before) * 0.5f).Within(1e-2f), "half a pitch from the one before");
            foreach (int i in Visible(cut))
                foreach (Vector3 v in Uploaded(cut, i))
                    Assert.That(float.IsFinite(v.x) && float.IsFinite(v.y), Is.True, $"character {i} finite");
            Assert.That(Expect(cut, e, 1f, fails, "ellipsis"), Is.GreaterThan(1));
            Assert.That(fails, Is.Empty);
        }

        // ---- the first place hidden or blank: while TMP/Reveal hides characters (by character, word and line) the ones it
        // shows sit as on the text revealed · without Skip Spaces a last space is the line's last place, at its origin

        [UnityTest]
        public IEnumerator TF97_AHiddenOrBlankFirstPlace([Values(TMPRevealUnit.Character, TMPRevealUnit.Word, TMPRevealUnit.Line)] TMPRevealUnit unit)
        {
            Time.captureDeltaTime = Dt;
            const string s = "12 345\n67 89";
            TMP_Text revealed = Text(s), whole = Text(s), blank = Text("12345 ");
            yield return null;
            TMPCharacterSpreadItem r = Step(TMPCharacterOrder.Backward, 10f, 0f, new Vector2(0f, -0.1f), 0.7f, Centre);
            TMPCharacterSpreadItem w = Step(TMPCharacterOrder.Backward, 10f, 0f, new Vector2(0f, -0.1f), 0.7f, Centre);
            TMPCharacterSpreadItem b = Step(TMPCharacterOrder.Backward, 0f, 0f, new Vector2(0f, 0f), 0.6f, Centre, false);
            FeedbackPlayer pr = Player(r, revealed, To(1f, 0f), 0f), pw = Player(w, whole, To(1f, 0f), 0f), pb = Player(b, blank, To(1f, 0f), 0f);
            pr.Play();
            pw.Play();
            pb.Play();
            yield return null;
            FeedbackPlayer reveal = Player(new TMPRevealItem { m_Unit = unit }, revealed, FromTo(0f, 1f), 1f);
            reveal.Play();
            var fails = new List<string>();
            int compared = 0, hiding = 0;
            for (int f = 0; f < 70 && reveal.IsPlaying; f++)
            {
                yield return null;
                int shown = 0;
                foreach (int i in Visible(revealed))
                {
                    shown++;
                    Vector3[] ur = Uploaded(revealed, i), uw = Uploaded(whole, i);
                    for (int q = 0; q < 4; q++)
                        if (!(Math.Abs(ur[q].x - uw[q].x) < 1e-4f))
                            fails.Add($"frame {f} · character {i} · corner {q}: {ur[q].x:F4} · revealed {uw[q].x:F4}");
                    compared++;
                }
                if (shown < 9)
                    hiding++;
            }
            Assert.That(hiding, Is.GreaterThan(5), "frames with characters hidden");
            Assert.That(compared, Is.GreaterThan(20), "characters compared while hidden");
            Assert.That(fails, Is.Empty);
            Assert.That(Expect(blank, b, 1f, fails, "a last space"), Is.EqualTo(5));
            Assert.That(fails, Is.Empty);
            Assert.That(Places(blank, false, true)[0].Anchor, Is.EqualTo(5), "the space is the last place");
            Assert.That(CentreX(blank, 5), Is.EqualTo(blank.textInfo.characterInfo[5].origin).Within(1f), "a space's centre at its origin");
            Assert.That(MovedCentre(blank, 4).x, Is.EqualTo(CentreX(blank, 5) - 0.6f * (Size(blank, 4) + Size(blank, 5)) * 0.5f).Within(1e-2f), "the five a pitch from the space");
        }

        // ---- a Spread's Pivot: Scatter turns about it (the centre unless set) · Alternate turns nothing — any pivot the same
        // bits · Step turns about it

        [UnityTest]
        public IEnumerator TF98_TheSpreadsPivot([Values(TMPSpreadPattern.Scatter, TMPSpreadPattern.Alternate, TMPSpreadPattern.Step)] TMPSpreadPattern pattern)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text set = Text("Ag1g"), plain = Text("Ag1g");
            yield return null;
            var a = new TMPCharacterSpreadItem { m_Pattern = pattern, m_Seed = 3, m_Pivot = BottomRight, m_StepTurn = 20f, m_StepMove = new Vector2(0.05f, -0.1f) };
            var b = new TMPCharacterSpreadItem { m_Pattern = pattern, m_Seed = 3, m_StepTurn = 20f, m_StepMove = new Vector2(0.05f, -0.1f) };
            Assert.That(b.m_Pivot, Is.EqualTo(Centre), "the centre unless set");
            FeedbackPlayer pa = Player(a, set, To(1f, 30f), 0.1f), pb = Player(b, plain, To(1f, 30f), 0.1f);
            pa.Play();
            pb.Play();
            yield return Ended(pa, pb);
            var fails = new List<string>();
            if (pattern == TMPSpreadPattern.Scatter)
            {
                foreach ((TMP_Text t, Vector2 pivot) in new[] { (set, BottomRight), (plain, Centre) })
                {
                    foreach (int i in Visible(t))
                    {
                        (int bx, int by, float sign) = s_Scatter[3][i];
                        float s = Size(t, i);
                        var move = new Vector3(BitConverter.Int32BitsToSingle(bx) * s, BitConverter.Int32BitsToSingle(by) * s, 0f);
                        Vector3[] c = Corners(t, i), u = Uploaded(t, i);
                        for (int q = 0; q < 4; q++)
                            Near(u[q], Turned(c[q], Point(c, pivot), sign * 30f) + move, $"pivot {pivot} · character {i} · corner {q}", 1e-4f * s);
                    }
                }
            }
            else if (pattern == TMPSpreadPattern.Alternate)
            {
                foreach (int i in Visible(set))
                {
                    Vector3[] us = Uploaded(set, i), up = Uploaded(plain, i);
                    for (int q = 0; q < 4; q++)
                        Assert.That(SameBits(us[q], up[q]), Is.True, $"character {i} · corner {q} — the same bits");
                }
                Assert.That(Expect(set, a, 1f, fails, "alternate"), Is.EqualTo(4));
            }
            else
            {
                Assert.That(Expect(set, a, 1f, fails, "bottom right"), Is.EqualTo(4));
                Assert.That(Expect(plain, b, 1f, fails, "centre"), Is.EqualTo(4));
            }
            Assert.That(fails, Is.Empty);
        }

        // ---- the fan and the zigzag played again on every frame, the texts rebuilt and changed between "12345", "678" and
        // "1234567": the frames allocate nothing once warm (judged in a player and in the 6000.3+ batch editor)

        [UnityTest]
        public IEnumerator TF99_FrameAllocation()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = Dt;
            TMP_Text fan = Text("12345"), zigzag = Text("12345");
            string[] texts = { "12345", "678", "1234567" };
            var players = new List<FeedbackPlayer>
            {
                Player(Fan(), fan, To(1f, 0f), 0.05f),
                Player(new TMPCharacterRotationItem { m_Pivot = BottomRight }, fan, To(6f, 0f), 0.05f),
                Player(Zigzag(), zigzag, To(1f, 0f), 0.05f),
            };
            using ProfilerRecorder rec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            foreach (FeedbackPlayer p in players)
                p.EnsureRuntime();
            for (int f = 0; f < 30; f++)
            {
                fan.text = zigzag.text = texts[f % 3];
                players[f % players.Count].Play();
                yield return null;
            }
            foreach (FeedbackPlayer p in players)
                p.Stop(StopMode.Hold);
            for (int f = 0; f < 5; f++)
                yield return null;
            var idle = new List<long>();
            for (int f = 0; f < 31; f++)
            {
                fan.characterSpacing = zigzag.characterSpacing = (f & 1) == 0 ? 1f : 0f;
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
                if (f % 10 == 0)
                    fan.text = zigzag.text = texts[(f / 10) % 3];
                else
                    fan.characterSpacing = zigzag.characterSpacing = (f & 1) == 0 ? 1f : 0f;
                players[f % players.Count].Play();
                yield return null;
                long d = rec.LastValue - baseline;
                if (f > 2 && d >= 64)
                {
                    allocating++;
                    over += d;
                }
                TMP_CharacterInfo c = zigzag.textInfo.characterInfo[1];
                if (zigzag.textInfo.meshInfo[0].vertices[c.vertexIndex] != c.vertex_BL.position)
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
            Debug.Log($"PROBE TF99 · baseline {baseline} · idle allocating frames {idleAllocating}/31 · allocating frames {allocating}/117 ({over} B) · positive {positive}/5 · moved {moved}/120");
            Assert.That(moved, Is.GreaterThan(60), "the characters moved in the window — the positive");
            if (Application.isEditor && !Application.isBatchMode)
                Assert.Ignore("a non-batch editor's windows allocate in the frames the scene changes — judged in batch and in a player");
#if UNITY_6000_3_OR_NEWER || !UNITY_EDITOR
            Assert.That(positive, Is.GreaterThanOrEqualTo(4), "the positive control");
            Assert.That(allocating, Is.LessThanOrEqualTo(idleAllocating + 3), "the fan and the zigzag allocate nothing once warm");
#else
            Assert.Ignore("6000.0's editor loop allocates in FlushDirty in each frame the scene changed — the IL2CPP player judges the allocation");
#endif
        }

        // ---- the unit: a character size is the font's ascender minus its descender, r = (Ascent Line − Descent Line) / Point
        // Size point sizes — a distance of p point sizes entered as p / r moves p × the point size: a Character Offset, a
        // Pitch and a Step Move

        [UnityTest]
        public IEnumerator TF100_TheCharacterSize([Values(0, 1, 2)] int kind)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            yield return null;
            UnityEngine.TextCore.FaceInfo face = t.font.faceInfo;
            float r = (face.ascentLine - face.descentLine) / face.pointSize;
            const float p = 0.5f;
            float pt = t.fontSize;
            Assert.That(Size(t, 0), Is.EqualTo(r * pt).Within(1e-3f), "a character's size — r point sizes");
            TargetItem item = kind == 0 ? new TMPCharacterOffsetItem()
                : kind == 1 ? new TMPCharacterSpreadItem { m_Pattern = TMPSpreadPattern.Alternate, m_AlternateRatio = 0f, m_AlternateDownRatio = 0f, m_PlaceOrder = TMPCharacterOrder.Forward, m_Pitch = p / r }
                : (TargetItem)Step(TMPCharacterOrder.Forward, 0f, 0f, new Vector2(0f, -p / r), 0f, Centre);
            FeedbackPlayer player = Player(item, t, To(kind == 0 ? p / r : 1f, 0f), 0.1f);
            player.Play();
            yield return Ended(player);
            for (int i = 0; i < 5; i++)
            {
                Vector3 moved = MovedCentre(t, i) - (Corners(t, i)[0] + Corners(t, i)[2]) * 0.5f;
                if (kind == 0)
                    Assert.That(moved.x, Is.EqualTo(p * pt).Within(1e-3f), $"character {i} — an offset of p point sizes");
                else if (kind == 1)
                    Assert.That(MovedCentre(t, i).x - MovedCentre(t, 0).x, Is.EqualTo(i * p * pt).Within(1e-3f), $"character {i} — p point sizes from the next");
                else
                    Assert.That(moved.y, Is.EqualTo(-i * p * pt).Within(1e-3f), $"character {i} — p point sizes down per place");
            }
        }

        // ---- right-to-left text: characterInfo's first is the rightmost on screen — Place Order Forward keeps it and sets the
        // rest a pitch apart leftward, Backward keeps the leftmost (the text's last) and sets the rest rightward · the step
        // counts from the text's first

        [UnityTest]
        public IEnumerator TF101_RightToLeft([Values(TMPCharacterOrder.Forward, TMPCharacterOrder.Backward)] TMPCharacterOrder order)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            t.isRightToLeftText = true;
            yield return null;
            Assert.That(CentreX(t, 0), Is.GreaterThan(CentreX(t, 4)), "the first on the right");
            TMPCharacterSpreadItem s = Step(order, 0f, 0f, new Vector2(0f, -0.1f), 0.6f, Centre);
            FeedbackPlayer p = Player(s, t, To(1f, 0f), 0.1f);
            p.Play();
            yield return Ended(p);
            var fails = new List<string>();
            Assert.That(Expect(t, s, 1f, fails, order.ToString()), Is.EqualTo(5));
            Assert.That(fails, Is.Empty);
            float size = Size(t, 2);
            for (int i = 0; i < 4; i++)
                Assert.That(MovedCentre(t, i).x - MovedCentre(t, i + 1).x, Is.EqualTo(0.6f * size).Within(1e-2f), $"character {i} a pitch right of {i + 1}");
            int first = order == TMPCharacterOrder.Forward ? 0 : 4;
            Assert.That(MovedCentre(t, first).x, Is.EqualTo(CentreX(t, first)).Within(1e-3f), "the first by Place Order stays");
            Assert.That(MovedCentre(t, first).y - (Corners(t, first)[0].y + Corners(t, first)[2].y) * 0.5f, Is.EqualTo(0f).Within(1e-3f), "its step 0");
        }
    }
}
