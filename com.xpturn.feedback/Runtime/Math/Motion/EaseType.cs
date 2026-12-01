namespace xpTURN.Feedback
{
    // saved in Ease — the values are the saved format, add members at the end only.
    // Easing derives the family from the value, so In · Out · InOut stay three apart in family order
    /// <summary>How a value goes from 0 to 1 — a family's In starts slowly, Out ends slowly and In Out does both; the motion reference's ease table shows each.</summary>
    public enum EaseType
    {
        /// <summary>An even pace.</summary>
        Linear = 0,
        /// <summary>The gentlest curve; starts slowly.</summary>
        SineIn = 1,
        /// <summary>The gentlest curve; ends slowly.</summary>
        SineOut = 2,
        /// <summary>The gentlest curve; slow at both ends.</summary>
        SineInOut = 3,
        /// <summary>A little stronger than Sine; starts slowly.</summary>
        QuadIn = 4,
        /// <summary>A little stronger than Sine; ends slowly.</summary>
        QuadOut = 5,
        /// <summary>A little stronger than Sine; slow at both ends.</summary>
        QuadInOut = 6,
        /// <summary>Stronger than Quad; starts slowly.</summary>
        CubicIn = 7,
        /// <summary>Stronger than Quad; ends slowly.</summary>
        CubicOut = 8,
        /// <summary>Stronger than Quad; slow at both ends.</summary>
        CubicInOut = 9,
        /// <summary>Stronger than Cubic; starts slowly.</summary>
        QuartIn = 10,
        /// <summary>Stronger than Cubic; ends slowly.</summary>
        QuartOut = 11,
        /// <summary>Stronger than Cubic; slow at both ends.</summary>
        QuartInOut = 12,
        /// <summary>The strongest of the power curves; starts slowly.</summary>
        QuintIn = 13,
        /// <summary>The strongest of the power curves; ends slowly.</summary>
        QuintOut = 14,
        /// <summary>The strongest of the power curves; slow at both ends.</summary>
        QuintInOut = 15,
        /// <summary>Almost still at the start, fast at the end.</summary>
        ExpoIn = 16,
        /// <summary>Fast at the start, almost still at the end.</summary>
        ExpoOut = 17,
        /// <summary>Almost still at both ends, fast in the middle.</summary>
        ExpoInOut = 18,
        /// <summary>A quarter circle; a sharp turn at the end.</summary>
        CircIn = 19,
        /// <summary>A quarter circle; a sharp turn at the start.</summary>
        CircOut = 20,
        /// <summary>Two quarter circles; a sharp turn in the middle.</summary>
        CircInOut = 21,
        /// <summary>Pulls back before it goes.</summary>
        BackIn = 22,
        /// <summary>Goes past the end and comes back.</summary>
        BackOut = 23,
        /// <summary>Pulls back before it goes and goes past the end.</summary>
        BackInOut = 24,
        /// <summary>Rings like a spring about the start.</summary>
        ElasticIn = 25,
        /// <summary>Rings like a spring about the end.</summary>
        ElasticOut = 26,
        /// <summary>Rings like a spring about both ends.</summary>
        ElasticInOut = 27,
        /// <summary>Bounces at the start, like a dropped ball backwards.</summary>
        BounceIn = 28,
        /// <summary>Bounces at the end, like a dropped ball.</summary>
        BounceOut = 29,
        /// <summary>Bounces at both ends.</summary>
        BounceInOut = 30,
        /// <summary>Follows a curve you draw; where no curve is drawn, as in a Progress Bar, Linear.</summary>
        Custom = 31,
        /// <summary>Jumps in even steps (4 unless set) and holds between them; the last jump lands at the end.</summary>
        Steps = 32,
    }
}
