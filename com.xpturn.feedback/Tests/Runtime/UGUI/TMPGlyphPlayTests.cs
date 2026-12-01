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
    // the Character items' shapes in real frames on a text: a scale, an XY scale and a turn about a point of the character's
    // quad, in the order they started, the moves after them · a spread's shape · a tint of the vertex colours · a Tween's end
    // kept with its shape · the one-scale way for the rest. Expected values come from TMP's own quad (characterInfo's
    // corners: 0 bottom left · 1 top left · 2 top right · 3 bottom right)
    [PrebuildSetup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    [PostBuildCleanup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    public sealed class TMPGlyphPlayTests
    {
        const float Dt = 1f / 60f;
        static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
        static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        static readonly Vector2 TopRight = new Vector2(1f, 1f);
        static readonly Vector2 BottomRight = new Vector2(1f, 0f);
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

        TMP_Text Text(string text, GameObject canvas = null)
        {
            var go = new GameObject("tmp", typeof(RectTransform));
            m_Made.Add(go);
            go.transform.SetParent((canvas != null ? canvas : Canvas()).transform, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(900f, 120f);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            return t;
        }

        FeedbackPlayer Player(TargetItem item, Object target, FeedbackMotion motion, float duration, float delay = 0f)
        {
            var go = new GameObject("host");
            m_Made.Add(go);
            var p = go.AddComponent<FeedbackPlayer>();
            p.m_Items.Add(On(item, target, motion, duration, delay));
            m_Players.Add(p);
            return p;
        }

        static TargetItem On(TargetItem item, Object target, FeedbackMotion motion, float duration, float delay = 0f)
        {
            item.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = target, m_Path = "", m_Anchor = "" };
            item.m_Motion = motion;
            item.m_Timing.m_Duration = duration;
            item.m_Timing.m_Delay = delay;
            return item;
        }

        static TweenMotion To(Vector4 to)
        {
            TweenParams p = TweenParams.Default;
            p.m_Mode = TweenMode.To;
            p.m_To = to;
            return new TweenMotion { m_Params = p };
        }

        static TweenMotion From(Vector4 from)
        {
            TweenParams p = TweenParams.Default;
            p.m_Mode = TweenMode.From;
            p.m_From = from;
            return new TweenMotion { m_Params = p };
        }

        static OscillateMotion Wave(Vector4 a, float hz) => new OscillateMotion { m_Params = new OscillateParams { m_Amplitude = a, m_Frequency = hz } };

        static TargetItem Pivot(TargetItem item, Vector2 pivot)
        {
            switch (item)
            {
                case TMPCharacterScaleItem s:
                    s.m_Pivot = pivot;
                    break;
                case TMPCharacterScaleXYItem xy:
                    xy.m_Pivot = pivot;
                    break;
                case TMPCharacterRotationItem r:
                    r.m_Pivot = pivot;
                    break;
            }
            return item;
        }

        static TMPCharacterSpreadItem Spread(TMPSpreadPattern pattern, int seed, float ratio = 0.4f)
            => new TMPCharacterSpreadItem { m_Pattern = pattern, m_Seed = seed, m_AlternateRatio = ratio };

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

        // TMP's own quad
        static Vector3[] Corners(TMP_Text t, int i)
        {
            TMP_CharacterInfo c = t.textInfo.characterInfo[i];
            return new[] { c.vertex_BL.position, c.vertex_TL.position, c.vertex_TR.position, c.vertex_BR.position };
        }

        static Color32[] CornerColors(TMP_Text t, int i)
        {
            TMP_CharacterInfo c = t.textInfo.characterInfo[i];
            return new[] { c.vertex_BL.color, c.vertex_TL.color, c.vertex_TR.color, c.vertex_BR.color };
        }

        // the uploaded quad — characterInfo's order, a reverse sort mirrored
        static Vector3[] Uploaded(TMP_Text t, int i)
        {
            TMP_CharacterInfo c = t.textInfo.characterInfo[i];
            Vector3[] v = MeshOf(t, c.materialReferenceIndex).vertices;
            int at = c.vertexIndex;
            if (t.geometrySortingOrder == VertexSortingOrder.Reverse)
                at = t.textInfo.meshInfo[c.materialReferenceIndex].vertexCount - 4 - at;
            return new[] { v[at], v[at + 1], v[at + 2], v[at + 3] };
        }

        static Color32[] UploadedColors(TMP_Text t, int i)
        {
            TMP_CharacterInfo c = t.textInfo.characterInfo[i];
            var colors = new List<Color32>();
            MeshOf(t, c.materialReferenceIndex).GetColors(colors);
            int at = c.vertexIndex;
            if (t.geometrySortingOrder == VertexSortingOrder.Reverse)
                at = t.textInfo.meshInfo[c.materialReferenceIndex].vertexCount - 4 - at;
            return new[] { colors[at], colors[at + 1], colors[at + 2], colors[at + 3] };
        }

        // the point of a quad — its centre as (v0 + v2) / 2, another the bilinear point of its corners
        static Vector3 Point(Vector3[] c, Vector2 pivot)
        {
            if (pivot == Centre)
                return (c[0] + c[2]) * 0.5f;
            Vector3 bottom = c[0] + (c[3] - c[0]) * pivot.x;
            Vector3 top = c[1] + (c[2] - c[1]) * pivot.x;
            return bottom + (top - bottom) * pivot.y;
        }

        static Vector3 About(Vector3 r, Vector3 p, float a, float b, float c, float d)
            => new Vector3(p.x + a * (r.x - p.x) + b * (r.y - p.y), p.y + c * (r.x - p.x) + d * (r.y - p.y), r.z);

        static Vector3 Scaled(Vector3 r, Vector3 p, float sx, float sy) => About(r, p, sx, 0f, 0f, sy);

        static Vector3 Turned(Vector3 r, Vector3 p, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            return About(r, p, Mathf.Cos(rad), -Mathf.Sin(rad), Mathf.Sin(rad), Mathf.Cos(rad));
        }

        static bool SameBits(Vector3 a, Vector3 b) => BitConverter.SingleToInt32Bits(a.x) == BitConverter.SingleToInt32Bits(b.x)
            && BitConverter.SingleToInt32Bits(a.y) == BitConverter.SingleToInt32Bits(b.y) && BitConverter.SingleToInt32Bits(a.z) == BitConverter.SingleToInt32Bits(b.z);

        static float Size(TMP_Text t, int i) => t.textInfo.characterInfo[i].ascender - t.textInfo.characterInfo[i].descender;

        static float Angle(Vector3 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

        static void Near(Vector3 actual, Vector3 expected, string what, float tolerance = 1e-3f)
            => Assert.That(Vector3.Distance(actual, expected), Is.LessThan(tolerance), what + " — " + actual.ToString("F4") + " against " + expected.ToString("F4"));

        static IEnumerable<int> Visible(TMP_Text t)
        {
            for (int i = 0; i < t.textInfo.characterCount; i++)
                if (t.textInfo.characterInfo[i].isVisible)
                    yield return i;
        }

        // ---- a scale about a point of the quad leaves that point where it was — X and Y apart, the Scale's pivot too; an
        // italic quad (a parallelogram) and a turned one (<rotate>) take the point of their own corners

        [UnityTest]
        public IEnumerator TF11_ThePivotStays([Values(0, 1, 2, 3)] int place, [Values(0, 1, 2)] int style)
        {
            Time.captureDeltaTime = Dt;
            Vector2[] pivots = { Centre, new Vector2(0.5f, 0f), BottomLeft, BottomRight };
            string[] texts = { "Ag1,", "<i>Ag1,</i>", "<rotate=30>Ag1,</rotate>" };
            Vector2 pivot = pivots[place];
            TMP_Text xy = Text(texts[style]);
            TMP_Text one = Text(texts[style]);
            yield return null;
            FeedbackPlayer a = Player(Pivot(new TMPCharacterScaleXYItem(), pivot), xy, To(new Vector4(2f, 0.5f, 0f, 0f)), 0.1f);
            FeedbackPlayer b = Player(Pivot(new TMPCharacterScaleItem(), pivot), one, To(new Vector4(1.5f, 0f, 0f, 0f)), 0.1f);
            a.Play();
            b.Play();
            yield return Ended(a, b);
            foreach (int i in Visible(xy))
            {
                Vector3[] c = Corners(xy, i), u = Uploaded(xy, i);
                Vector3 p = Point(c, pivot);
                for (int q = 0; q < 4; q++)
                    Near(u[q], Scaled(c[q], p, 2f, 0.5f), $"XY · character {i} · corner {q}");
                Near(Point(u, pivot), p, $"XY · character {i} · the pivot stays");
            }
            foreach (int i in Visible(one))
            {
                Vector3[] c = Corners(one, i), u = Uploaded(one, i);
                Vector3 p = Point(c, pivot);
                for (int q = 0; q < 4; q++)
                    Near(u[q], Scaled(c[q], p, 1.5f, 1.5f), $"Scale · character {i} · corner {q}");
            }
        }

        // ---- scales and turns apply in the order they started, each about its point of the original quad: two pivots ·
        // the same pivot (a scale and an XY scale — either order) · an XY scale and a turn about the centre (not either order).
        // The first runs longer, so the ends come in the other order — a kept value keeps its record's start order

        [UnityTest]
        public IEnumerator TF12_ScalesAndTurnsInStartOrder([Values(0, 1, 2, 3, 4)] int place)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("Ag1");
            yield return null;
            TargetItem scale = Pivot(new TMPCharacterScaleItem(), BottomLeft);
            TargetItem xy = Pivot(new TMPCharacterScaleXYItem(), place == 2 ? BottomLeft : place >= 3 ? Centre : TopRight);
            TargetItem turn = Pivot(new TMPCharacterRotationItem(), Centre);
            Vector4 xyTo = place == 2 ? new Vector4(0.5f, 1.5f, 0f, 0f) : place >= 3 ? new Vector4(2f, 0.5f, 0f, 0f) : new Vector4(0.5f, 0.5f, 0f, 0f);
            TargetItem first, second;
            FeedbackMotion firstMotion, secondMotion;
            switch (place)
            {
                case 0:
                case 2:
                    first = scale;
                    firstMotion = To(new Vector4(2f, 0f, 0f, 0f));
                    second = xy;
                    secondMotion = To(xyTo);
                    break;
                case 1:
                    first = xy;
                    firstMotion = To(xyTo);
                    second = scale;
                    secondMotion = To(new Vector4(2f, 0f, 0f, 0f));
                    break;
                case 3:
                    first = xy;
                    firstMotion = To(xyTo);
                    second = turn;
                    secondMotion = To(new Vector4(90f, 0f, 0f, 0f));
                    break;
                default:
                    first = turn;
                    firstMotion = To(new Vector4(90f, 0f, 0f, 0f));
                    second = xy;
                    secondMotion = To(xyTo);
                    break;
            }
            FeedbackPlayer a = Player(first, t, firstMotion, 0.3f);
            FeedbackPlayer b = Player(second, t, secondMotion, 0.1f);
            a.Play();
            yield return null;
            yield return null;
            b.Play();
            yield return Ended(a, b);
            foreach (int i in Visible(t))
            {
                Vector3[] c = Corners(t, i), u = Uploaded(t, i);
                for (int q = 0; q < 4; q++)
                {
                    Vector3 e;
                    switch (place)
                    {
                        case 0:
                            e = Scaled(Scaled(c[q], Point(c, BottomLeft), 2f, 2f), Point(c, TopRight), 0.5f, 0.5f);
                            break;
                        case 1:
                            e = Scaled(Scaled(c[q], Point(c, TopRight), 0.5f, 0.5f), Point(c, BottomLeft), 2f, 2f);
                            break;
                        case 2:
                        {
                            e = Scaled(Scaled(c[q], Point(c, BottomLeft), 2f, 2f), Point(c, BottomLeft), 0.5f, 1.5f);
                            Vector3 other = Scaled(Scaled(c[q], Point(c, BottomLeft), 0.5f, 1.5f), Point(c, BottomLeft), 2f, 2f);
                            Near(e, other, "one pivot — either order");
                            break;
                        }
                        case 3:
                            e = Turned(Scaled(c[q], Point(c, Centre), 2f, 0.5f), Point(c, Centre), 90f);
                            break;
                        default:
                            e = Scaled(Turned(c[q], Point(c, Centre), 90f), Point(c, Centre), 2f, 0.5f);
                            break;
                    }
                    Near(u[q], e, $"place {place} · character {i} · corner {q}");
                }
            }
        }

        // ---- a Tween's end keeps its pivot through the text's rebuilds · a Revert puts the start back with its pivot · the
        // next Tween starts from the kept value · a Restore puts the first value back · a Spread's end keeps its shape

        [UnityTest]
        public IEnumerator TF12b_ATweensEndKeepsItsShape()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("Ag1");
            yield return null;
            FeedbackPlayer pop = Player(Pivot(new TMPCharacterScaleItem(), BottomRight), t, To(new Vector4(1.2f, 0f, 0f, 0f)), 0.1f);
            pop.Play();
            yield return Ended(pop);
            void AtBottomRight(string what)
            {
                foreach (int i in Visible(t))
                {
                    Vector3[] c = Corners(t, i), u = Uploaded(t, i);
                    for (int q = 0; q < 4; q++)
                        Near(u[q], Scaled(c[q], Point(c, BottomRight), 1.2f, 1.2f), $"{what} · character {i} · corner {q}");
                }
            }
            AtBottomRight("the end");
            t.SetText("1gA,");
            yield return null;
            yield return null;
            AtBottomRight("rebuilt with another text");

            FeedbackPlayer other = Player(Pivot(new TMPCharacterScaleItem(), BottomLeft), t, To(new Vector4(2f, 0f, 0f, 0f)), 1f);
            other.Play();
            for (int f = 0; f < 10; f++)
                yield return null;
            other.Stop(StopMode.Revert);
            yield return null;
            yield return null;
            AtBottomRight("reverted");

            FeedbackPlayer next = Player(Pivot(new TMPCharacterScaleItem(), BottomRight), t, To(new Vector4(1f, 0f, 0f, 0f)), 0.5f);
            next.Play();
            yield return null;
            Vector3[] c0 = Corners(t, 0), u0 = Uploaded(t, 0);
            float width = (u0[3].x - u0[0].x) / (c0[3].x - c0[0].x);
            Assert.That(width, Is.InRange(1.12f, 1.2001f), "the next Tween starts from the kept 1.2");
            next.Stop(StopMode.Hold);
            pop.Restore();
            yield return null;
            yield return null;
            foreach (int i in Visible(t))
            {
                Vector3[] c = Corners(t, i), u = Uploaded(t, i);
                for (int q = 0; q < 4; q++)
                    Near(u[q], c[q], $"restored · character {i} · corner {q}", 1e-4f);
            }

            TMP_Text s = Text("Ag1");
            yield return null;
            FeedbackPlayer spread = Player(Spread(TMPSpreadPattern.Scatter, 3), s, To(new Vector4(1f, 30f, 0f, 0f)), 0.1f);
            spread.Play();
            yield return Ended(spread);
            var before = new List<Vector3[]>();
            foreach (int i in Visible(s))
                before.Add(Uploaded(s, i));
            s.ForceMeshUpdate();
            yield return null;
            int n = 0;
            foreach (int i in Visible(s))
            {
                Vector3[] u = Uploaded(s, i);
                for (int q = 0; q < 4; q++)
                    Near(u[q], before[n][q], $"a spread rebuilt · character {i} · corner {q}", 1e-4f);
                n++;
            }
        }

        // ---- a turn about the pivot, counter-clockwise · after an XY scale that started first · the offset after both,
        // not turned · z kept

        [UnityTest]
        public IEnumerator TF13_ATurnAboutItsPivot([Values(0, 1)] int place)
        {
            Time.captureDeltaTime = Dt;
            Vector2 pivot = place == 0 ? Centre : BottomLeft;
            TMP_Text t = Text("Ag1");
            TMP_Text all = Text("Ag1");
            yield return null;
            FeedbackPlayer turn = Player(Pivot(new TMPCharacterRotationItem(), pivot), t, To(new Vector4(30f, 0f, 0f, 0f)), 0.1f);
            turn.Play();
            FeedbackPlayer xy = Player(Pivot(new TMPCharacterScaleXYItem(), pivot), all, To(new Vector4(2f, 1f, 0f, 0f)), 0.3f);
            xy.Play();
            yield return null;
            FeedbackPlayer turn2 = Player(Pivot(new TMPCharacterRotationItem(), pivot), all, To(new Vector4(30f, 0f, 0f, 0f)), 0.1f);
            turn2.Play();
            FeedbackPlayer move = Player(new TMPCharacterOffsetItem(), all, To(new Vector4(0.5f, 0f, 0f, 0f)), 0.1f);
            move.Play();
            yield return Ended(turn, xy, turn2, move);
            foreach (int i in Visible(t))
            {
                Vector3[] c = Corners(t, i), u = Uploaded(t, i);
                Vector3 p = Point(c, pivot);
                for (int q = 0; q < 4; q++)
                    Near(u[q], Turned(c[q], p, 30f), $"turned · character {i} · corner {q}");
                Assert.That(Angle(u[3] - u[0]), Is.EqualTo(30f).Within(1e-2f), "the bottom edge at 30°, counter-clockwise");
            }
            foreach (int i in Visible(all))
            {
                Vector3[] c = Corners(all, i), u = Uploaded(all, i);
                Vector3 p = Point(c, pivot);
                var shift = new Vector3(0.5f * Size(all, i), 0f, 0f);
                for (int q = 0; q < 4; q++)
                {
                    Near(u[q], Turned(Scaled(c[q], p, 2f, 1f), p, 30f) + shift, $"scaled · turned · moved · character {i} · corner {q}");
                    Assert.That(u[q].z, Is.EqualTo(c[q].z), "z kept");
                }
            }
        }

        // ---- a Spread's shape: Scatter moves each character one character size and turns it 30° — the same every play,
        // whatever the play's seed, another for another Seed · Alternate: the first from the left down, the next up, by
        // the ratio, unturned

        [UnityTest]
        public IEnumerator TF14_ASpreadsShape()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text a = Text("Ag1g");
            TMP_Text b = Text("Ag1g");
            TMP_Text other = Text("Ag1g");
            TMP_Text alternate = Text("Ag1g");
            yield return null;
            FeedbackPlayer pa = Player(Spread(TMPSpreadPattern.Scatter, 3), a, To(new Vector4(1f, 30f, 0f, 0f)), 0.1f);
            FeedbackPlayer pb = Player(Spread(TMPSpreadPattern.Scatter, 3), b, To(new Vector4(1f, 30f, 0f, 0f)), 0.1f);
            FeedbackPlayer po = Player(Spread(TMPSpreadPattern.Scatter, 4), other, To(new Vector4(1f, 30f, 0f, 0f)), 0.1f);
            FeedbackPlayer pl = Player(Spread(TMPSpreadPattern.Alternate, 3, 0.5f), alternate, To(new Vector4(1f, 30f, 0f, 0f)), 0.1f);
            pa.Play(PlayArgs.Default.WithSeed(1u));
            pb.Play(PlayArgs.Default.WithSeed(2u));
            po.Play(PlayArgs.Default.WithSeed(1u));
            pl.Play();
            yield return Ended(pa, pb, po, pl);
            int differ = 0;
            foreach (int i in Visible(a))
            {
                Vector3[] c = Corners(a, i), ua = Uploaded(a, i), ub = Uploaded(b, i), uo = Uploaded(other, i);
                for (int q = 0; q < 4; q++)
                    Near(ua[q], ub[q], $"the same Seed, another play seed · character {i} · corner {q}", 1e-4f);
                Vector3 moved = Point(ua, Centre) - Point(c, Centre);
                Assert.That(moved.magnitude, Is.EqualTo(Size(a, i)).Within(1e-2f), $"character {i} moved one character size");
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(Angle(ua[3] - ua[0]), 0f)), Is.EqualTo(30f).Within(1e-2f), $"character {i} turned 30°");
                if (Vector3.Distance(ua[0], uo[0]) > 1e-3f)
                    differ++;
            }
            Assert.That(differ, Is.GreaterThan(0), "another Seed — another shape");
            foreach (int i in Visible(alternate))
            {
                Vector3[] c = Corners(alternate, i), u = Uploaded(alternate, i);
                var down = new Vector3(0f, (i % 2 == 0 ? -1f : 1f) * 0.5f * Size(alternate, i), 0f);
                for (int q = 0; q < 4; q++)
                    Near(u[q], c[q] + down, $"alternate · character {i} · corner {q}");
            }
        }

        // ---- a tint multiplies the vertex colours' red, green and blue — rounded, cut at 255 — under the rich text's colour
        // and the vertex gradient, the alpha left to Character Alpha, no rebuild · under a UI/Color the text's new colour is
        // the one tinted

        [UnityTest]
        public IEnumerator TF15_ATintMultipliesTheColour()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("<color=#FF8040>Ag</color>1");
            TMP_Text gradient = Text("Ag1");
            gradient.enableVertexGradient = true;
            gradient.colorGradient = new VertexGradient(new Color(1f, 0.2f, 0.2f), new Color(0.2f, 1f, 0.2f), new Color(0.2f, 0.2f, 1f), new Color(0.6f, 0.6f, 0.6f));
            TMP_Text ui = Text("Ag1");
            yield return null;
            yield return null;
            int rebuilds = 0;
            Action<TMP_TextInfo> counted = _ => rebuilds++;
            t.OnPreRenderText += counted;
            gradient.OnPreRenderText += counted;
            var tint = new Vector4(0.5f, 1f, 2f, 1f);
            FeedbackPlayer a = Player(new TMPCharacterColorItem(), t, To(tint), 0.1f);
            FeedbackPlayer alpha = Player(new TMPCharacterAlphaItem(), t, To(new Vector4(0.5f, 0f, 0f, 0f)), 0.1f);
            FeedbackPlayer g = Player(new TMPCharacterColorItem(), gradient, To(tint), 0.1f);
            a.Play();
            alpha.Play();
            g.Play();
            yield return Ended(a, alpha, g);
            t.OnPreRenderText -= counted;
            gradient.OnPreRenderText -= counted;
            Assert.That(rebuilds, Is.EqualTo(0), "the tint rebuilds no mesh");
            foreach (int i in Visible(t))
            {
                Color32[] s = CornerColors(t, i), u = UploadedColors(t, i);
                for (int q = 0; q < 4; q++)
                {
                    Assert.That(u[q].r, Is.EqualTo(Tinted(s[q].r, 0.5f)), $"red · character {i}");
                    Assert.That(u[q].g, Is.EqualTo(s[q].g), $"green · character {i}");
                    Assert.That(u[q].b, Is.EqualTo(Tinted(s[q].b, 2f)), $"blue — up to white · character {i}");
                    Assert.That(u[q].a, Is.EqualTo((byte)(s[q].a * 0.5f + 0.5f)), $"alpha — Character Alpha's · character {i}");
                }
            }
            Assert.That(CornerColors(t, 0)[0].r, Is.EqualTo(255), "the rich text's colour under the tint");
            foreach (int i in Visible(gradient))
            {
                Color32[] s = CornerColors(gradient, i), u = UploadedColors(gradient, i);
                for (int q = 0; q < 4; q++)
                {
                    Assert.That(u[q].r, Is.EqualTo(Tinted(s[q].r, 0.5f)), $"gradient red · character {i} · corner {q}");
                    Assert.That(u[q].b, Is.EqualTo(Tinted(s[q].b, 2f)), $"gradient blue · character {i} · corner {q}");
                    Assert.That(u[q].a, Is.EqualTo(s[q].a), "the alpha untouched");
                }
            }

            FeedbackPlayer kept = Player(new TMPCharacterColorItem(), ui, To(new Vector4(0.5f, 0.5f, 0.5f, 1f)), 0.1f);
            kept.Play();
            yield return Ended(kept);
            FeedbackPlayer colour = Player(new GraphicColorItem(), ui, To(new Vector4(0f, 1f, 0f, 1f)), 0.1f);
            colour.Play();
            yield return Ended(colour);
            foreach (int i in Visible(ui))
            {
                Color32[] s = CornerColors(ui, i), u = UploadedColors(ui, i);
                Assert.That(s[0].g, Is.EqualTo(255), "UI/Color wrote the text's colour");
                for (int q = 0; q < 4; q++)
                    Assert.That(u[q].g, Is.EqualTo(Tinted(s[q].g, 0.5f)), $"the new colour tinted · character {i}");
            }
        }

        static byte Tinted(byte c, float t)
        {
            float x = c * t + 0.5f;
            return x >= 255f ? (byte)255 : (byte)x;
        }

        // ---- the Character items of before — a scale about the centre, an offset, an alpha — write the vertices as they
        // did: the one-scale way, bit for bit (an italic text, where the bilinear centre is not (v0 + v2) / 2 to the bit)

        [UnityTest]
        public IEnumerator TF40_TheOneScaleWayKeepsItsBits()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("<i>The quick brown fox 0123456789 jumps</i>");
            t.fontSize = 37.3f;
            yield return null;
            FeedbackPlayer scale = Player(new TMPCharacterScaleItem(), t, To(new Vector4(1.5f, 0f, 0f, 0f)), 0.1f);
            FeedbackPlayer move = Player(new TMPCharacterOffsetItem(), t, To(new Vector4(0.25f, -0.5f, 0f, 0f)), 0.1f);
            FeedbackPlayer alpha = Player(new TMPCharacterAlphaItem(), t, To(new Vector4(0.5f, 0f, 0f, 0f)), 0.1f);
            scale.Play();
            move.Play();
            alpha.Play();
            yield return Ended(scale, move, alpha);
            foreach (int i in Visible(t))
            {
                Vector3[] c = Corners(t, i), u = Uploaded(t, i);
                Color32[] s = CornerColors(t, i), uc = UploadedColors(t, i);
                Vector3 center = (c[0] + c[2]) * 0.5f;
                float size = Size(t, i);
                var shift = new Vector3(0.25f * size, -0.5f * size, 0f);
                for (int q = 0; q < 4; q++)
                {
                    Assert.That(SameBits(u[q], center + (c[q] - center) * 1.5f + shift), Is.True, $"character {i} · corner {q} — the bits of the one-scale way");
                    Assert.That(uc[q], Is.EqualTo(new Color32(s[q].r, s[q].g, s[q].b, (byte)(s[q].a * 0.5f + 0.5f))), $"character {i} · corner {q} — the colour");
                }
            }
        }

        // ---- a scale that ends at the original about another pivot is no term: an offset beside it writes the one-scale way

        [UnityTest]
        public IEnumerator TF46_AnEndAtTheOriginalTakesTheOneScaleWay()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("<i>The quick brown fox 0123456789 jumps</i>");
            t.fontSize = 37.3f;
            yield return null;
            FeedbackPlayer pop = Player(Pivot(new TMPCharacterScaleItem(), BottomRight), t, From(Vector4.zero), 0.1f);
            FeedbackPlayer move = Player(new TMPCharacterOffsetItem(), t, To(new Vector4(0.25f, 0f, 0f, 0f)), 0.1f);
            pop.Play();
            move.Play();
            yield return Ended(pop, move);
            foreach (int i in Visible(t))
            {
                Vector3[] c = Corners(t, i), u = Uploaded(t, i);
                Vector3 center = (c[0] + c[2]) * 0.5f;
                var shift = new Vector3(0.25f * Size(t, i), 0f, 0f);
                for (int q = 0; q < 4; q++)
                {
                    Assert.That(SameBits(u[q], center + (c[q] - center) * 1f + shift), Is.True, $"character {i} · corner {q} — the one-scale way");
                }
            }
        }

        // ---- the Interval stagger on the new items: the neighbours one interval apart, the play's length from its characters

        [UnityTest]
        public IEnumerator TF43_IntervalOnTheNewItems([Values(0, 1, 2)] int which)
        {
            Time.captureDeltaTime = Dt;
            const float d = 0.2f, interval = 0.1f;
            TMP_Text t = Text("12345");
            yield return null;
            TargetItem item;
            Vector4 to;
            switch (which)
            {
                case 0:
                    item = new TMPCharacterRotationItem { m_StaggerMode = TMPStaggerMode.Interval, m_Interval = interval, m_Characters = 3 };
                    to = new Vector4(30f, 0f, 0f, 0f);
                    break;
                case 1:
                    item = new TMPCharacterScaleXYItem { m_StaggerMode = TMPStaggerMode.Interval, m_Interval = interval, m_Characters = 3 };
                    to = new Vector4(2f, 0.5f, 0f, 0f);
                    break;
                default:
                    item = new TMPCharacterSpreadItem { m_StaggerMode = TMPStaggerMode.Interval, m_Interval = interval, m_Characters = 3, m_Seed = 5 };
                    to = new Vector4(1f, 30f, 0f, 0f);
                    break;
            }
            FeedbackPlayer p = Player(item, t, To(to), d);
            PlaybackHandle h = p.Play();
            Assert.That(p.GetDuration(h), Is.EqualTo(d + 4 * interval).Within(1e-4f), "the play's length — five characters");
            var first = new int[5];
            for (int i = 0; i < 5; i++)
                first[i] = -1;
            int frame = 0;
            while (p.IsPlaying && frame < 600)
            {
                yield return null;
                frame++;
                for (int i = 0; i < 5; i++)
                    if (first[i] < 0 && Vector3.Distance(Uploaded(t, i)[0], Corners(t, i)[0]) > 1e-2f)
                        first[i] = frame;
            }
            for (int i = 1; i < 5; i++)
                Assert.That(first[i] - first[i - 1], Is.InRange(5, 7), $"characters {i - 1} → {i}: one interval apart (6 frames)");
        }

        // ---- the start order of one frame: one player's items in the list's order · players in the order they were played,
        // not made · With Previous counts an item's Delay from the item before it

        [UnityTest]
        public IEnumerator TF44_TheOrderOfOneFrame([Values(0, 1, 2, 3)] int place)
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("Ag1");
            yield return null;
            TargetItem xy = Pivot(new TMPCharacterScaleXYItem(), TopRight);
            TargetItem scale = Pivot(new TMPCharacterScaleItem(), BottomLeft);
            FeedbackMotion xyTo = To(new Vector4(0.5f, 0.5f, 0f, 0f)), scaleTo = To(new Vector4(2f, 0f, 0f, 0f));
            bool scaleFirst;
            var players = new List<FeedbackPlayer>();
            switch (place)
            {
                case 0:
                case 1:
                {
                    var go = new GameObject("host");
                    m_Made.Add(go);
                    var p = go.AddComponent<FeedbackPlayer>();
                    m_Players.Add(p);
                    if (place == 0)
                    {
                        p.m_Items.Add(On(xy, t, xyTo, 0.1f));
                        p.m_Items.Add(On(scale, t, scaleTo, 0.1f));
                    }
                    else
                    {
                        p.m_Items.Add(On(scale, t, scaleTo, 0.1f));
                        p.m_Items.Add(On(xy, t, xyTo, 0.1f));
                    }
                    scaleFirst = place == 1;
                    p.Play();
                    players.Add(p);
                    break;
                }
                case 2:
                {
                    FeedbackPlayer made = Player(xy, t, xyTo, 0.1f);
                    FeedbackPlayer later = Player(scale, t, scaleTo, 0.1f);
                    yield return null;
                    later.Play();
                    made.Play();
                    scaleFirst = true;
                    players.Add(made);
                    players.Add(later);
                    break;
                }
                default:
                {
                    var go = new GameObject("host");
                    m_Made.Add(go);
                    var p = go.AddComponent<FeedbackPlayer>();
                    m_Players.Add(p);
                    p.m_Items.Add(On(scale, t, scaleTo, 0.1f, 0.1f));
                    p.m_Items.Add(On(xy, t, xyTo, 0.1f, 0.05f));
                    scaleFirst = true;
                    p.Play();
                    players.Add(p);
                    break;
                }
            }
            yield return Ended(players.ToArray());
            foreach (int i in Visible(t))
            {
                Vector3[] c = Corners(t, i), u = Uploaded(t, i);
                for (int q = 0; q < 4; q++)
                {
                    Vector3 e = scaleFirst
                        ? Scaled(Scaled(c[q], Point(c, BottomLeft), 2f, 2f), Point(c, TopRight), 0.5f, 0.5f)
                        : Scaled(Scaled(c[q], Point(c, TopRight), 0.5f, 0.5f), Point(c, BottomLeft), 2f, 2f);
                    Near(u[q], e, $"place {place} · character {i} · corner {q}");
                }
            }
        }

        // ---- the new items on one text — an XY scale and a scale about other pivots, a turn, a tint, a spread — allocate
        // nothing once warm, the text rebuilt every other frame

        [UnityTest]
        public IEnumerator TF16_FrameAllocation()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("G1 characters");
            var players = new List<FeedbackPlayer>
            {
                Player(Pivot(new TMPCharacterScaleXYItem(), BottomRight), t, Wave(new Vector4(0.2f, 0.1f, 0f, 0f), 2f), 5f),
                Player(Pivot(new TMPCharacterScaleItem(), BottomLeft), t, Wave(new Vector4(0.2f, 0f, 0f, 0f), 3f), 5f),
                Player(Pivot(new TMPCharacterRotationItem(), BottomLeft), t, Wave(new Vector4(15f, 0f, 0f, 0f), 1f), 5f),
                Player(new TMPCharacterColorItem(), t, Wave(new Vector4(0.3f, 0.3f, 0.3f, 0f), 1f), 5f),
                Player(Spread(TMPSpreadPattern.Scatter, 2), t, Wave(new Vector4(0.3f, 10f, 0f, 0f), 2f), 5f),
                Player(Pivot(new TMPCharacterRotationItem(), TopRight), t, To(new Vector4(20f, 0f, 0f, 0f)), 0.2f),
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
                players[f % players.Count].Play();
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
                players[f % players.Count].Play();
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
            Debug.Log($"PROBE TF16 · baseline {baseline} · idle allocating frames {idleAllocating}/31 · allocating frames {allocating}/117 ({over} B) · positive {positive}/5 · moved {moved}/120");
            Assert.That(moved, Is.GreaterThan(60), "the characters moved in the window — the positive");
            Assert.That(positive, Is.GreaterThanOrEqualTo(4), "the positive control");
            Assert.That(allocating, Is.LessThanOrEqualTo(idleAllocating + 3), "the plays allocate nothing once warm");
        }
    }
}
