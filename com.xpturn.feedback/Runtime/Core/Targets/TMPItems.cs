using System;
using UnityEngine;

namespace xpTURN.Feedback
{
    // a TextMeshPro text's values — the color · alpha are UI/Color · UI/Alpha's
    [FeedbackTarget("TMP/Font Size", PreviewGrade.Full, Aliases = "text size", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPFontSizeItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween | MotionMask.Punch | MotionMask.Bounce | MotionMask.Spring,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        internal override TargetTraits Traits => s_Traits;
    }

    [FeedbackTarget("TMP/Character Spacing", PreviewGrade.Full, Aliases = "letter tracking", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPCharacterSpacingItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween | MotionMask.Punch | MotionMask.Bounce | MotionMask.Oscillate | MotionMask.Spring,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        internal override TargetTraits Traits => s_Traits;
    }

    [FeedbackTarget("TMP/Word Spacing", PreviewGrade.Full, RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPWordSpacingItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween | MotionMask.Punch | MotionMask.Bounce | MotionMask.Oscillate | MotionMask.Spring,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        internal override TargetTraits Traits => s_Traits;
    }

    [FeedbackTarget("TMP/Line Spacing", PreviewGrade.Full, Aliases = "leading", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPLineSpacingItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween | MotionMask.Punch | MotionMask.Bounce | MotionMask.Oscillate | MotionMask.Spring,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        internal override TargetTraits Traits => s_Traits;
    }

    [FeedbackTarget("TMP/Paragraph Spacing", PreviewGrade.Full, RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPParagraphSpacingItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween | MotionMask.Punch | MotionMask.Bounce | MotionMask.Oscillate | MotionMask.Spring,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        internal override TargetTraits Traits => s_Traits;
    }

    // the font material's properties — in the text's own copy (the shared material stays)
    [FeedbackTarget("TMP/Dilate", PreviewGrade.Full, Aliases = "bold thickness", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPDilateItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween | MotionMask.Flash | MotionMask.Oscillate | MotionMask.Spring,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        internal override TargetTraits Traits => s_Traits;
    }

    [FeedbackTarget("TMP/Softness", PreviewGrade.Full, Aliases = "blur", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPSoftnessItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween | MotionMask.Flash | MotionMask.Oscillate | MotionMask.Spring,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        internal override TargetTraits Traits => s_Traits;
    }

    [FeedbackTarget("TMP/Outline Width", PreviewGrade.Full, Aliases = "stroke", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPOutlineWidthItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween | MotionMask.Flash | MotionMask.Oscillate | MotionMask.Spring,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        internal override TargetTraits Traits => s_Traits;
    }

    [FeedbackTarget("TMP/Outline Color", PreviewGrade.Full, Aliases = "stroke", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPOutlineColorItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Color, supportedMotions: MotionMask.Tween | MotionMask.Flash | MotionMask.Oscillate | MotionMask.Spring,
            category: FeedbackCategory.None, flashSensitive: true, applyMode: ApplyMode.Offset);

        internal override TargetTraits Traits => s_Traits;
    }

    [FeedbackTarget("TMP/Underlay Color", PreviewGrade.Full, Aliases = "shadow", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPUnderlayColorItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Color, supportedMotions: MotionMask.Tween | MotionMask.Flash | MotionMask.Oscillate | MotionMask.Spring,
            category: FeedbackCategory.None, flashSensitive: true, applyMode: ApplyMode.Offset);

        internal override TargetTraits Traits => s_Traits;
    }

    [FeedbackTarget("TMP/Underlay Offset", PreviewGrade.Full, Aliases = "shadow", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPUnderlayOffsetItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Vector2, supportedMotions: MotionMask.Tween | MotionMask.Flash | MotionMask.Oscillate | MotionMask.Spring,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        internal override TargetTraits Traits => s_Traits;
    }

    // the text — the item's string (no string is made)
    [FeedbackTarget("TMP/Set Text", PreviewGrade.Full, Aliases = "label string content", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPTextItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Bool, supportedMotions: MotionMask.Set,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        [SerializeField] internal string m_Text = "";

        internal override TargetTraits Traits => s_Traits;
    }

    // the characters · words · lines shown — a progress 0 ~ 1
    public enum TMPRevealUnit
    {
        Character = 0,
        Word = 1,
        Line = 2,
    }

    [FeedbackTarget("TMP/Reveal", PreviewGrade.Full, Aliases = "typewriter", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPRevealItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        [SerializeField] internal TMPRevealUnit m_Unit;

        internal override TargetTraits Traits => s_Traits;
    }

    // where a Count To's To comes from — saved, add members at the end only. Field: its To. PlayValue: the play's value
    // (PlayArgs.WithValue), its To when the play has none
    public enum TMPCountSource
    {
        Field = 0,
        PlayValue = 1,
    }

    // a number counted from one value to another — a progress 0 ~ 1, formatted into the text (TMP's {0:00.00} form). With an
    // Update Interval the text shows the count at the last whole interval since the item's start (counted in microseconds)
    // and To at its end; 0 counts every frame
    [FeedbackTarget("TMP/Count To", PreviewGrade.Full, Aliases = "score counter number", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPCountToItem : TargetItem
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        [SerializeField] internal double m_From;
        [SerializeField] internal double m_To = 100;
        [SerializeField] internal string m_Format = "{0:0}";
        [SerializeField] internal TMPCountSource m_ToSource;
        [SerializeField, Min(0f)] internal float m_UpdateInterval;

        internal override TargetTraits Traits => s_Traits;
    }

    // the order the stagger walks the characters — saved, add members at the end only
    public enum TMPCharacterOrder
    {
        Forward = 0,
        Backward = 1,
    }

    // how the stagger spreads the item over the characters — saved, add members at the end only. Share: a share of the
    // item's length. Interval: each character the item's Duration, one Interval after the one before — the item runs
    // Duration + (characters − 1) × Interval, the play's characters (Characters where none are read)
    public enum TMPStaggerMode
    {
        Share = 0,
        Interval = 1,
    }

    // the Character items' stagger — read by the conversion, the binding and the inspector
    internal interface ITMPCharacterStagger
    {
        float Stagger { get; }
        TMPCharacterOrder Order { get; }
        TMPStaggerMode StaggerMode { get; }
        float Interval { get; }
        int Characters { get; }
        bool SkipSpaces { get; }
    }

    // the point of a character's quad a Character item scales or turns it about — (0, 0) its bottom left, (1, 1) its top right
    internal interface ITMPCharacterPivot
    {
        Vector2 Pivot { get; }
    }

    // how a Spread moves the characters — saved, add members at the end only. Scatter: each character in a direction and a
    // turn of the item's Seed. Alternate: the first character from the left down by Alternate Down Ratio (below 0, Alternate
    // Ratio), the next up by Alternate Ratio. Step: the character k places from its line's first by Place Order turned
    // k × Step Turn degrees (cut to Step Turn Limit) and moved k × Step Move
    public enum TMPSpreadPattern
    {
        Scatter = 0,
        Alternate = 1,
        Step = 2,
    }

    // each character's offset — a wave (Oscillate) · a jitter (Wiggle) · a slide in (Tween) — in character sizes (the font's
    // ascender minus its descender at the character's point size). The stagger spreads it over the characters
    [FeedbackTarget("TMP/Character Offset", PreviewGrade.Full, Aliases = "wave jitter shake letters character fx", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPCharacterOffsetItem : TargetItem, ITMPCharacterStagger
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Vector2, supportedMotions: MotionMask.Tween | MotionMask.Oscillate | MotionMask.Wiggle,
            category: FeedbackCategory.Motion, flashSensitive: false, applyMode: ApplyMode.Offset);

        [SerializeField, Range(0f, 0.95f)] internal float m_Stagger = 0.5f;
        [SerializeField] internal TMPCharacterOrder m_Order;
        [SerializeField] internal TMPStaggerMode m_StaggerMode;
        [SerializeField, Min(0f)] internal float m_Interval = 0.05f;
        [SerializeField, Min(1)] internal int m_Characters = 5;
        [SerializeField] internal bool m_SkipSpaces;

        internal override TargetTraits Traits => s_Traits;

        float ITMPCharacterStagger.Stagger => m_Stagger;
        TMPCharacterOrder ITMPCharacterStagger.Order => m_Order;
        TMPStaggerMode ITMPCharacterStagger.StaggerMode => m_StaggerMode;
        float ITMPCharacterStagger.Interval => m_Interval;
        int ITMPCharacterStagger.Characters => m_Characters;
        bool ITMPCharacterStagger.SkipSpaces => m_SkipSpaces;
    }

    // each character's scale about its pivot (its centre unless set) — a pop in (Tween From 0) · a pulse (Oscillate)
    [FeedbackTarget("TMP/Character Scale", PreviewGrade.Full, Aliases = "pop in letters character fx", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPCharacterScaleItem : TargetItem, ITMPCharacterStagger, ITMPCharacterPivot
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween | MotionMask.Oscillate | MotionMask.Wiggle,
            category: FeedbackCategory.Motion, flashSensitive: false, applyMode: ApplyMode.Offset);

        [SerializeField, Range(0f, 0.95f)] internal float m_Stagger = 0.5f;
        [SerializeField] internal TMPCharacterOrder m_Order;
        [SerializeField] internal TMPStaggerMode m_StaggerMode;
        [SerializeField, Min(0f)] internal float m_Interval = 0.05f;
        [SerializeField, Min(1)] internal int m_Characters = 5;
        [SerializeField] internal bool m_SkipSpaces;
        [SerializeField] internal Vector2 m_Pivot = new Vector2(0.5f, 0.5f);

        internal override TargetTraits Traits => s_Traits;

        float ITMPCharacterStagger.Stagger => m_Stagger;
        TMPCharacterOrder ITMPCharacterStagger.Order => m_Order;
        TMPStaggerMode ITMPCharacterStagger.StaggerMode => m_StaggerMode;
        float ITMPCharacterStagger.Interval => m_Interval;
        int ITMPCharacterStagger.Characters => m_Characters;
        bool ITMPCharacterStagger.SkipSpaces => m_SkipSpaces;
        Vector2 ITMPCharacterPivot.Pivot => m_Pivot;
    }

    // each character's alpha, multiplied into its vertex colour (the rich text's alpha kept) — a fade (Tween)
    [FeedbackTarget("TMP/Character Alpha", PreviewGrade.Full, Aliases = "fade letters character fx", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPCharacterAlphaItem : TargetItem, ITMPCharacterStagger
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween | MotionMask.Oscillate,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        [SerializeField, Range(0f, 0.95f)] internal float m_Stagger = 0.5f;
        [SerializeField] internal TMPCharacterOrder m_Order;
        [SerializeField] internal TMPStaggerMode m_StaggerMode;
        [SerializeField, Min(0f)] internal float m_Interval = 0.05f;
        [SerializeField, Min(1)] internal int m_Characters = 5;
        [SerializeField] internal bool m_SkipSpaces;

        internal override TargetTraits Traits => s_Traits;

        float ITMPCharacterStagger.Stagger => m_Stagger;
        TMPCharacterOrder ITMPCharacterStagger.Order => m_Order;
        TMPStaggerMode ITMPCharacterStagger.StaggerMode => m_StaggerMode;
        float ITMPCharacterStagger.Interval => m_Interval;
        int ITMPCharacterStagger.Characters => m_Characters;
        bool ITMPCharacterStagger.SkipSpaces => m_SkipSpaces;
    }

    // each character's scale along X and Y about its pivot — a squash · a stretch (Tween From 0 pops it in)
    [FeedbackTarget("TMP/Character Scale XY", PreviewGrade.Full, Aliases = "stretch squash letters character fx", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPCharacterScaleXYItem : TargetItem, ITMPCharacterStagger, ITMPCharacterPivot
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Vector2, supportedMotions: MotionMask.Tween | MotionMask.Oscillate | MotionMask.Wiggle,
            category: FeedbackCategory.Motion, flashSensitive: false, applyMode: ApplyMode.Offset);

        [SerializeField, Range(0f, 0.95f)] internal float m_Stagger = 0.5f;
        [SerializeField] internal TMPCharacterOrder m_Order;
        [SerializeField] internal TMPStaggerMode m_StaggerMode;
        [SerializeField, Min(0f)] internal float m_Interval = 0.05f;
        [SerializeField, Min(1)] internal int m_Characters = 5;
        [SerializeField] internal bool m_SkipSpaces;
        [SerializeField] internal Vector2 m_Pivot = new Vector2(0.5f, 0.5f);

        internal override TargetTraits Traits => s_Traits;

        float ITMPCharacterStagger.Stagger => m_Stagger;
        TMPCharacterOrder ITMPCharacterStagger.Order => m_Order;
        TMPStaggerMode ITMPCharacterStagger.StaggerMode => m_StaggerMode;
        float ITMPCharacterStagger.Interval => m_Interval;
        int ITMPCharacterStagger.Characters => m_Characters;
        bool ITMPCharacterStagger.SkipSpaces => m_SkipSpaces;
        Vector2 ITMPCharacterPivot.Pivot => m_Pivot;
    }

    // each character's turn in degrees, counter-clockwise, about its pivot — a tilt in (Tween From) · a rock (Oscillate)
    [FeedbackTarget("TMP/Character Rotation", PreviewGrade.Full, Aliases = "rotate tilt letters character fx", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPCharacterRotationItem : TargetItem, ITMPCharacterStagger, ITMPCharacterPivot
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Float, supportedMotions: MotionMask.Tween | MotionMask.Oscillate | MotionMask.Wiggle,
            category: FeedbackCategory.Motion, flashSensitive: false, applyMode: ApplyMode.Offset);

        [SerializeField, Range(0f, 0.95f)] internal float m_Stagger = 0.5f;
        [SerializeField] internal TMPCharacterOrder m_Order;
        [SerializeField] internal TMPStaggerMode m_StaggerMode;
        [SerializeField, Min(0f)] internal float m_Interval = 0.05f;
        [SerializeField, Min(1)] internal int m_Characters = 5;
        [SerializeField] internal bool m_SkipSpaces;
        [SerializeField] internal Vector2 m_Pivot = new Vector2(0.5f, 0.5f);

        internal override TargetTraits Traits => s_Traits;

        float ITMPCharacterStagger.Stagger => m_Stagger;
        TMPCharacterOrder ITMPCharacterStagger.Order => m_Order;
        TMPStaggerMode ITMPCharacterStagger.StaggerMode => m_StaggerMode;
        float ITMPCharacterStagger.Interval => m_Interval;
        int ITMPCharacterStagger.Characters => m_Characters;
        bool ITMPCharacterStagger.SkipSpaces => m_SkipSpaces;
        Vector2 ITMPCharacterPivot.Pivot => m_Pivot;
    }

    // each character's red, green and blue, multiplied into its vertex colour up to white (the rich text's colours kept,
    // the alpha Character Alpha's) — a tint (Tween)
    [FeedbackTarget("TMP/Character Color", PreviewGrade.Full, Aliases = "tint colour letters character fx", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPCharacterColorItem : TargetItem, ITMPCharacterStagger
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Color, supportedMotions: MotionMask.Tween | MotionMask.Oscillate,
            category: FeedbackCategory.None, flashSensitive: false, applyMode: ApplyMode.Offset);

        [SerializeField, Range(0f, 0.95f)] internal float m_Stagger = 0.5f;
        [SerializeField] internal TMPCharacterOrder m_Order;
        [SerializeField] internal TMPStaggerMode m_StaggerMode;
        [SerializeField, Min(0f)] internal float m_Interval = 0.05f;
        [SerializeField, Min(1)] internal int m_Characters = 5;
        [SerializeField] internal bool m_SkipSpaces;

        internal override TargetTraits Traits => s_Traits;

        float ITMPCharacterStagger.Stagger => m_Stagger;
        TMPCharacterOrder ITMPCharacterStagger.Order => m_Order;
        TMPStaggerMode ITMPCharacterStagger.StaggerMode => m_StaggerMode;
        float ITMPCharacterStagger.Interval => m_Interval;
        int ITMPCharacterStagger.Characters => m_Characters;
        bool ITMPCharacterStagger.SkipSpaces => m_SkipSpaces;
    }

    // each character moved X character sizes away and turned Y degrees about its pivot, by Pattern — a burst (Tween To) ·
    // a gather (Tween From). A Pitch sets each character's centre Pitch × X character sizes along its line from the line's
    // first by Place Order, which stays where TMP put it
    [FeedbackTarget("TMP/Character Spread", PreviewGrade.Full, Aliases = "scatter burst letters character fx", RequiresName = UGUINames.TMPText, Implementation = UGUINames.Assembly)]
    [Serializable]
    public sealed class TMPCharacterSpreadItem : TargetItem, ITMPCharacterStagger, ITMPCharacterPivot
    {
        static readonly TargetTraits s_Traits = new TargetTraits(valueKind: ValueKind.Vector2, supportedMotions: MotionMask.Tween | MotionMask.Oscillate,
            category: FeedbackCategory.Motion, flashSensitive: false, applyMode: ApplyMode.Offset);

        [SerializeField, Range(0f, 0.95f)] internal float m_Stagger = 0.5f;
        [SerializeField] internal TMPCharacterOrder m_Order;
        [SerializeField] internal TMPStaggerMode m_StaggerMode;
        [SerializeField, Min(0f)] internal float m_Interval = 0.05f;
        [SerializeField, Min(1)] internal int m_Characters = 5;
        [SerializeField] internal bool m_SkipSpaces;
        [SerializeField] internal TMPSpreadPattern m_Pattern;
        [SerializeField] internal int m_Seed;
        [SerializeField] internal float m_AlternateRatio = 0.4f;
        [SerializeField] internal float m_AlternateDownRatio = -1f;
        [SerializeField] internal Vector2 m_StepMove = new Vector2(0f, -0.1f);
        [SerializeField] internal float m_StepTurn = 10f;
        [SerializeField, Min(0f)] internal float m_StepTurnLimit;
        [SerializeField] internal Vector2 m_Pivot = new Vector2(0.5f, 0.5f);
        [SerializeField] internal TMPCharacterOrder m_PlaceOrder;
        [SerializeField, Min(0f)] internal float m_Pitch;

        internal override TargetTraits Traits => s_Traits;

        float ITMPCharacterStagger.Stagger => m_Stagger;
        TMPCharacterOrder ITMPCharacterStagger.Order => m_Order;
        TMPStaggerMode ITMPCharacterStagger.StaggerMode => m_StaggerMode;
        float ITMPCharacterStagger.Interval => m_Interval;
        int ITMPCharacterStagger.Characters => m_Characters;
        bool ITMPCharacterStagger.SkipSpaces => m_SkipSpaces;
        Vector2 ITMPCharacterPivot.Pivot => m_Pivot;
    }
}
