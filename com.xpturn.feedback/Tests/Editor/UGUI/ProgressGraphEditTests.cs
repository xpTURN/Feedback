using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using xpTURN.Feedback.Editor;
using Object = UnityEngine.Object;

namespace xpTURN.Feedback.Tests.Editor
{
    // the Graph Preview of the progress slots on a TMP text and an Image — a Count To's, a Reveal's, an Image Sprite Sheet's:
    // the line is the progress 0 ~ 1 itself, a Count To's Update Interval steps it, and a followed play's frames keep to it
    public sealed class ProgressGraphEditTests
    {
        const float Dt = 1f / 120f;
        readonly List<Object> m_Made = new List<Object>();
        readonly List<FeedbackScheduler> m_Schedulers = new List<FeedbackScheduler>();
        readonly List<View> m_Views = new List<View>();

        [SetUp]
        public void SetUp()
        {
            PlayerRuntime.ResetSession();
            PlayModeEdits.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (View v in m_Views)
                RecordWatch.Remove(v);
            m_Views.Clear();
            foreach (Object o in m_Made)
                if (o is GameObject go && go != null && go.TryGetComponent(out FeedbackPlayer p))
                    p.ReleaseRuntime();
            foreach (Object o in m_Made)
                if (o != null)
                    Object.DestroyImmediate(o);
            m_Made.Clear();
            foreach (FeedbackScheduler s in m_Schedulers)
                if (!s.IsShutdown)
                    s.Shutdown();
            m_Schedulers.Clear();
            PlayModeEdits.Clear();
        }

        // a slot graph's stand-in: the series the Graph Preview keeps, fed by the watch
        sealed class View : IRecordView
        {
            internal FeedbackPlayer P;
            internal SlotGraphModel Slot;
            internal readonly RecordSeries Series = new RecordSeries();
            internal RecordFollow Follow;

            public FeedbackPlayer Player => P;

            public Object Owner => P;

            public void Began(RecordFollow follow)
            {
                Follow = follow;
                Series.Clear();
            }

            public void Framed(RecordFollow follow)
            {
                if (Slot != null)
                    Series.Slot(Slot, follow);
            }

            internal RecordRing Ring => Series.Ring;

            internal int ComparedCount => Enumerable.Range(0, Ring.Count).Count(i => Ring.Compared(i, out _));
        }

        static TargetRef Self => new TargetRef { m_Mode = TargetRefMode.Self, m_Path = "", m_Anchor = "" };

        static TweenMotion Linear()
        {
            TweenParams tp = TweenParams.Default;
            tp.m_To = new Vector4(1f, 0f, 0f, 0f);
            tp.m_Ease = Ease.Of(EaseType.Linear);
            return new TweenMotion { m_Params = tp };
        }

        static T Timed<T>(T item, float duration) where T : EffectItem
        {
            item.m_Timing.m_Duration = duration;
            return item;
        }

