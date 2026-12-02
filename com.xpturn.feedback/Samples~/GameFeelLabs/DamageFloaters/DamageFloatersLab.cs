using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using xpTURN.Feedback;
using xpTURN.Feedback.Samples;

namespace xpTURN.Feedback.Samples.GameFeelLabs
{
    // S17 Damage Floaters: one dummy, nine ways to show its damage. A style is a floater prefab whose root player holds the whole
    // show as items on the floater's children (badge, number, judgment word, icon, direction players); this script places a
    // floater from the style's ring, writes its number and word and plays it. The hit's kind travels as the play's intensity
    // (miss 0.2 · guard 0.25 · normal 0.4 · weak 0.55 · critical 0.8 · big 1) and an item takes or skips a kind by its
    // intensity range; the damage travels as the play's value for Count To. A ring hands out its oldest floater, restored to
    // its state before it played. The numbers use image fonts: static TMP font assets whose glyphs are colored pictures, drawn
    // with the TextMeshPro/Sprite shader. Multi-Hit Stack holds a ring per font and moves to the next font each burst — a font
    // is never swapped on a text that plays. Rolling Meter rolls its HP text here: a Count To counts from its own From, not
    // from the number shown
    public sealed class DamageFloatersLab : MonoBehaviour
    {
        public enum Kind { Miss, Guard, Normal, Weak, Critical, Big }

