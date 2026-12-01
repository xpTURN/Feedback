using UnityEngine;

namespace xpTURN.Feedback
{
    // not saved
    /// <summary>How a Stop ends the plays it reaches.</summary>
    public enum StopMode
    {
        /// <summary>Keeps what Persist effects wrote.</summary>
        Hold = 0,
        /// <summary>Puts the play's start values back.</summary>
        Revert = 1,
        /// <summary>Evaluates the end of each item that runs now (not the endless ones or those not started yet), then stops; offsets and overrides go back at once.</summary>
        Complete = 2,
    }

    // every value has its own mark, so default(PlayArgs) and new PlayArgs() are not a play of intensity 0. The listener
    // and the Variant key need no mark — null is none
    /// <summary>What one Play carries — intensity, seed, position, direction, listener, preset, Variant key and value; default is a play at intensity 1 of the list the player picks — its VariantKey's, else its own — with the player's own settings.</summary>
    public readonly struct PlayArgs
    {
        const ushort IntensityMark = 1;
        const ushort SeedMark = 2;
        const ushort PositionMark = 4;
        const ushort DirectionMark = 8;
        // a preview's unconditional play — read in the Preview kind only
        const ushort UnconditionalMark = 16;
        // a track's driven play — the clock does not move it, its track seeks it
        const ushort DrivenMark = 32;
        const ushort PresetMark = 64;
        // the player's list, past its VariantKey
        const ushort PlayerListMark = 128;
        const ushort ValueMark = 256;

        readonly float m_Intensity;
        readonly uint m_Seed;
        readonly Vector3 m_Position;
        readonly byte m_Direction;
        readonly ushort m_Marks;
        readonly IPlaybackListener m_Listener;
        readonly FeedbackPreset m_Preset;
        readonly string m_VariantKey;
        readonly double m_Value;

        PlayArgs(float intensity, uint seed, Vector3 position, byte direction, ushort marks, IPlaybackListener listener, FeedbackPreset preset, string variantKey, double value)
        {
            m_Intensity = intensity;
            m_Seed = seed;
            m_Position = position;
            m_Direction = direction;
            m_Marks = marks;
            m_Listener = listener;
            m_Preset = preset;
            m_VariantKey = variantKey;
            m_Value = value;
        }

        /// <summary>The default play: intensity 1, no seed, no position, the player's direction, no listener, no preset, no Variant key and no value — the list the player's VariantKey picks, else the player's list.</summary>
        public static PlayArgs Default => default;

        /// <summary>The play's intensity; 1 unless set.</summary>
        public float Intensity => (m_Marks & IntensityMark) != 0 ? m_Intensity : 1f;

        /// <summary>True when a seed is set.</summary>
        public bool HasSeed => (m_Marks & SeedMark) != 0;

        /// <summary>The seed of the play's random parts, when <see cref="PlayArgs.HasSeed"/> is true.</summary>
        public uint Seed => m_Seed;

        /// <summary>True when a position is set.</summary>
        public bool HasPosition => (m_Marks & PositionMark) != 0;

        /// <summary>The play's position, when <see cref="PlayArgs.HasPosition"/> is true.</summary>
        public Vector3 Position => m_Position;

        /// <summary>True when a direction is set; without one the player's own direction applies.</summary>
        public bool HasDirection => (m_Marks & DirectionMark) != 0;

        /// <summary>The play's direction, when <see cref="PlayArgs.HasDirection"/> is true; Toggle reads and turns the player's own toggle.</summary>
        public PlayerDirection Direction => (PlayerDirection)m_Direction;

        /// <summary>The listener that hears the play's end — hooked before the play starts, so a play that ends inside Play is heard too; null for none.</summary>
        public IPlaybackListener Listener => m_Listener;

        /// <summary>A copy with the intensity set.</summary>
        public PlayArgs WithIntensity(float intensity) => new PlayArgs(intensity, m_Seed, m_Position, m_Direction, (ushort)(m_Marks | IntensityMark), m_Listener, m_Preset, m_VariantKey, m_Value);

        /// <summary>A copy with the seed set.</summary>
        public PlayArgs WithSeed(uint seed) => new PlayArgs(m_Intensity, seed, m_Position, m_Direction, (ushort)(m_Marks | SeedMark), m_Listener, m_Preset, m_VariantKey, m_Value);

        /// <summary>A copy with the position set.</summary>
        public PlayArgs WithPosition(Vector3 position) => new PlayArgs(m_Intensity, m_Seed, position, m_Direction, (ushort)(m_Marks | PositionMark), m_Listener, m_Preset, m_VariantKey, m_Value);

        // a value past a byte stays undefined rather than wrapping onto a defined one
        /// <summary>A copy with the direction set; a value that is not a defined direction makes Play refuse it.</summary>
        public PlayArgs WithDirection(PlayerDirection direction)
            => new PlayArgs(m_Intensity, m_Seed, m_Position, (uint)direction <= byte.MaxValue ? (byte)direction : byte.MaxValue, (ushort)(m_Marks | DirectionMark), m_Listener, m_Preset, m_VariantKey, m_Value);

        /// <summary>A copy with the listener set; null for none.</summary>
        public PlayArgs WithListener(IPlaybackListener listener) => new PlayArgs(m_Intensity, m_Seed, m_Position, m_Direction, m_Marks, listener, m_Preset, m_VariantKey, m_Value);

        /// <summary>True when a preset is set.</summary>
        public bool HasPreset => (m_Marks & PresetMark) != 0;

        /// <summary>The preset the play plays, when <see cref="PlayArgs.HasPreset"/> is true.</summary>
        public FeedbackPreset Preset => m_Preset;

        // the mark follows the reference, not the engine's null: a deleted asset is still the slot it was. A preset or none
        // takes the player's list mark away
        /// <summary>A copy that plays <paramref name="preset"/> — the player's linked preset or one of its Variants — instead of the player's list; null names no preset — the list the player's VariantKey picks, else the player's list.</summary>
        public PlayArgs WithPreset(FeedbackPreset preset)
            => new PlayArgs(m_Intensity, m_Seed, m_Position, m_Direction, (ushort)(ReferenceEquals(preset, null) ? m_Marks & ~(PresetMark | PlayerListMark) : (m_Marks | PresetMark) & ~PlayerListMark), m_Listener, preset, m_VariantKey, m_Value);

        /// <summary>True when the play plays the player's list whatever its VariantKey.</summary>
        public bool HasPlayerList => (m_Marks & PlayerListMark) != 0;

        /// <summary>A copy that plays the player's list (or its linked preset's) whatever the player's VariantKey; it takes a preset set before away.</summary>
        public PlayArgs WithPlayerList() => new PlayArgs(m_Intensity, m_Seed, m_Position, m_Direction, (ushort)((m_Marks & ~PresetMark) | PlayerListMark), m_Listener, null, m_VariantKey, m_Value);

        /// <summary>The alias the play picks among the player's lists; empty when none is set.</summary>
        public string VariantKey => m_VariantKey ?? "";

        /// <summary>A copy that plays the player's list whose alias is <paramref name="alias"/> — ahead of a preset set, which plays when no list has the alias; null or empty sets none.</summary>
        public PlayArgs WithVariant(string alias)
            => new PlayArgs(m_Intensity, m_Seed, m_Position, m_Direction, m_Marks, m_Listener, m_Preset, string.IsNullOrEmpty(alias) ? null : alias, m_Value);

        /// <summary>True when a value is set.</summary>
        public bool HasValue => (m_Marks & ValueMark) != 0;

        /// <summary>The play's value, when <see cref="PlayArgs.HasValue"/> is true — the feedbacks that read one say what it is: TMP/Count To counts to it.</summary>
        public double Value => m_Value;

        /// <summary>A copy with the value set; a value that is not finite makes Play refuse it.</summary>
        public PlayArgs WithValue(double value) => new PlayArgs(m_Intensity, m_Seed, m_Position, m_Direction, (ushort)(m_Marks | ValueMark), m_Listener, m_Preset, m_VariantKey, value);

        internal bool Unconditional => (m_Marks & UnconditionalMark) != 0;

        internal PlayArgs WithUnconditional() => new PlayArgs(m_Intensity, m_Seed, m_Position, m_Direction, (ushort)(m_Marks | UnconditionalMark), m_Listener, m_Preset, m_VariantKey, m_Value);

        internal bool Driven => (m_Marks & DrivenMark) != 0;

        internal PlayArgs WithDriven() => new PlayArgs(m_Intensity, m_Seed, m_Position, m_Direction, (ushort)(m_Marks | DrivenMark), m_Listener, m_Preset, m_VariantKey, m_Value);
    }
}
