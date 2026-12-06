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
    // Tweens chained on one channel of one text: each character follows, of the running Tweens whose turn came to it, the
    // latest started, else the earliest started at its start. Seen on a paused play seeked to a time (the frame after shows
    // that time's values). Expected values come from the Tweens' keys (From To, Linear), the characters' turns (Interval:
    // place × Interval · Share: T ≥ stagger × share) and TMP's own layout (characterInfo's corners — 0 bottom left · 1 top
    // left · 2 top right · 3 bottom right)
    [PrebuildSetup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    [PostBuildCleanup("xpTURN.Feedback.Tests.Editor.FeedbackTestAssets")]
    public sealed class TMPChainTurnPlayTests
    {
        const float Dt = 1f / 60f;
        // an alpha is a byte: within one step of its rounding
        const float AlphaTolerance = 1f / 255f + 1e-4f;
        readonly List<FeedbackPlayer> m_Players = new List<FeedbackPlayer>();
        readonly List<Object> m_Made = new List<Object>();

        static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
        static readonly Vector2 BottomRight = new Vector2(1f, 0f);
        static readonly Vector2 BottomLeft = new Vector2(0f, 0f);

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
            ((RectTransform)go.transform).sizeDelta = new Vector2(600f, 80f);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            return t;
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

        static T Timed<T>(T item, TMP_Text t, FeedbackMotion motion, float duration, float delay) where T : TargetItem
        {
            item.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = t, m_Path = "", m_Anchor = "" };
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

        static OscillateMotion Wave(float x, float hz) => new OscillateMotion { m_Params = new OscillateParams { m_Amplitude = new Vector4(x, 0f, 0f, 0f), m_Frequency = hz } };

        // an Interval stagger over five characters
        static TMPCharacterAlphaItem Alpha(TMP_Text t, float from, float to, float duration, float delay, TMPCharacterOrder order = TMPCharacterOrder.Forward,
            bool skip = false, float interval = 0.1f)
            => Timed(new TMPCharacterAlphaItem { m_StaggerMode = TMPStaggerMode.Interval, m_Interval = interval, m_Characters = 5, m_Order = order, m_SkipSpaces = skip },
                t, FromTo(from, to), duration, delay);

        // a Share stagger
        static TMPCharacterAlphaItem SharedAlpha(TMP_Text t, FeedbackMotion motion, float duration, float delay, float stagger)
            => Timed(new TMPCharacterAlphaItem { m_StaggerMode = TMPStaggerMode.Share, m_Stagger = stagger, m_Characters = 5 }, t, motion, duration, delay);

        static TMPCharacterScaleItem Scale(TMP_Text t, float from, float to, float duration, float delay, Vector2 pivot, float interval = 0.1f)
            => Timed(new TMPCharacterScaleItem { m_StaggerMode = TMPStaggerMode.Interval, m_Interval = interval, m_Characters = 5, m_Pivot = pivot },
                t, FromTo(from, to), duration, delay);

        static TMPCharacterScaleItem SharedScale(TMP_Text t, float from, float to, float duration, float delay, Vector2 pivot, float stagger)
            => Timed(new TMPCharacterScaleItem { m_StaggerMode = TMPStaggerMode.Share, m_Stagger = stagger, m_Characters = 5, m_Pivot = pivot },
                t, FromTo(from, to), duration, delay);

        // a turn of every character at once
        static TMPCharacterRotationItem Turn(TMP_Text t, float degrees, float duration, float delay, Vector2 pivot)
            => Timed(new TMPCharacterRotationItem { m_StaggerMode = TMPStaggerMode.Share, m_Stagger = 0f, m_Characters = 5, m_Pivot = pivot },
                t, FromTo(0f, degrees), duration, delay);

        // the play started, paused and seeked to a time — the frame after shows that time's values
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

        static IEnumerator Ended(FeedbackPlayer p)
        {
            p.Resume();
            for (int guard = 0; guard < 600 && p.IsPlaying; guard++)
                yield return null;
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

        // a step of a character's fold: a scale or a turn (degrees, counter-clockwise) about a point of the original quad
        readonly struct Step
        {
            internal readonly bool Turn;
            internal readonly float Value;
            internal readonly Vector2 Pivot;

            Step(bool turn, float value, Vector2 pivot)
            {
                Turn = turn;
                Value = value;
                Pivot = pivot;
            }

            internal static Step Scale(float value, Vector2 pivot) => new Step(false, value, pivot);

            internal static Step Turned(float degrees, Vector2 pivot) => new Step(true, degrees, pivot);
        }

        // the original quad through the steps in order
        static Vector3[] Folded(Vector3[] quad, params Step[] steps)
        {
            var r = (Vector3[])quad.Clone();
            foreach (Step step in steps)
            {
                Vector3 bottom = quad[0] + (quad[3] - quad[0]) * step.Pivot.x;
                Vector3 top = quad[1] + (quad[2] - quad[1]) * step.Pivot.x;
                Vector3 p = bottom + (top - bottom) * step.Pivot.y;
                float radians = step.Value * Mathf.Deg2Rad, cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
                for (int q = 0; q < 4; q++)
                {
                    float ux = r[q].x - p.x, uy = r[q].y - p.y;
                    r[q] = step.Turn
                        ? new Vector3(p.x + cos * ux - sin * uy, p.y + sin * ux + cos * uy, quad[q].z)
                        : new Vector3(p.x + ux * step.Value, p.y + uy * step.Value, quad[q].z);
                }
            }
            return r;
        }

        // character i's uploaded corners against its quad folded — within 1e-4 of its size
        static void ExpectQuad(List<string> fails, string when, TMP_Text t, int i, params Step[] steps)
        {
            Vector3[] e = Folded(Corners(t, i), steps), u = Uploaded(t, i);
            float tolerance = Size(t, i) * 1e-4f;
            for (int q = 0; q < 4; q++)
                if (Vector3.Distance(u[q], e[q]) > tolerance)
                    fails.Add($"{when} · character {i} · corner {q}: {u[q]:F4} against {e[q]:F4}");
        }

        // each drawn character's width over TMP's own
        static List<float> Widths(TMP_Text t)
        {
            var w = new List<float>();
            Vector3[] v = t.mesh.vertices;
            for (int i = 0; i < t.textInfo.characterCount; i++)
            {
                TMP_CharacterInfo ci = t.textInfo.characterInfo[i];
                if (!ci.isVisible)
                    continue;
                int at = ci.vertexIndex;
                w.Add((v[at + 3].x - v[at].x) / (ci.vertex_BR.position.x - ci.vertex_BL.position.x));
            }
            return w;
        }

        // an alpha chain: 0 → 0.5 → 1, each step 0.1 s per character, Interval 0.1 s, the second 0.1 s after
        // the first — each character's second step starts where its first ends
        TMP_Text AlphaChain(out FeedbackPlayer p, TMPCharacterOrder order = TMPCharacterOrder.Forward, int repeat = 0)
        {
            TMP_Text t = Text("ABCDE");
            TMPCharacterAlphaItem first = Alpha(t, 0f, 0.5f, 0.1f, 0f, order);
            first.m_Timing.m_RepeatCount = repeat;
            p = Player(first, Alpha(t, 0.5f, 1f, 0.1f, 0.1f, order));
            return t;
        }

        // ---- the alpha chain: a character not yet at the second step's turn plays the first; 0.6 s on every character is at
        // the last key, after a rebuild too

        [UnityTest]
        public IEnumerator TF102_AnAlphaChainHandsOverAtEachTurn()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = AlphaChain(out FeedbackPlayer p);
            yield return null;
            yield return Started(p);
            var fails = new List<string>();
            yield return At(p, 0.25f);
            ExpectAlphas(fails, "0.25 s", t, 1f, 0.75f, 0.25f, 0f, 0f);
            yield return At(p, 0.45f);
            ExpectAlphas(fails, "0.45 s", t, 1f, 1f, 1f, 0.75f, 0.25f);
            yield return Ended(p);
            ExpectAlphas(fails, "the end", t, 1f, 1f, 1f, 1f, 1f);
            t.SetText("ABCDE");
            t.ForceMeshUpdate();
            yield return null;
            ExpectAlphas(fails, "rebuilt", t, 1f, 1f, 1f, 1f, 1f);
            Assert.That(fails, Is.Empty);
        }

        // ---- a scale chain about each character's bottom right: 0.3 → 1.55 → 1

        [UnityTest]
        public IEnumerator TF103_AScaleChainAboutACorner()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("12345");
            FeedbackPlayer p = Player(Scale(t, 0.3f, 1.55f, 0.1f, 0f, BottomRight), Scale(t, 1.55f, 1f, 0.1f, 0.1f, BottomRight));
            yield return null;
            yield return Started(p);
            yield return At(p, 0.15f);
            var fails = new List<string>();
            float[] scales = { 1.275f, 0.925f, 0.3f, 0.3f, 0.3f };
            for (int i = 0; i < 5; i++)
                ExpectQuad(fails, "0.15 s", t, i, Step.Scale(scales[i], BottomRight));
            Assert.That(fails, Is.Empty);
        }

        // ---- Order Backward: the alpha chain from the right

        [UnityTest]
        public IEnumerator TF104_ABackwardChainFromTheRight()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = AlphaChain(out FeedbackPlayer p, TMPCharacterOrder.Backward);
            yield return null;
            yield return Started(p);
            var fails = new List<string>();
            yield return At(p, 0.25f);
            ExpectAlphas(fails, "0.25 s", t, 0f, 0f, 0.25f, 0.75f, 1f);
            yield return At(p, 0.45f);
            ExpectAlphas(fails, "0.45 s", t, 0.25f, 0.75f, 1f, 1f, 1f);
            Assert.That(fails, Is.Empty);
        }

        // ---- an exit 0.2 s over an entrance: a character whose exit turn has not come still plays its entrance — the last
        // one not entered yet waits at the entrance's start

        [UnityTest]
        public IEnumerator TF105_AnExitOverAnEntrance()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("ABCDE");
            FeedbackPlayer p = Player(Alpha(t, 0f, 1f, 0.1f, 0f), Alpha(t, 1f, 0f, 0.1f, 0.2f));
            yield return null;
            yield return Started(p);
            yield return At(p, 0.35f);
            var fails = new List<string>();
            ExpectAlphas(fails, "0.35 s", t, 0f, 0.5f, 1f, 0.5f, 0f);
            Assert.That(fails, Is.Empty);
        }

        // ---- what stays: a chain of no stagger (the later Tween on every character), one record of an Interval stagger
        // (before a character's turn, after the end, rebuilt), one record of a Share stagger, an Oscillate over one Tween, two
        // records the later of which reached every character — bit for bit the frames of the package before the handover

        // an IL2CPP player lays TMP's characters out to other float bits than the editor — its own table (macOS arm64)