        public const int StickerBadge = 0, BounceArc = 1, JudgmentBanner = 2, CountUpShow = 3, MultiHitStack = 4, ElementScatter = 5,
            ScalePunch = 6, RollingMeter = 7, FullCombo = 8, StyleCount = 9;
        public const int SkinCount = 7, SkinRing = 10, BurstHits = 5, MaxHp = 9999;
        public const float BurstGap = 0.07f, StackStep = 50f, AutoGap = 0.35f, RollSeconds = 1.2f, RefillDelay = 1f, MeterAbove = 330f;
        static readonly float[] s_Intensity = { 0.2f, 0.25f, 0.4f, 0.55f, 0.8f, 1f };
        static readonly float[] s_DamageScale = { 0f, 0.3f, 1f, 1.5f, 2.2f, 0f };
        static readonly int[] s_Ring = { 12, 12, 12, 12, 0, 24, 12, 12, 12 };
        // 0: the number says MISS · 1: the judgment word says every kind but a normal hit · 2: the word marks a critical
        static readonly int[] s_WordMode = { 0, 0, 1, 0, 0, 2, 0, 0, 1 };
        static readonly string[] s_Words = { "MISS", "GUARD", "", "WEAK", "CRITICAL!", "CRITICAL!" };
        static readonly Color[] s_WordColors =
        {
            new Color(0.78f, 0.8f, 0.86f), new Color(0.62f, 0.86f, 1f), Color.white, new Color(1f, 0.64f, 0.28f),
            new Color(1f, 0.9f, 0.32f), new Color(1f, 0.52f, 0.34f),
        };
        // physical · fire · ice · lightning · poison — multiplied into a white image font
        static readonly Color[] s_Elements =
        {
            Color.white, new Color(1f, 0.55f, 0.2f), new Color(0.55f, 0.85f, 1f), new Color(1f, 0.93f, 0.3f), new Color(0.62f, 1f, 0.35f),
        };
        static readonly Kind[] s_FiveHits = { Kind.Normal, Kind.Weak, Kind.Normal, Kind.Critical, Kind.Normal };
        static readonly Kind[] s_AutoKinds =
        {
            Kind.Normal, Kind.Normal, Kind.Normal, Kind.Normal, Kind.Weak, Kind.Weak, Kind.Critical, Kind.Critical, Kind.Guard, Kind.Miss, Kind.Big,
        };
        static readonly string[] s_Names =
        {
            "Sticker Badge", "Bounce Arc", "Judgment Banner", "Count-Up Show", "Multi-Hit Stack", "Element Scatter", "Scale Punch",
            "Rolling Meter", "Full Combo",
        };
        static readonly string[] s_Technique =
        {
            "A shape behind the number", "An elastic arc", "A judgment word", "A count-up show", "Many hits at once", "Element colors, thrown",
            "A scale punch", "A number as a mechanic", "Every step in one hit",
        };
        static readonly string[] s_See =
        {
            "The badge pops in and swings, then the digits pop one by one. The kind picks the badge: a starburst for a critical, an explosion for a big hit, a speech bubble for a miss, and its color.",
            "One of four direction players is picked at random, and the number hops away in three bounces, squashing as it lands. Only a critical or a big hit adds the spinning badge.",
            "The word comes first and bigger: it shrinks in from 2.4, its letters gather and wobble, and a critical shakes it. The number follows below, smaller. A normal hit has no word.",
            "A big hit counts up from 0 to the damage: the shake and the wobble grow as it climbs, a tick plays faster and higher, and the total lands with a punch. Other hits just show the number.",
            "Five hits stack one line apart, the first on top, and each burst takes the next of the seven image fonts. Each font has its own ring of floaters, so no text changes its font while it plays.",
            "One of six directions is picked at random and the number flies out and drops. The element's color is the text's color, multiplied into the white font; a critical adds a small tag.",
            "The number lands from 2.2 times its size and rings: a critical rings harder than a normal hit. An icon tells the kind: a diamond for a critical, a cracked shield for weak, a shield for guard.",
            "The damage counts up from 0 while the HP bar drops and its delayed bar follows. The HP number rolls down to the new value; at 0 the dummy fills up again a second later.",
            "Entrance, travel, emphasis, a count-up for a big hit, and the exit: the badge and a scale punch, a bounce, the judgment word, the count and a shrink as it fades.",
        };
        static readonly string[] s_Items =
        {
            "UI/Image Sprite and UI/Color by intensity range · Transform/Scale Tween From · Transform/Rotation Punch · TMP/Character Scale (Interval) · Transform/Position Tween By · UI/Canvas Group Alpha",
            "Flow/Random Player · Transform/Position Tween By and Bounce · Transform/Squash & Stretch Punch at each landing · UI/Alpha by intensity range",
            "Transform/Scale Tween From · TMP/Character Spread Tween From · TMP/Character Rotation Wiggle · Transform/Position Shake by intensity range · TMP/Character Scale (Interval)",
            "TMP/Count To with To Source Play Value · Transform/Position Shake with Fade In · TMP/Character Offset Wiggle · Audio/Source Control repeated · Audio/Pitch Tween · Audio/Play Clip · Transform/Scale Punch",
            "TMP/Character Scale (Interval) · Transform/Scale Punch · Transform/Position Tween By · UI/Canvas Group Alpha — one prefab, a ring per font",
            "Flow/Random Player · Transform/Position Tween By out on the direction player and down on the floater · TMP/Character Color Tween From · Transform/Scale Tween From by intensity range",
            "Transform/Scale Tween From and Punch · UI/Image Sprite and UI/Alpha by intensity range · Transform/Rotation Punch",
            "TMP/Count To with To Source Play Value · ProgressBar with a delayed decrease · Transform/Position Shake on the meter",
            "UI/Image Sprite and UI/Alpha by intensity range · Transform/Scale Tween From · Flow/Random Player · TMP/Character Spread · TMP/Count To · Audio/Source Control · UI/Canvas Group Alpha",
        };
        const string AutoOn = "V — auto: on", AutoOff = "V — auto: off";
        // a test fixes a kind's damage here (the kind's index → damage)
        internal static System.Func<int, int> s_DamageOf;

        sealed class Floater
        {
            public RectTransform Root;
            public FeedbackPlayer Player;
            public FeedbackPlayer[] Players;
            public TMP_Text Number;
            public TMP_Text Judgment;

            public void Restore()
            {
                for (int i = 0; i < Players.Length; i++)
                    Players[i].Restore();
            }
        }

        [SerializeField] GameObject[] m_Styles = new GameObject[StyleCount];
        [SerializeField] TMP_FontAsset[] m_Skins = new TMP_FontAsset[SkinCount];
        [SerializeField] GameObject m_MeterPrefab;
        [SerializeField] FeedbackPlayer m_DummyHit;
        [SerializeField] Transform m_Chest;
        [SerializeField] Camera m_Camera;
        [SerializeField] float m_Jitter = 40f;

