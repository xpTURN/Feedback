using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests
{
    // Transform/Position on a RectTransform under a canvas, in real frames: the canvas update (after LateApply) rewrites a
    // stretched rect's localPosition in other bits and a layout may resize the parent there. A play ends with the rect at its
    // anchored position, the frames of a play add nothing to it, and another's write during a play is the new base
    public sealed class RectPositionPlayTests
    {
        public enum Anchors
        {
            Stretch,
            Corner,
            OffPivotCentre,
            Centre,
        }

        readonly List<FeedbackPlayer> m_Players = new List<FeedbackPlayer>();
        readonly List<Object> m_Made = new List<Object>();
        Canvas.WillRenderCanvases m_Hook;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (m_Hook != null)
                Canvas.willRenderCanvases -= m_Hook;
            m_Hook = null;
            foreach (FeedbackPlayer p in m_Players)
            {
                if (p != null)
                    p.Stop(StopMode.Revert);
            }
            foreach (Object o in m_Made)
            {
                if (o != null)
                    Object.Destroy(o);
            }
            m_Players.Clear();
            m_Made.Clear();
            yield return null;
            Time.captureDeltaTime = 0f;
        }

        // a canvas · a panel of an odd size off the centre (or the canvas itself) · the rect with an odd pivot
        RectTransform Rect(Anchors anchors, bool canvasParent = false, bool scaler = false)
        {
            var cgo = new GameObject("Canvas", typeof(RectTransform));
            m_Made.Add(cgo);
            cgo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            if (scaler)
            {
                var s = cgo.AddComponent<CanvasScaler>();
                s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                s.referenceResolution = new Vector2(1080f, 1920f);
                s.matchWidthOrHeight = 0.5f;
            }
            Transform parent = cgo.transform;
            if (!canvasParent)
            {
                var panel = new GameObject("Panel", typeof(RectTransform));
                panel.transform.SetParent(cgo.transform, false);
                var pr = (RectTransform)panel.transform;
                pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
                pr.sizeDelta = new Vector2(331.7f, 217.3f);
                pr.anchoredPosition = new Vector2(-123.45f, 67.89f);
                if (anchors == Anchors.OffPivotCentre)
                    pr.pivot = new Vector2(0.23f, 0.71f);
                parent = panel.transform;
            }
            var go = new GameObject("Rect", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.pivot = new Vector2(0.37f, 0.61f);
            switch (anchors)
            {
                case Anchors.Stretch:
                    r.anchorMin = Vector2.zero;
                    r.anchorMax = Vector2.one;
                    r.offsetMin = new Vector2(13.3f, 7.1f);
                    r.offsetMax = new Vector2(-11.7f, -5.3f);
                    break;
                case Anchors.Corner:
                    r.anchorMin = r.anchorMax = Vector2.zero;
                    r.sizeDelta = new Vector2(201.3f, 33.7f);
                    r.anchoredPosition = new Vector2(37.3f, 21.9f);
                    break;
                default:
                    r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                    r.sizeDelta = new Vector2(201.3f, 33.7f);
                    r.anchoredPosition = new Vector2(11.1f, -7.7f);
                    break;
            }
            return r;
        }

        FeedbackPlayer Player(Transform target, FeedbackMotion motion, float duration, PositionSpace space)
        {
            var item = new PositionItem { m_Space = space };
            item.m_Target = new TargetRef { m_Mode = TargetRefMode.Direct, m_Object = target, m_Path = "", m_Anchor = "" };
            item.m_Motion = motion;
            item.m_Timing.m_Duration = duration;
            var p = target.gameObject.AddComponent<FeedbackPlayer>();
            p.m_Items.Add(item);
            m_Players.Add(p);
            return p;
        }

        static OscillateMotion Wave()
        {
            OscillateParams p = OscillateParams.Default;
            p.m_Amplitude = new Vector4(7.3f, 5.1f, 0f, 0f);
            p.m_Frequency = 9.7f;
            return new OscillateMotion { m_Params = p };
        }

        static ShakeMotion Shake()
        {
            ShakeParams p = ShakeParams.Default;
            p.m_Amplitude = new Vector4(7.3f, 5.1f, 0f, 0f);
            p.m_Frequency = 13f;
            return new ShakeMotion { m_Params = p };
        }

        static bool Bits(Vector3 a, Vector3 b)
            => BitConverter.SingleToInt32Bits(a.x) == BitConverter.SingleToInt32Bits(b.x)
               && BitConverter.SingleToInt32Bits(a.y) == BitConverter.SingleToInt32Bits(b.y)
               && BitConverter.SingleToInt32Bits(a.z) == BitConverter.SingleToInt32Bits(b.z);

        static string G(Vector3 v) => v.x.ToString("G9") + ", " + v.y.ToString("G9") + ", " + v.z.ToString("G9");

        static IEnumerator ToEnd(FeedbackPlayer p)
        {
            int guard = 0;
            do
            {
                yield return null;
            } while (p.IsPlaying && ++guard < 600);
            Assert.That(p.IsPlaying, Is.False, "the play ends");
            yield return null;
        }

        // ---- a stretched rect: five plays leave its anchored position as it was, bit for bit

        [UnityTest]
        public IEnumerator TF01_StretchedRectKeepsItsPlace([Values(false, true)] bool canvasParent, [Values(false, true)] bool scaler, [Values(0, 1)] int motion)
        {
            Time.captureDeltaTime = 1f / 60f;
            RectTransform r = Rect(Anchors.Stretch, canvasParent, scaler);
            yield return null;
            yield return null;
            Vector3 a0 = r.anchoredPosition3D;
            FeedbackPlayer p = Player(r, motion == 0 ? Wave() : Shake(), 0.5f, PositionSpace.Local);
            for (int run = 0; run < 5; run++)
            {
                p.Play();
                yield return ToEnd(p);
                Assert.That(Bits(r.anchoredPosition3D, a0), $"after play {run + 1}: {G(r.anchoredPosition3D)} — was {G(a0)}");
            }
        }

        // ---- the parent resized during a play — in Update, or by a layout in the canvas update after the write: the base
        // is the anchored position in every frame's Update (the revert put it back) and at the end

        [UnityTest]
        public IEnumerator TF01b_ParentResizedWhileShaking([Values(false, true)] bool inCanvasUpdate)
        {
            Time.captureDeltaTime = 1f / 60f;
            RectTransform r = Rect(Anchors.Stretch);
            var panel = (RectTransform)r.parent;
            yield return null;
            yield return null;
            Vector3 a0 = r.anchoredPosition3D;
            FeedbackPlayer p = Player(r, Wave(), 1f, PositionSpace.Local);
            int frame = 0;
            bool resized = false;
            if (inCanvasUpdate)
            {
                m_Hook = () =>
                {
                    if (frame != 20 || resized)
                        return;
                    panel.sizeDelta = new Vector2(401.3f, 251.9f);
                    resized = true;
                };
                Canvas.willRenderCanvases += m_Hook;
            }
            p.Play();
            int moved = 0;
            while (p.IsPlaying && frame < 600)
            {
                yield return null;
                frame++;
                if (!Bits(r.anchoredPosition3D, a0))
                    moved++;
                if (!inCanvasUpdate && frame == 20)
                {
                    panel.sizeDelta = new Vector2(401.3f, 251.9f);
                    resized = true;
                }
            }
            yield return null;
            Assert.That(resized, "the parent was resized");
            Assert.That(moved, Is.EqualTo(0), "frames whose Update saw a base other than the anchored position");
            Assert.That(Bits(r.anchoredPosition3D, a0), $"at the end: {G(r.anchoredPosition3D)} — was {G(a0)}");
        }

        // ---- the control: a centred rect and a plain Transform end where they were (they did before)

        [UnityTest]
        public IEnumerator TF02_CentredRectAndTransformKeepTheirPlace([Values(false, true)] bool plain, [Values(0, 1)] int motion)
        {
            Time.captureDeltaTime = 1f / 60f;
            Transform t;
            if (plain)
            {
                var root = new GameObject("Root");
                m_Made.Add(root);
                root.transform.position = new Vector3(-12.3f, 4.56f, 7.8f);
                var go = new GameObject("Plain");
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(1.11f, -2.22f, 3.33f);
                t = go.transform;
            }
            else
                t = Rect(Anchors.Centre);
            yield return null;
            yield return null;
            Vector3 l0 = t.localPosition;
            Vector3 a0 = t is RectTransform rt ? rt.anchoredPosition3D : l0;
            FeedbackPlayer p = Player(t, motion == 0 ? Wave() : Shake(), 0.5f, PositionSpace.Local);
            for (int run = 0; run < 5; run++)
            {
                p.Play();
                yield return ToEnd(p);
                Assert.That(Bits(t.localPosition, l0), $"localPosition after play {run + 1}: {G(t.localPosition)} — was {G(l0)}");
                if (t is RectTransform r)
                    Assert.That(Bits(r.anchoredPosition3D, a0), $"anchoredPosition after play {run + 1}");
            }
        }

        // ---- other anchors end exactly where they were

        [UnityTest]
        public IEnumerator TF02b_OtherAnchorsEndExactly([Values(Anchors.Corner, Anchors.OffPivotCentre)] Anchors anchors)
        {
            Time.captureDeltaTime = 1f / 60f;
            RectTransform r = Rect(anchors);
            yield return null;
            yield return null;
            Vector3 a0 = r.anchoredPosition3D;
            FeedbackPlayer p = Player(r, Wave(), 0.5f, PositionSpace.Local);
            for (int run = 0; run < 5; run++)
            {
                p.Play();
                yield return ToEnd(p);
                Assert.That(Bits(r.anchoredPosition3D, a0), $"after play {run + 1}: {G(r.anchoredPosition3D)} — was {G(a0)}");
            }
        }

        // ---- the spaces: a stretched rect and a centred twin under the same panel move alike, frame by frame, read in the
        // canvas update (after the write)

        [UnityTest]
        public IEnumerator TF02b_SpacesMoveAStretchedRectLikeACentredOne([Values(PositionSpace.World, PositionSpace.Local, PositionSpace.Anchored)] PositionSpace space)
        {
            Time.captureDeltaTime = 1f / 60f;
            RectTransform r = Rect(Anchors.Stretch);
            var twinGo = new GameObject("Twin", typeof(RectTransform));
            twinGo.transform.SetParent(r.parent, false);
            var twin = (RectTransform)twinGo.transform;
            twin.anchorMin = twin.anchorMax = new Vector2(0.5f, 0.5f);
            twin.sizeDelta = new Vector2(50f, 50f);
            yield return null;
            yield return null;
            Vector3 r0 = r.position, t0 = twin.position;
            FeedbackPlayer a = Player(r, Wave(), 1f, space);
            FeedbackPlayer b = Player(twin, Wave(), 1f, space);
            int frames = 0, apart = 0;
            float worst = 0f;
            bool live = false;
            m_Hook = () =>
            {
                if (!live)
                    return;
                frames++;
                float d = ((r.position - r0) - (twin.position - t0)).magnitude;
                worst = Mathf.Max(worst, d);
                if (d > 1e-3f)
                    apart++;
            };
            Canvas.willRenderCanvases += m_Hook;
            a.Play();
            b.Play();
            live = true;
            int guard = 0;
            while ((a.IsPlaying || b.IsPlaying) && ++guard < 600)
                yield return null;
            live = false;
            yield return null;
            Assert.That(frames, Is.GreaterThan(30), "frames sampled");
            Assert.That(apart, Is.EqualTo(0), $"frames the two moved apart (worst {worst:G6})");
        }

        // ---- the game's own anchored write during a play is the new base — the play ends there

        [UnityTest]
        public IEnumerator TF02b_AnotherAnchoredWriteIsTheNewBase()
        {
            Time.captureDeltaTime = 1f / 60f;
            RectTransform r = Rect(Anchors.Stretch);
            yield return null;
            yield return null;
            FeedbackPlayer p = Player(r, Wave(), 1f, PositionSpace.Local);
            p.Play();
            Vector3 moved = Vector3.zero;
            int frame = 0;
            while (p.IsPlaying && frame < 600)
            {
                yield return null;
                frame++;
                if (frame == 30)
                {
                    moved = r.anchoredPosition3D + new Vector3(50f, 0f, 0f);
                    r.anchoredPosition3D = moved;
                }
            }
            yield return null;
            Assert.That(frame, Is.GreaterThan(30), "the play ran past the write");
            Assert.That(Bits(r.anchoredPosition3D, moved), $"at the end: {G(r.anchoredPosition3D)} — written {G(moved)}");
        }
    }
}