#if ENABLE_IL2CPP && !UNITY_EDITOR
        static readonly Dictionary<string, ulong> s_Golden = new Dictionary<string, ulong>
        {
            ["no stagger · alpha · 0.15 s"] = 0x75251657F4BA6E7D,
            ["no stagger · alpha · 0.25 s"] = 0xA92C53711FBEBCFD,
            ["no stagger · scale about a corner · 0.15 s"] = 0xE8F489439AC96C2D,
            ["one Interval record · alpha · 0.15 s"] = 0x2C110C2FAD312DE1,
            ["one Interval record · alpha · the end"] = 0xA5884E62EF23FDA5,
            ["one Interval record · alpha · rebuilt"] = 0xA5884E62EF23FDA5,
            ["one Interval record · scale about a corner · 0.15 s"] = 0x1FF5D8AF13EEC699,
            ["one Share record · alpha · 0.4 s"] = 0x8E425B5F1963836D,
            ["an Oscillate over one Tween · alpha · 0.15 s"] = 0x478E60F23CD45EC5,
            ["an Oscillate over one Tween · offset · 0.15 s"] = 0xD00CBC3CE4E166B5,
            ["the later reached every character · alpha · 0.35 s"] = 0xB55DDA6BAF98DB3D,
            ["the later reached every character · scale about a corner and a turn · 0.35 s"] = 0xBB477E1715842E9F,
        };