        [System.NonSerialized] InputAction[] m_Actions;
        [System.NonSerialized] InputAction[] m_Options;
        Floater[][] m_Rings;
        Floater[][] m_SkinRings;
        int[] m_Next;
        int[] m_SkinNext;
        int m_Made;
        int m_Style;
        int m_Skin;
        bool m_Auto;
        float m_NextAuto;
        uint m_Seed;
        GameObject m_Root;
        Canvas m_Canvas;
        RectTransform m_Layer;
        GameObject m_Notice;
        Text[] m_List;
        Text m_Title, m_Technique, m_See, m_ItemsLine, m_AutoLine;
        readonly char[] m_Chars = new char[24];
        // the hits waiting for their turn: a burst's later hits and C's five
        readonly Kind[] m_QueueKind = new Kind[32];
        readonly float[] m_QueueAt = new float[32];
        readonly Vector2[] m_QueuePoint = new Vector2[32];
        readonly int[] m_QueueStack = new int[32];
        readonly int[] m_QueueSkin = new int[32];
        int m_Queued;
        // Rolling Meter
        GameObject m_Meter;
        ProgressBar m_Bar;
        TMP_Text m_HpText;
        FeedbackPlayer m_MeterHit;
        int m_Hp = MaxHp;
        float m_RollFrom = MaxHp, m_RollTo = MaxHp, m_RollTime = RollSeconds;
        int m_HpShown = -1;
        float m_RefillIn = -1f;

        public int Style => m_Style;
        public bool Auto { get => m_Auto; set => SetAuto(value); }
        public int Made => m_Made;
        public int Hp => m_Hp;
        public int Skin => m_Skin;
        public RectTransform Layer => m_Layer;

        void OnEnable()
        {
            if (m_Root == null)
                Build();
        }

        void OnDestroy()
        {
            if (m_Root != null)
                Destroy(m_Root);
        }

        void Build()
        {
            m_Root = new GameObject("Damage Floaters UI", typeof(RectTransform));
            m_Root.transform.SetParent(transform, false);
            m_Canvas = m_Root.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Canvas.sortingOrder = 100;
            var scaler = m_Root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            m_Layer = Stretch("Floaters", m_Root.transform);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildPanel(font);
            if (!SampleTmp.Ready)
            {
                SampleHud.Notify(SampleTmp.Notice);
                m_Notice = MakeText(Rect(m_Root.transform, "TMP Notice", new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1400f, 40f)), font, 22).gameObject;
                m_Notice.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
                m_Notice.GetComponent<Text>().text = SampleTmp.Notice;
            }
            else
            {
                BuildRings();
                BuildMeter();
            }
            SetStyle(m_Style);
        }

        void BuildRings()
        {
            m_Rings = new Floater[StyleCount][];
            m_Next = new int[StyleCount];
            for (int s = 0; s < StyleCount; s++)
            {
                m_Rings[s] = new Floater[s_Ring[s]];
                for (int i = 0; i < s_Ring[s]; i++)
                    m_Rings[s][i] = Make(m_Styles[s], null);
            }
            m_SkinRings = new Floater[SkinCount][];
            m_SkinNext = new int[SkinCount];
            for (int k = 0; k < SkinCount; k++)
            {
                m_SkinRings[k] = new Floater[SkinRing];
                for (int i = 0; i < SkinRing; i++)
                    m_SkinRings[k][i] = Make(m_Styles[MultiHitStack], m_Skins[k]);
            }
        }

        Floater Make(GameObject prefab, TMP_FontAsset skin)
        {
            GameObject go = Instantiate(prefab, m_Layer, false);
            m_Made++;
            var f = new Floater
            {
                Root = (RectTransform)go.transform,
                Player = go.GetComponent<FeedbackPlayer>(),
                Players = go.GetComponentsInChildren<FeedbackPlayer>(true),
                Number = Find(go.transform, "Body/Number"),
                Judgment = Find(go.transform, "Body/Judgment"),
            };
            if (skin != null && f.Number != null)
                f.Number.font = skin;
            return f;
        }

        static TMP_Text Find(Transform root, string path)
        {
            Transform t = root.Find(path);
            return t != null ? t.GetComponent<TMP_Text>() : null;
        }

        void BuildMeter()
        {
            if (m_MeterPrefab == null)
                return;
            m_Meter = Instantiate(m_MeterPrefab, m_Layer, false);
            m_Bar = m_Meter.GetComponentInChildren<ProgressBar>(true);
            m_MeterHit = m_Meter.GetComponent<FeedbackPlayer>();
            m_HpText = Find(m_Meter.transform, "Body/HP");
            m_Hp = MaxHp;
            m_RollFrom = m_RollTo = MaxHp;
            m_RollTime = RollSeconds;
            m_HpShown = -1;
            WriteHp(MaxHp);
        }