        GameObject Canvas()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform));
            m_Made.Add(canvas);
            canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            return canvas;
        }

        TextMeshProUGUI Text(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(Canvas().transform, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(400f, 80f);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = "Score 12";
            return t;
        }

        Image Sheet(string name, out List<Sprite> frames)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(Canvas().transform, false);
            var image = go.AddComponent<Image>();
            frames = new List<Sprite>();
            for (int i = 0; i < 4; i++)
            {
                var t = new Texture2D(4, 4);
                m_Made.Add(t);
                Sprite s = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                m_Made.Add(s);
                frames.Add(s);
            }
            image.sprite = frames[0];
            return image;
        }

        static FeedbackPlayer Player(Component on, FeedbackItem item)
        {
            var p = on.gameObject.AddComponent<FeedbackPlayer>();
            p.m_Items.Add(item);
            return p;
        }

        // the Graph Preview's line on the strip's axis: span seconds at 1/120 a tick
        static SlotGraphModel Model(FeedbackPlayer p, double span, RecordFollow follow = null)
            => SlotGraphModel.Build(p, p.m_Items, p, new GraphInputs(1f, 1u, false, false, false), span, (int)Math.Round(span / Dt) / SlotGraphModel.PerColumn, null, null,
                SettingsValues.Load(ContextKind.Test), follow);

        static float[] Line(SlotGraphModel m) => Enumerable.Range(0, m.TickCount).Select(n => m.Ticks[n * 4]).ToArray();

        static void RequireTmp()
        {
            if (TMP_Settings.instance == null || TMP_Settings.defaultFontAsset == null)
                Assert.Ignore("TMP Essential Resources are not in the project");
        }

        // ---- a Count To's, a Reveal's and an Image Sprite Sheet's line: each tick's progress, 0 ~ 1, the progress form's words

        [Test]
        public void SG24_TextAndImageProgress()
        {
            RequireTmp();
            TextMeshProUGUI count = Text("Count");
            TextMeshProUGUI reveal = Text("Reveal");
            Image image = Sheet("Sheet", out List<Sprite> frames);
            var players = new (string Name, FeedbackPlayer Player)[]
            {
                ("Count To", Player(count, Timed(new TMPCountToItem { m_Target = Self, m_From = 0, m_To = 100, m_Format = "{0:0}", m_Motion = Linear() }, 0.5f))),
                ("Reveal", Player(reveal, Timed(new TMPRevealItem { m_Target = Self, m_Unit = TMPRevealUnit.Character, m_Motion = Linear() }, 0.5f))),
                ("Image Sprite Sheet", Player(image, Timed(new ImageSpriteSheetItem { m_Target = Self, m_Frames = frames, m_Motion = Linear() }, 0.5f))),
            };
            foreach (var (name, p) in players)
            {
                SlotGraphModel m = Model(p, 0.6);
                Assert.That(m.Refused, Is.Null, name);
                Assert.That(m.Progress, Is.True, name + " — a progress slot");
                float[] line = Line(m);
                float worst = 0f;
                for (int n = 0; n < line.Length; n++)
                    worst = Math.Max(worst, Math.Abs(line[n] - Math.Min(1f, (n + 1) * Dt / 0.5f)));
                Assert.That(worst, Is.LessThan(1e-4f), name + " — each tick's progress · first " + line[0] + " · last " + line[line.Length - 1]);
                Assert.That(line[line.Length - 1], Is.EqualTo(1f), name + " — the end");
                Assert.That(line.Distinct().Count(), Is.GreaterThan(50), name + " — every frame");
                Assert.That(SlotGraphField.FormText(m), Is.EqualTo(SlotGraphField.ProgressText), name);
            }
        }

        // ---- a Count To with an Update Interval of 0.25 over 1 s: the line holds each quarter — five values, rising, the end
        // To — and a followed play's frames keep to it

        [Test]
        public void SG25_CountToStepsInTheGraphPreview()
        {
            RequireTmp();
            TextMeshProUGUI text = Text("Count");
            var item = Timed(new TMPCountToItem { m_Target = Self, m_From = 0, m_To = 100, m_Format = "{0:0}", m_UpdateInterval = 0.25f, m_Motion = Linear() }, 1f);
            FeedbackPlayer p = Player(text, item);

            float[] line = Line(Model(p, 1.2));
            Assert.That(line.All(x => Math.Abs(x * 4f - Mathf.Round(x * 4f)) < 1e-5f), Is.True, "quarters only — " + string.Join(" ", line.Distinct()));
            Assert.That(line.Select(x => Mathf.Round(x * 4f)).Distinct().Count(), Is.EqualTo(5), "0 · 0.25 · 0.5 · 0.75 · 1");
            for (int n = 1; n < line.Length; n++)
                Assert.That(line[n], Is.GreaterThanOrEqualTo(line[n - 1]), "rising at " + n);
            Assert.That(line[line.Length - 1], Is.EqualTo(1f), "the end");

            var s = new FeedbackScheduler(ContextKind.Test);
            m_Schedulers.Add(s);
            s.Context.UseSettings(SettingsValues.Load(ContextKind.Test));
            p.Bind(s);
            p.EnsureRuntime();
            var v = new View { P = p };
            RecordWatch.Add(v);
            m_Views.Add(v);
            p.Play(PlayArgs.Default.WithSeed(9u));
            v.Slot = Model(p, 1.2, v.Follow);
            for (int n = 0; n < 150; n++)
            {
                s.RunRevert();
                s.RunUpdate(new FrameTime(Dt, Dt));
                s.RunLateApply();
            }
            Assert.That(v.Ring.Count, Is.GreaterThan(100));
            for (int i = 0; i < v.Ring.Count; i++)
            {
                float x = v.Ring.Value(i).x;
                Assert.That(Math.Abs(x * 4f - Mathf.Round(x * 4f)), Is.LessThan(1e-5f), "frame " + i + " — " + x);
            }
            Assert.That(v.ComparedCount, Is.GreaterThan(50));
            Assert.That(v.Ring.Differs, Is.False, "the record against its line");
        }
    }
}