#else
        static readonly Dictionary<string, ulong> s_Golden = new Dictionary<string, ulong>
        {
            ["no stagger · alpha · 0.15 s"] = 0x4A575BB8ADAE8A79,
            ["no stagger · alpha · 0.25 s"] = 0x11B58BC66A301B79,
            ["no stagger · scale about a corner · 0.15 s"] = 0xE23B5E78FC440D29,
            ["one Interval record · alpha · 0.15 s"] = 0x89DACF3B232CED8D,
            ["one Interval record · alpha · the end"] = 0x9BE363E5244B8B0D,
            ["one Interval record · alpha · rebuilt"] = 0x9BE363E5244B8B0D,
            ["one Interval record · scale about a corner · 0.15 s"] = 0x5DB45B9F5C479C49,
            ["one Share record · alpha · 0.4 s"] = 0xF5A0542AA3CBEE81,
            ["an Oscillate over one Tween · alpha · 0.15 s"] = 0x16947024B91784C5,
            ["an Oscillate over one Tween · offset · 0.15 s"] = 0x8A5467E56110D63D,
            ["the later reached every character · alpha · 0.35 s"] = 0x1C0F22BA357D5E79,
            ["the later reached every character · scale about a corner and a turn · 0.35 s"] = 0x5A6E849C10D2EDA1,
        };