        void BuildPanel(Font font)
        {
            m_List = new Text[StyleCount];
            RectTransform list = Rect(m_Root.transform, "Styles", new Vector2(0f, 1f), new Vector2(12f, -352f), new Vector2(300f, StyleCount * 34f + 16f));
            Image shade = list.gameObject.AddComponent<Image>();
            shade.color = new Color(0.08f, 0.1f, 0.16f, 0.82f);
            shade.raycastTarget = false;
            for (int i = 0; i < StyleCount; i++)
            {
                m_List[i] = MakeText(Rect(m_Root.transform, s_Names[i], new Vector2(0f, 1f), new Vector2(24f, -360f - i * 34f), new Vector2(420f, 32f)), font, 22);
                m_List[i].text = s_Names[i];
            }
            RectTransform panel = Rect(m_Root.transform, "Panel", new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(640f, 330f));
            panel.pivot = Vector2.zero;
            panel.anchoredPosition = new Vector2(24f, 24f);
            Image back = panel.gameObject.AddComponent<Image>();
            back.color = new Color(0.08f, 0.1f, 0.16f, 0.82f);
            back.raycastTarget = false;
            m_Title = MakeText(Rect(panel, "Title", new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(608f, 34f)), font, 28);
            m_Technique = MakeText(Rect(panel, "Technique", new Vector2(0f, 1f), new Vector2(16f, -48f), new Vector2(608f, 28f)), font, 20);
            m_Technique.color = new Color(1f, 0.85f, 0.4f);
            m_See = MakeText(Rect(panel, "See", new Vector2(0f, 1f), new Vector2(16f, -80f), new Vector2(608f, 120f)), font, 19);
            m_ItemsLine = MakeText(Rect(panel, "Items", new Vector2(0f, 1f), new Vector2(16f, -204f), new Vector2(608f, 84f)), font, 17);
            m_ItemsLine.color = new Color(0.7f, 0.85f, 1f);
            m_AutoLine = MakeText(Rect(panel, "Auto", new Vector2(0f, 1f), new Vector2(16f, -294f), new Vector2(608f, 26f)), font, 18);
        }

        static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = at;
            rt.sizeDelta = size;
            return rt;
        }

        static RectTransform Stretch(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static Text MakeText(RectTransform rt, Font font, int size)
        {
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = Color.white;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        void Update()
        {
            if (m_Actions == null)
            {
                m_Actions = new[] { SampleInput.Find("Action1"), SampleInput.Find("Action2"), SampleInput.Find("Action3") };
                m_Options = new[] { SampleInput.Find("Option1"), SampleInput.Find("Option2"), SampleInput.Find("Option3"), SampleInput.Find("Option4") };
            }
            if (Pressed(m_Actions[0]))
                Hit(Kind.Normal);
            if (Pressed(m_Actions[1]))
                Hit(Kind.Critical);
            if (Pressed(m_Actions[2]))
                Hit(Kind.Big);
            if (Pressed(m_Options[0]))
                SetStyle((m_Style + StyleCount - 1) % StyleCount);
            if (Pressed(m_Options[1]))
                SetStyle((m_Style + 1) % StyleCount);
            if (Pressed(m_Options[2]))
                FiveHits();
            if (Pressed(m_Options[3]))
                SetAuto(!m_Auto);
            if (m_Auto && Time.time >= m_NextAuto)
            {
                m_NextAuto = Time.time + AutoGap;
                Hit(s_AutoKinds[Random.Range(0, s_AutoKinds.Length)]);
            }
            RunQueue();
            Roll();
        }

        // only a pointer's press is refused over the UI — a key or a pad button always goes through
        static bool Pressed(InputAction a) => a != null && a.WasPressedThisFrame() && !(FromPointer(a) && SampleInput.PointerOverUI);

        static bool FromPointer(InputAction a) => a.activeControl != null && a.activeControl.device is Pointer;

        public void SetStyle(int style)
        {
            m_Style = Mathf.Clamp(style, 0, StyleCount - 1);
            for (int i = 0; m_List != null && i < StyleCount; i++)
                m_List[i].color = i == m_Style ? new Color(1f, 0.85f, 0.4f) : new Color(0.75f, 0.78f, 0.85f);
            if (m_Title != null)
            {
                m_Title.text = s_Names[m_Style];
                m_Technique.text = s_Technique[m_Style];
                m_See.text = s_See[m_Style];
                m_ItemsLine.text = s_Items[m_Style];
                m_AutoLine.text = m_Auto ? AutoOn : AutoOff;
            }
            if (m_Meter != null)
                m_Meter.SetActive(m_Style == RollingMeter);
        }

        public void SetAuto(bool on)
        {
            m_Auto = on;
            m_NextAuto = Time.time;
            if (m_AutoLine != null)
                m_AutoLine.text = on ? AutoOn : AutoOff;
        }

        // one hit — in Multi-Hit Stack a burst of five, the first on top: each line rises before the one under it
        public void Hit(Kind kind)
        {
            Vector2 at = HitPoint();
            if (m_Style != MultiHitStack)
            {
                Land(kind, at, 0, 0);
                return;
            }
            int skin = m_Skin;
            m_Skin = (m_Skin + 1) % SkinCount;
            for (int i = 0; i < BurstHits; i++)
                Enqueue(kind, i * BurstGap, at, BurstHits - 1 - i, skin);
        }

        // five hits of mixed kinds, a burst apart
        public void FiveHits()
        {
            if (m_Style == MultiHitStack)
            {
                Vector2 at = HitPoint();
                int skin = m_Skin;
                m_Skin = (m_Skin + 1) % SkinCount;
                for (int i = 0; i < BurstHits; i++)
                    Enqueue(s_FiveHits[i], i * BurstGap, at, BurstHits - 1 - i, skin);
                return;
            }
            for (int i = 0; i < BurstHits; i++)
                Enqueue(s_FiveHits[i], i * BurstGap, HitPoint(), 0, 0);
        }

        void Enqueue(Kind kind, float delay, Vector2 at, int stack, int skin)
        {
            if (delay <= 0f || m_Queued == m_QueueKind.Length)
            {
                Land(kind, at, stack, skin);
                return;
            }
            m_QueueKind[m_Queued] = kind;
            m_QueueAt[m_Queued] = Time.time + delay;
            m_QueuePoint[m_Queued] = at;
            m_QueueStack[m_Queued] = stack;
            m_QueueSkin[m_Queued] = skin;
            m_Queued++;
        }

        void RunQueue()
        {
            float now = Time.time;
            for (int i = 0; i < m_Queued;)
            {
                if (m_QueueAt[i] > now)
                {
                    i++;
                    continue;
                }
                Land(m_QueueKind[i], m_QueuePoint[i], m_QueueStack[i], m_QueueSkin[i]);
                m_Queued--;
                m_QueueKind[i] = m_QueueKind[m_Queued];
                m_QueueAt[i] = m_QueueAt[m_Queued];
                m_QueuePoint[i] = m_QueuePoint[m_Queued];
                m_QueueStack[i] = m_QueueStack[m_Queued];
                m_QueueSkin[i] = m_QueueSkin[m_Queued];
            }
        }

        // the dummy's chest on the floaters' canvas, a little off each time
        Vector2 HitPoint() => ChestPoint() + Random.insideUnitCircle * m_Jitter;

        Vector2 ChestPoint()
        {
            if (m_Chest == null || m_Camera == null || m_Layer == null)
                return Vector2.zero;
            Vector3 screen = m_Camera.WorldToScreenPoint(m_Chest.position);
            Camera eye = m_Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : m_Canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Layer, screen, eye, out Vector2 local);
            return local;
        }

        void Land(Kind kind, Vector2 at, int stack, int skin)
        {
            int k = (int)kind;
            int damage = kind == Kind.Miss ? 0 : s_DamageOf != null ? s_DamageOf(k) : kind == Kind.Big ? Random.Range(12000, 100000) : Mathf.RoundToInt(Random.Range(80, 141) * s_DamageScale[k]);
            float intensity = s_Intensity[k];
            if (m_DummyHit != null)
                m_DummyHit.Play(new PlayArgs().WithIntensity(intensity));
            if (m_Style == RollingMeter)
                Damage(damage, intensity);
            Floater f = Take(skin);
            if (f == null)
                return;
            f.Restore();
            f.Root.anchoredPosition = at + new Vector2(0f, stack * StackStep);
            WriteTexts(f, kind, damage);
            f.Player.Play(new PlayArgs().WithIntensity(intensity).WithValue(damage).WithSeed(++m_Seed));
        }

        Floater Take(int skin)
        {
            if (m_Rings == null)
                return null;
            Floater[] ring;
            int at;
            if (m_Style == MultiHitStack)
            {
                ring = m_SkinRings[skin];
                at = m_SkinNext[skin];
                m_SkinNext[skin] = (at + 1) % ring.Length;
            }
            else
            {
                ring = m_Rings[m_Style];
                at = m_Next[m_Style];
                m_Next[m_Style] = (at + 1) % ring.Length;
            }
            Floater f = ring[at];
            f.Root.SetAsLastSibling();
            return f;
        }

        void WriteTexts(Floater f, Kind kind, int damage)
        {
            int mode = s_WordMode[m_Style];
            bool word = mode == 1 || (mode == 2 && (kind == Kind.Critical || kind == Kind.Big));
            if (f.Judgment != null)
            {
                if (word && s_Words[(int)kind].Length > 0)
                {
                    f.Judgment.text = s_Words[(int)kind];
                    f.Judgment.color = s_WordColors[(int)kind];
                }
                else
                {
                    f.Judgment.text = "";
                }
            }
            // a Count To writes its own number: the text keeps the string Restore put back, which the Count To reads at its start
            // with no new string — a number SetText wrote would be made into one
            bool counts = m_Style == RollingMeter ? kind != Kind.Miss : (m_Style == CountUpShow || m_Style == FullCombo) && kind == Kind.Big;
            if (kind == Kind.Miss)
                f.Number.text = mode == 1 ? "" : s_Words[(int)Kind.Miss];
            else if (!counts)
                f.Number.SetText(m_Chars, 0, Digits(damage, m_Chars, 0));
            if (m_Style == ElementScatter)
                f.Number.color = s_Elements[Random.Range(0, s_Elements.Length)];
        }

        // the number with its thousands grouped, into chars from start — its length
        static int Digits(int value, char[] chars, int start)
        {
            int n = 0;
            int v = Mathf.Max(0, value);
            int digits = 0;
            int end = chars.Length;
            do
            {
                if (digits > 0 && digits % 3 == 0)
                    chars[--end] = ',';
                chars[--end] = (char)('0' + v % 10);
                v /= 10;
                digits++;
            }
            while (v > 0);
            for (int i = end; i < chars.Length; i++)
                chars[start + n++] = chars[i];
            return n;
        }

        // ---- Rolling Meter: the HP the bar shows and the number that rolls to it

        void Damage(int damage, float intensity)
        {
            if (m_Bar == null)
                return;
            m_RollFrom = Shown();
            m_Hp = Mathf.Max(0, m_Hp - damage);
            m_RollTo = m_Hp;
            m_RollTime = 0f;
            m_Bar.SetValue(m_Hp / (float)MaxHp);
            if (m_MeterHit != null && damage > 0)
                m_MeterHit.Play(new PlayArgs().WithIntensity(intensity));
            m_RefillIn = m_Hp == 0 ? RefillDelay : -1f;
        }

        float Shown()
        {
            float t = Mathf.Clamp01(m_RollTime / RollSeconds);
            return Mathf.Lerp(m_RollFrom, m_RollTo, 1f - (1f - t) * (1f - t));
        }

        void Roll()
        {
            if (m_Bar == null || !m_Meter.activeSelf)
                return;
            ((RectTransform)m_Meter.transform).anchoredPosition = ChestPoint() + new Vector2(0f, MeterAbove);
            if (m_RefillIn >= 0f)
            {
                m_RefillIn -= Time.deltaTime;
                if (m_RefillIn < 0f)
                {
                    m_RollFrom = Shown();
                    m_Hp = MaxHp;
                    m_RollTo = MaxHp;
                    m_RollTime = 0f;
                    m_Bar.SetValue(1f);
                }
            }
            if (m_RollTime < RollSeconds)
                m_RollTime += Time.deltaTime;
            WriteHp(Mathf.RoundToInt(Shown()));
        }

        void WriteHp(int hp)
        {
            if (m_HpText == null || hp == m_HpShown)
                return;
            m_HpShown = hp;
            m_Chars[0] = 'H';
            m_Chars[1] = 'P';
            m_Chars[2] = ' ';
            m_HpText.SetText(m_Chars, 0, 3 + Digits(hp, m_Chars, 3));
        }
    }
}