#endif

        // the uploaded mesh's bits — every drawn character's four corners and colours in characterInfo's order
        static ulong Bits(TMP_Text t)
        {
            ulong h = 14695981039346656037UL;
            Vector3[] v = t.mesh.vertices;
            Color32[] c = t.mesh.colors32;
            for (int i = 0; i < t.textInfo.characterCount; i++)
            {
                TMP_CharacterInfo ci = t.textInfo.characterInfo[i];
                if (!ci.isVisible)
                    continue;
                for (int q = 0; q < 4; q++)
                {
                    Vector3 r = v[ci.vertexIndex + q];
                    Color32 k = c[ci.vertexIndex + q];
                    foreach (int x in new[] { BitConverter.SingleToInt32Bits(r.x), BitConverter.SingleToInt32Bits(r.y), BitConverter.SingleToInt32Bits(r.z), k.r | k.g << 8 | k.b << 16 | k.a << 24 })
                        for (int b = 0; b < 4; b++)
                        {
                            h ^= (byte)(x >> (8 * b));
                            h *= 1099511628211UL;
                        }
                }
            }
            return h;
        }

        static void ExpectBits(List<string> fails, string name, TMP_Text t)
        {
            ulong bits = Bits(t);
            Debug.Log($"GOLDEN TF106 {name} 0x{bits:X16}");
            if (!s_Golden.TryGetValue(name, out ulong golden))
                fails.Add($"{name}: no golden (0x{bits:X16})");
            else if (bits != golden)
                fails.Add($"{name}: 0x{bits:X16} against 0x{golden:X16}");
        }

        [UnityTest]
        public IEnumerator TF106_WhatStaysKeepsItsBits()
        {
            Time.captureDeltaTime = Dt;
            var fails = new List<string>();
            // a chain of no stagger, alpha and scale about a corner (the general path)
            {
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(SharedAlpha(t, FromTo(0f, 0.5f), 0.2f, 0f, 0f), SharedAlpha(t, FromTo(0.5f, 1f), 0.2f, 0.1f, 0f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.15f);
                ExpectBits(fails, "no stagger · alpha · 0.15 s", t);
                yield return At(p, 0.25f);
                ExpectBits(fails, "no stagger · alpha · 0.25 s", t);
            }
            {
                TMP_Text t = Text("12345");
                FeedbackPlayer p = Player(SharedScale(t, 0.3f, 1.55f, 0.2f, 0f, BottomRight, 0f), SharedScale(t, 1.55f, 1f, 0.2f, 0.1f, BottomRight, 0f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.15f);
                ExpectBits(fails, "no stagger · scale about a corner · 0.15 s", t);
            }
            // one record of an Interval stagger: before a character's turn, after the end, rebuilt
            {
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(Alpha(t, 0.2f, 0.8f, 0.1f, 0f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.15f);
                ExpectBits(fails, "one Interval record · alpha · 0.15 s", t);
                yield return Ended(p);
                ExpectBits(fails, "one Interval record · alpha · the end", t);
                t.SetText("ABCDE");
                t.ForceMeshUpdate();
                yield return null;
                ExpectBits(fails, "one Interval record · alpha · rebuilt", t);
            }
            {
                TMP_Text t = Text("12345");
                FeedbackPlayer p = Player(Scale(t, 0.3f, 1.55f, 0.1f, 0f, BottomLeft));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.15f);
                ExpectBits(fails, "one Interval record · scale about a corner · 0.15 s", t);
            }
            // one record of a Share stagger
            {
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(SharedAlpha(t, FromTo(0f, 1f), 1f, 0f, 0.5f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.4f);
                ExpectBits(fails, "one Share record · alpha · 0.4 s", t);
            }
            // an Oscillate over one Tween — on the alpha and on the offset
            {
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(Alpha(t, 0.2f, 0.8f, 0.1f, 0f), SharedAlpha(t, Wave(0.3f, 2f), 1f, 0f, 0.5f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.15f);
                ExpectBits(fails, "an Oscillate over one Tween · alpha · 0.15 s", t);
            }
            {
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(
                    Timed(new TMPCharacterOffsetItem { m_StaggerMode = TMPStaggerMode.Interval, m_Interval = 0.1f, m_Characters = 5 }, t, FromTo(0f, 0.5f), 0.1f, 0f),
                    Timed(new TMPCharacterOffsetItem { m_Stagger = 0.5f, m_Characters = 5 }, t, Wave(0.2f, 2f), 1f, 0f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.15f);
                ExpectBits(fails, "an Oscillate over one Tween · offset · 0.15 s", t);
            }
            // two records, the later of which reached every character (its Interval 0.05 s) — alpha, and scale about a corner
            // with a turn started between them
            {
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(Alpha(t, 0f, 0.5f, 0.3f, 0f), Alpha(t, 0.5f, 1f, 0.1f, 0.1f, interval: 0.05f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.35f);
                ExpectBits(fails, "the later reached every character · alpha · 0.35 s", t);
            }
            {
                TMP_Text t = Text("12345");
                FeedbackPlayer p = Player(Scale(t, 0.3f, 1.55f, 0.3f, 0f, BottomRight), Turn(t, 60f, 1f, 0.05f, BottomLeft),
                    Scale(t, 1.55f, 1f, 0.1f, 0.05f, BottomRight, 0.05f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.35f);
                ExpectBits(fails, "the later reached every character · scale about a corner and a turn · 0.35 s", t);
            }
            Assert.That(fails, Is.Empty);
        }

        // ---- Share staggers take turns too: a character whose window on the later Tween has not opened plays the earlier

        [UnityTest]
        public IEnumerator TF107_AShareStaggerTakesTurns()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("ABCDE");
            FeedbackPlayer p = Player(SharedAlpha(t, FromTo(0f, 1f), 1f, 0f, 0.5f), SharedAlpha(t, FromTo(1f, 0f), 1f, 0.5f, 0.5f));
            yield return null;
            yield return Started(p);
            yield return At(p, 0.8f);
            var fails = new List<string>();
            ExpectAlphas(fails, "0.8 s", t, 0.4f, 0.65f, 0.9f, 0.85f, 0.6f);
            Assert.That(fails, Is.Empty);
        }

        // ---- staggers mixed: a later Tween of no stagger reaches every character at once; a later Interval Tween leaves the
        // characters before its turn on the earlier one of no stagger

        [UnityTest]
        public IEnumerator TF108_MixedStaggers()
        {
            Time.captureDeltaTime = Dt;
            var fails = new List<string>();
            {
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(Alpha(t, 0f, 0.5f, 0.1f, 0f), SharedAlpha(t, FromTo(0.5f, 1f), 0.2f, 0.1f, 0f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.15f);
                ExpectAlphas(fails, "Interval, then none · 0.15 s", t, 0.625f, 0.625f, 0.625f, 0.625f, 0.625f);
            }
            {
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(SharedAlpha(t, FromTo(0f, 0.5f), 0.5f, 0f, 0f), Alpha(t, 0.5f, 1f, 0.1f, 0.1f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.25f);
                ExpectAlphas(fails, "none, then Interval · 0.25 s", t, 1f, 0.75f, 0.25f, 0.25f, 0.25f);
            }
            Assert.That(fails, Is.Empty);
        }

        // ---- each record its own places: a later Tween of Order Backward turns from the right; a later Tween counting
        // without the spaces turns by the counted characters while the earlier counts every one

        [UnityTest]
        public IEnumerator TF109_EachRecordItsOwnPlaces()
        {
            Time.captureDeltaTime = Dt;
            var fails = new List<string>();
            {
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(Alpha(t, 0f, 0.5f, 0.1f, 0f), Alpha(t, 0.5f, 1f, 0.1f, 0.1f, TMPCharacterOrder.Backward));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.25f);
                ExpectAlphas(fails, "forward, then backward · 0.25 s", t, 0.5f, 0.5f, 0.25f, 0.75f, 1f);
            }
            {
                TMP_Text t = Text("AB CDE");
                FeedbackPlayer p = Player(Alpha(t, 0f, 0.5f, 0.1f, 0f), Alpha(t, 0.5f, 1f, 0.1f, 0.1f, skip: true));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.35f);
                ExpectAlphas(fails, "every character, then the counted ones · 0.35 s", t, 1f, 1f, 0.75f, 0f, 0f);
            }
            Assert.That(fails, Is.Empty);
        }

        // ---- a character's scales and turns fold in the start order of the Tweens it follows: a scale chain about the bottom
        // right with a turn about the bottom left started between its two steps — the first scale then the turn on a character
        // still on the first step, the turn then the second scale on one on the second; a chain whose second step is about the
        // centre still scales a character on the first about its corner

        // the scale chain with a turn of 60° over 0.2 s started 0.05 s in, between the steps; the second step about pivot
        TMP_Text ScaleTurnChain(out FeedbackPlayer p, Vector2 pivot, bool turn = true)
        {
            TMP_Text t = Text("12345");
            p = turn
                ? Player(Scale(t, 0.3f, 1.55f, 0.1f, 0f, BottomRight), Turn(t, 60f, 0.2f, 0.05f, BottomLeft), Scale(t, 1.55f, 1f, 0.1f, 0.05f, pivot))
                : Player(Scale(t, 0.3f, 1.55f, 0.1f, 0f, BottomRight), Scale(t, 1.55f, 1f, 0.1f, 0.1f, pivot));
            return t;
        }

        // the chain at 0.15 s: the turn at 30° · the first on the second step at 1.275, the second on the first at 0.925, the
        // rest at the first step's start
        static void ExpectScaleTurn(List<string> fails, string when, TMP_Text t)
        {
            Step turned = Step.Turned(30f, BottomLeft);
            ExpectQuad(fails, when, t, 0, turned, Step.Scale(1.275f, BottomRight));
            ExpectQuad(fails, when, t, 1, Step.Scale(0.925f, BottomRight), turned);
            for (int i = 2; i < 5; i++)
                ExpectQuad(fails, when, t, i, Step.Scale(0.3f, BottomRight), turned);
        }

        [UnityTest]
        public IEnumerator TF110_TheFoldFollowsEachCharactersTween()
        {
            Time.captureDeltaTime = Dt;
            var fails = new List<string>();
            {
                TMP_Text t = ScaleTurnChain(out FeedbackPlayer p, BottomRight);
                yield return null;
                yield return Started(p);
                yield return At(p, 0.15f);
                ExpectScaleTurn(fails, "a turn between · 0.15 s", t);
            }
            {
                TMP_Text t = ScaleTurnChain(out FeedbackPlayer p, Centre, false);
                yield return null;
                yield return Started(p);
                yield return At(p, 0.15f);
                ExpectQuad(fails, "the second about the centre · 0.15 s", t, 0, Step.Scale(1.275f, Centre));
                ExpectQuad(fails, "the second about the centre · 0.15 s", t, 1, Step.Scale(0.925f, BottomRight));
                for (int i = 2; i < 5; i++)
                    ExpectQuad(fails, "the second about the centre · 0.15 s", t, i, Step.Scale(0.3f, BottomRight));
            }
            Assert.That(fails, Is.Empty);
        }

        // ---- a gap in a chain: after the first step ended, a character before both later steps' turns waits at the start of
        // the earlier of them — not at the first step's end

        [UnityTest]
        public IEnumerator TF111_NoTurnWaitsAtTheEarliestStart()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = Text("ABCDE");
            FeedbackPlayer p = Player(Alpha(t, 0f, 0.4f, 0.1f, 0f), Alpha(t, 0.6f, 0.8f, 0.1f, 0.6f), Alpha(t, 0.9f, 1f, 0.1f, 0.1f));
            yield return null;
            yield return Started(p);
            yield return At(p, 0.75f);
            var fails = new List<string>();
            ExpectAlphas(fails, "0.75 s", t, 0.95f, 0.7f, 0.6f, 0.6f, 0.6f);
            Assert.That(fails, Is.Empty);
        }

        // ---- a Hold in the middle of the chain keeps one value on every character — the first step's where it stopped

        [UnityTest]
        public IEnumerator TF112_AHoldInTheChainKeepsOneValue()
        {
            Time.captureDeltaTime = Dt;
            TMP_Text t = AlphaChain(out FeedbackPlayer p);
            yield return null;
            yield return Started(p);
            yield return At(p, 0.25f);
            p.Stop(StopMode.Hold);
            yield return null;
            var fails = new List<string>();
            void Bytes(string when)
            {
                Color32[] c = t.mesh.colors32;
                for (int i = 0; i < t.textInfo.characterCount; i++)
                {
                    TMP_CharacterInfo ci = t.textInfo.characterInfo[i];
                    if (ci.isVisible && c[ci.vertexIndex].a != 64)
                        fails.Add($"{when} · character {i}: {c[ci.vertexIndex].a} against 64");
                }
            }
            Bytes("held");
            t.SetText("ABCDE");
            t.ForceMeshUpdate();
            yield return null;
            Bytes("rebuilt");
            Assert.That(fails, Is.Empty);
        }

        // ---- the alpha chain and the scale chain with a turn played again on every frame, the texts rebuilt and changed:
        // the frames that write characters on different Tweens allocate nothing once warm (judged in a player and in the
        // 6000.3+ batch editor)

        [UnityTest]
        public IEnumerator TF113_FrameAllocation()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = Dt;
            TMP_Text alpha = Text("ABCDE"), scale = Text("12345");
            string[] texts = { "ABCDE", "AB", "ABCDEFG" };
            var players = new List<FeedbackPlayer>
            {
                Player(Alpha(alpha, 0f, 0.5f, 0.1f, 0f), Alpha(alpha, 0.5f, 1f, 0.1f, 0f)),
                Player(Scale(scale, 0.3f, 1.55f, 0.1f, 0f, BottomRight), Turn(scale, 60f, 0.2f, 0f, BottomLeft), Scale(scale, 1.55f, 1f, 0.1f, 0f, BottomRight)),
            };
            using ProfilerRecorder rec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            foreach (FeedbackPlayer p in players)
                p.EnsureRuntime();
            for (int f = 0; f < 30; f++)
            {
                alpha.text = scale.text = texts[f % 3];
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
                alpha.characterSpacing = scale.characterSpacing = (f & 1) == 0 ? 1f : 0f;
                yield return null;
                idle.Add(rec.LastValue);
            }
            idle.Sort();
            long baseline = idle[15];
            int idleAllocating = 0;
            foreach (long v in idle)
                if (v - baseline >= 64)
                    idleAllocating++;
            int allocating = 0, moved = 0, faded = 0;
            long over = 0;
            for (int f = 0; f < 120; f++)
            {
                if (f % 10 == 0)
                    alpha.text = scale.text = texts[(f / 10) % 3];
                else
                    alpha.characterSpacing = scale.characterSpacing = (f & 1) == 0 ? 1f : 0f;
                if (f % 20 == 0)
                    players[(f / 20) % players.Count].Play();
                yield return null;
                long d = rec.LastValue - baseline;
                if (f > 2 && d >= 64)
                {
                    allocating++;
                    over += d;
                }
                TMP_CharacterInfo c = scale.textInfo.characterInfo[1];
                if (scale.textInfo.meshInfo[0].vertices[c.vertexIndex] != c.vertex_BL.position)
                    moved++;
                TMP_CharacterInfo a = alpha.textInfo.characterInfo[1];
                byte b = alpha.textInfo.meshInfo[0].colors32[a.vertexIndex].a;
                if (b != 0 && b != 255)
                    faded++;
            }
            int positive = 0;
            for (int f = 0; f < 5; f++)
            {
                _ = new byte[8192];
                yield return null;
                if (rec.LastValue - baseline >= 4000)
                    positive++;
            }
            Debug.Log($"PROBE TF113 · baseline {baseline} · idle allocating frames {idleAllocating}/31 · allocating frames {allocating}/117 ({over} B) · positive {positive}/5 · moved {moved}/120 · faded {faded}/120");
            Assert.That(moved, Is.GreaterThan(30), "the scale chain moved the characters in the window — the positive");
            Assert.That(faded, Is.GreaterThan(10), "the alpha chain faded a character in the window — the positive");
            if (Application.isEditor && !Application.isBatchMode)
                Assert.Ignore("a non-batch editor's windows allocate in the frames the scene changes — judged in batch and in a player");
#if UNITY_6000_3_OR_NEWER || !UNITY_EDITOR
            Assert.That(positive, Is.GreaterThanOrEqualTo(4), "the positive control");
            Assert.That(allocating, Is.LessThanOrEqualTo(idleAllocating + 3), "the chains allocate nothing once warm");
#else
            Assert.Ignore("6000.0's editor loop allocates in FlushDirty in each frame the scene changed — the IL2CPP player judges the allocation");
#endif
        }

        // ---- two key chains: a squash and stretch (alpha 0 → 0.5 in 1 ms → 1 in 32 ms, Interval 1/30 s) — the fifth
        // character is still at 0 at 0.1 s; a punch pop of seven scale keys (Interval 0.1 s, 30 ms a step) — the fourth and
        // the fifth are at the first key at 0.1 s

        [UnityTest]
        public IEnumerator TF114_SquashStretchAndPunchPop()
        {
            Time.captureDeltaTime = Dt;
            var fails = new List<string>();
            {
                TMP_Text t = Text("ABCDE");
                FeedbackPlayer p = Player(Alpha(t, 0f, 0.5f, 0.001f, 0f, interval: 1f / 30f), Alpha(t, 0.5f, 1f, 0.032f, 0.001f, interval: 1f / 30f));
                yield return null;
                yield return Started(p);
                yield return At(p, 0.1f);
                List<float> a = Alphas(t);
                if (a.Count != 5 || Mathf.Abs(a[4]) > AlphaTolerance)
                    fails.Add($"squash and stretch · 0.1 s: the fifth {(a.Count == 5 ? a[4].ToString("F4") : "missing")} against 0 (row {Row(a)})");
            }
            {
                TMP_Text t = Text("12345");
                float[] keys = { 0.3f, 0.5f, 0.9f, 1.45f, 1.55f, 1.3f, 1.2f };
                var items = new TargetItem[keys.Length - 1];
                for (int k = 0; k < items.Length; k++)
                    items[k] = Scale(t, keys[k], keys[k + 1], 0.03f, k == 0 ? 0f : 0.03f, Centre);
                FeedbackPlayer p = Player(items);
                yield return null;
                yield return Started(p);
                yield return At(p, 0.1f);
                List<float> w = Widths(t);
                for (int i = 3; i < 5; i++)
                    if (w.Count != 5 || Mathf.Abs(w[i] - 0.3f) > 1e-4f)
                        fails.Add($"punch pop · 0.1 s · character {i}: {(w.Count == 5 ? w[i].ToString("F4") : "missing")} against 0.3 (row {Row(w)})");
            }
            Assert.That(fails, Is.Empty);
        }

        // ---- seeking back: a Tween begun again by a seek back over its end keeps the start order it had in the play — the
        // alpha chain seeked back and forth shows a fresh play's frames, the scale chain with a turn seeked back over both
        // ends folds as a fresh play does; an item's next repeat is a new start, later than the second step

        [UnityTest]
        public IEnumerator TF115_SeekingBackKeepsTheStartOrder()
        {
            Time.captureDeltaTime = Dt;
            var fails = new List<string>();
            {
                TMP_Text t = AlphaChain(out FeedbackPlayer p);
                yield return null;
                yield return Started(p);
                yield return At(p, 0.59f);
                ExpectAlphas(fails, "0.59 s", t, 1f, 1f, 1f, 1f, 0.95f);
                yield return At(p, 0.25f);
                ExpectAlphas(fails, "back to 0.25 s", t, 1f, 0.75f, 0.25f, 0f, 0f);
                yield return At(p, 0.45f);
                ExpectAlphas(fails, "on to 0.45 s", t, 1f, 1f, 1f, 0.75f, 0.25f);
                yield return At(p, 0.05f);
                ExpectAlphas(fails, "back to 0.05 s", t, 0.25f, 0f, 0f, 0f, 0f);
                yield return At(p, 0.25f);
                ExpectAlphas(fails, "on to 0.25 s", t, 1f, 0.75f, 0.25f, 0f, 0f);
            }
            {
                TMP_Text t = ScaleTurnChain(out FeedbackPlayer p, BottomRight);
                yield return null;
                yield return Started(p);
                yield return At(p, 0.55f);
                yield return At(p, 0.15f);
                ExpectScaleTurn(fails, "a turn between · back from 0.55 s to 0.15 s", t);
            }
            {
                TMP_Text t = AlphaChain(out FeedbackPlayer p, repeat: 1);
                yield return null;
                yield return Started(p);
                yield return At(p, 0.55f);
                ExpectAlphas(fails, "the first step repeated · 0.55 s", t, 0.25f, 1f, 1f, 1f, 0.75f);
            }
            Assert.That(fails, Is.Empty);
        }
    }
}
