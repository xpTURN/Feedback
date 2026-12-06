using System;
using TMPro;
using UnityEngine;

namespace xpTURN.Feedback
{
    // the Character items' channel — not saved
    internal enum TMPCharacterChannel
    {
        Offset = 0,
        Scale = 1,
        Alpha = 2,
        ScaleXY = 3,
        Rotation = 4,
        Color = 5,
        Spread = 6,
    }

    // a contribution's shape — the point of the quad a scale or a turn is about, a spread's pattern
    internal struct TMPCharacterShape
    {
        internal Vector2 Pivot;
        internal TMPSpreadPattern Pattern;
        internal uint Seed;
        internal float Ratio;
        internal float DownRatio;
        // Skip Spaces: the characters are numbered and counted without the spaces, line breaks and others drawing nothing
        internal bool SkipSpaces;
        // a spread's places along each line: counted from the line's last character (Place Order Backward), a step's move
        // and turn per place (the turn cut to the limit — 0 none), the pitch between the centres (0 none)
        internal bool PlaceBackward;
        internal Vector2 StepMove;
        internal float StepTurn;
        internal float StepTurnLimit;
        internal float Pitch;

        internal static TMPCharacterShape Centre => new TMPCharacterShape { Pivot = new Vector2(0.5f, 0.5f) };
    }

    // a channel's kept value, the shape it was written in and the start order of the record that left it
    internal struct TMPCharacterKept
    {
        internal Vector4 Value;
        internal TMPCharacterShape Shape;
        internal long Order;
    }

    // one text's characters, shared by every Character item on the text. It keeps a copy of the original vertices and colours
    // (taken when TMP rebuilds the mesh — OnPreRenderText runs before the upload and before a reverse sort), each channel's
    // kept value (a Tween's end — one value for every character with its shape, the original at first) and the contributions
    // of the running records. Of the Tweens running on a channel each character follows the latest started whose turn came
    // to it, else the earliest started at its start. Each character is evaluated where the vertices are written — the
    // LateApply (UpdateVertexData) and OnPreRenderText (TMP uploads) — with that mesh's characters. A character's scales and
    // turns apply in the order they started — a channel's Tween the one the character follows — each about its point of the
    // original quad, and its moves after them; a text with no XY scale, turn or spread and every scale about the centre is
    // written the one-scale way
    [NotRecorded("the vertices are not serialized — the mesh is HideAndDontSave and TMP rebuilds it")]
    internal sealed class TMPCharacterSlot : LayerSlot
    {
        struct Contribution
        {
            internal bool Live;
            internal TMPCharacterChannel Channel;
            internal MotionEvaluator Evaluator;
            internal MotionWrite Write;
            internal MotionState State;
            internal MotionTime Time;
            // the gate's scale — an offset's multiplier; a Persist record writes above 0
            internal float Scale;
            internal float Stagger;
            internal bool Backward;
            // an Oscillate's lag — of share 1, set with the time
            internal float Frequency;
            internal double Lag;
            // a Wiggle: each character its own seed
            internal bool OwnSeeds;
            // an Interval stagger: each character the item's Duration, Interval after the one before, cut to the play's
            // Count — a play's stretch of its length on both, set with the time
            internal bool Interval;
            internal bool Endless;
            internal float Duration;
            internal float Step;
            internal int Count;
            internal double CharacterLag;
            internal double CharacterLength;
            internal TMPCharacterShape Shape;
            internal long Order;
            internal bool Set;
        }

        // a character's place along its line from the line's first and its distance from that first (each two neighbours'
        // sizes' mean, summed) — among every character and among the counted ones
        struct CharacterPlace
        {
            internal int All;
            internal int Counted;
            internal float AllDistance;
            internal float CountedDistance;
        }

        // a line's places — how many, the last one's distance from the first, the first and the last character, the last
        // one's size — among every character and among the counted ones; the counted character after, while they are built
        struct LinePlaces
        {
            internal int All;
            internal int Counted;
            internal float AllDistance;
            internal float CountedDistance;
            internal float AllSize;
            internal float CountedSize;
            internal int FirstAll;
            internal int LastAll;
            internal int FirstCounted;
            internal int LastCounted;
            internal int Next;
        }

        const int Channels = 7;
        // the linear channels' persisted values and kept ones — at most one term each beside the contributions
        const int LinearChannels = 4;

        readonly TMP_Text m_Text;
        readonly Action<TMP_TextInfo> m_OnPreRender;
        Contribution[] m_Contributions = new Contribution[0];
        int m_Live;
        int m_Reserved;
        long m_Orders;
        readonly TMPCharacterKept[] m_Kept = Originals();
        // a write's linear terms in start order — a contribution's index, or −1 − channel for a kept value
        int[] m_Terms = new int[LinearChannels];
        long[] m_TermOrders = new long[LinearChannels];
        // a write's Tweens on each channel — the latest started, the earliest started (−1 none) and whether every character
        // follows the latest
        readonly int[] m_Latest = new int[Channels];
        readonly int[] m_Earliest = new int[Channels];
        readonly bool[] m_Uniform = new bool[Channels];
        // the copy in characterInfo's order (before a reverse sort)
        Vector3[][] m_Vertices = new Vector3[0][];
        Color32[][] m_Colors = new Color32[0][];
        int[] m_VertexCounts = new int[0];
        int m_Materials;
        // the copy's character table — the mesh's characters (a layout query between rebuilds rewrites characterInfo)
        int[] m_CharMaterial = new int[0];
        int[] m_CharVertex = new int[0];
        float[] m_CharSize = new float[0];
        // each character's number among the counted ones — one left out takes the next counted one's, the last one's after the
        // last — and their count
        int[] m_CharOrdinal = new int[0];
        int m_Characters;
        int m_Counted;
        // each character's centre as TMP laid it out (a space's at its origin), its line and whether it is counted, the
        // lines, and the text's direction
        float[] m_CharCentre = new float[0];
        int[] m_CharLine = new int[0];
        bool[] m_CharCounted = new bool[0];
        int m_Lines;
        bool m_RightToLeft;
        // a spread's places along the lines — built by the first write that reads them after a copy
        CharacterPlace[] m_Places = new CharacterPlace[0];
        LinePlaces[] m_LinePlaces = new LinePlaces[0];
        bool m_HasPlaces;
        // the copy is TMP's mesh as it is now
        bool m_HasCopy;
        // the uploaded mesh holds our values
        bool m_Written;
        // the next Apply writes — a kept value changed, the last record ended
        bool m_Dirty;
        bool m_Subscribed;
        bool m_Dropped;

        internal TMPCharacterSlot(TMP_Text text)
            : base(ConsumptionStage.LateApply)
        {
            m_Text = text;
            m_OnPreRender = OnPreRender;
        }

        internal override void Attached()
        {
            m_Text.OnPreRenderText += m_OnPreRender;
            m_Subscribed = true;
        }

        // the preparation path (allocation allowed): the records' room and the copy's room at TMP's capacity
        internal void Reserve(int count)
        {
            m_Reserved += count;
            if (m_Contributions.Length < m_Reserved)
                Array.Resize(ref m_Contributions, m_Reserved);
            RoomForTerms();
            TMP_TextInfo info = m_Text.textInfo;
            if (info == null || info.meshInfo == null)
                return;
            Room(info.materialCount);
            for (int m = 0; m < info.materialCount && m < info.meshInfo.Length; m++)
                RoomFor(m, info.meshInfo[m].vertices != null ? info.meshInfo[m].vertices.Length : 0);
            RoomForCharacters(info.characterInfo != null ? info.characterInfo.Length : 0);
        }

        void RoomForTerms()
        {
            int count = m_Contributions.Length + LinearChannels;
            if (m_Terms.Length >= count)
                return;
            Array.Resize(ref m_Terms, count);
            Array.Resize(ref m_TermOrders, count);
        }

        void RoomForCharacters(int count)
        {
            if (m_CharVertex.Length >= count)
                return;
            Array.Resize(ref m_CharMaterial, count);
            Array.Resize(ref m_CharVertex, count);
            Array.Resize(ref m_CharSize, count);
            Array.Resize(ref m_CharOrdinal, count);
            Array.Resize(ref m_CharCentre, count);
            Array.Resize(ref m_CharLine, count);
            Array.Resize(ref m_CharCounted, count);
        }

        void Room(int materials)
        {
            if (m_Vertices.Length >= materials)
                return;
            Array.Resize(ref m_Vertices, materials);
            Array.Resize(ref m_Colors, materials);
            Array.Resize(ref m_VertexCounts, materials);
        }

        // grown keeping what it holds — a later binding's prepare must not wipe the copy
        void RoomFor(int m, int count)
        {
            if (m_Vertices[m] != null && m_Vertices[m].Length >= count)
                return;
            Array.Resize(ref m_Vertices[m], count);
            Array.Resize(ref m_Colors[m], count);
        }

        // a start order above 0 is the one the record had when it first began; 0 gives the next
        internal int Open(TMPCharacterChannel channel, MotionWrite write, MotionEvaluator evaluator, float stagger, bool backward, float frequency, bool ownSeeds,
            in TMPCharacterShape shape, bool interval = false, float duration = 0f, float step = 0f, int count = 0, bool endless = false, long order = 0)
        {
            int at = -1;
            for (int i = 0; i < m_Contributions.Length; i++)
                if (!m_Contributions[i].Live)
                {
                    at = i;
                    break;
                }
            if (at < 0)
            {
                at = m_Contributions.Length;
                Array.Resize(ref m_Contributions, at * 2 + 1);
                RoomForTerms();
                Registry?.LedgerGrew(this);
            }
            m_Contributions[at] = new Contribution
            {
                Live = true,
                Channel = channel,
                Evaluator = evaluator,
                Write = write,
                Stagger = stagger,
                Backward = backward,
                Frequency = frequency,
                OwnSeeds = ownSeeds,
                Interval = interval,
                Endless = endless,
                Duration = duration,
                Step = step,
                Count = count,
                Shape = shape,
                Order = order > 0 ? order : ++m_Orders,
            };
            m_Live++;
            Wake();
            return at;
        }

        internal long OrderOf(int handle) => m_Contributions[handle].Order;

        internal void Set(int handle, in MotionState state, in MotionTime time, float scale)
        {
            ref Contribution c = ref m_Contributions[handle];
            c.State = state;
            c.Time = time;
            if (c.Interval)
            {
                double f = c.Endless ? 1.0 : CharacterStagger.IntervalScale(time.Seconds, time.T, c.Duration, c.Step, c.Count);
                c.CharacterLag = c.Step * f;
                c.CharacterLength = c.Endless ? double.PositiveInfinity : (c.Duration > 0f ? c.Duration * f : 0.0);
            }
            else
                c.Lag = CharacterStagger.Lag(time.Seconds, time.T, c.Stagger, c.Frequency);
            c.Scale = scale;
            c.Set = true;
        }

        internal void End(int handle)
        {
            if (handle < 0 || handle >= m_Contributions.Length || !m_Contributions[handle].Live)
                return;
            m_Contributions[handle].Live = false;
            m_Contributions[handle].Evaluator = null;
            m_Live--;
            m_Dirty = true;
            Wake();
        }

        internal TMPCharacterKept Kept(TMPCharacterChannel channel) => m_Kept[(int)channel];

        // a value as it was kept (a Revert's start, a Restore's first) — its shape and order with it
        internal void Keep(TMPCharacterChannel channel, in TMPCharacterKept kept)
        {
            ref TMPCharacterKept to = ref m_Kept[(int)channel];
            to.Value = Components(channel, kept.Value);
            to.Shape = kept.Shape;
            to.Order = kept.Order;
            m_Dirty = true;
            Wake();
        }

        // a record's end — in its shape, at its start order
        internal void KeepEnd(int handle, in Vector4 value)
        {
            ref Contribution c = ref m_Contributions[handle];
            Keep(c.Channel, new TMPCharacterKept { Value = value, Shape = c.Shape, Order = c.Order });
        }

        // a value applied before the play — at a new order
        internal void KeepNew(TMPCharacterChannel channel, in Vector4 value, in TMPCharacterShape shape)
            => Keep(channel, new TMPCharacterKept { Value = value, Shape = shape, Order = ++m_Orders });

        static TMPCharacterKept[] Originals()
        {
            var kept = new TMPCharacterKept[Channels];
            for (int c = 0; c < Channels; c++)
                kept[c] = new TMPCharacterKept { Value = Original((TMPCharacterChannel)c), Shape = TMPCharacterShape.Centre };
            return kept;
        }

        static Vector4 Original(TMPCharacterChannel channel)
        {
            switch (channel)
            {
                case TMPCharacterChannel.Scale:
                case TMPCharacterChannel.Alpha:
                    return new Vector4(1f, 0f, 0f, 0f);
                case TMPCharacterChannel.ScaleXY:
                    return new Vector4(1f, 1f, 0f, 0f);
                case TMPCharacterChannel.Color:
                    return Vector4.one;
                default:
                    return Vector4.zero;
            }
        }

        // the components a channel reads
        static Vector4 Components(TMPCharacterChannel channel, in Vector4 value)
        {
            switch (channel)
            {
                case TMPCharacterChannel.Offset:
                case TMPCharacterChannel.ScaleXY:
                case TMPCharacterChannel.Spread:
                    return new Vector4(value.x, value.y, 0f, 0f);
                case TMPCharacterChannel.Color:
                    return value;
                default:
                    return new Vector4(value.x, 0f, 0f, 0f);
            }
        }

        static bool IsOriginal(TMPCharacterChannel channel, in Vector4 value)
        {
            switch (channel)
            {
                case TMPCharacterChannel.Offset:
                case TMPCharacterChannel.Spread:
                    return value.x == 0f && value.y == 0f;
                case TMPCharacterChannel.Scale:
                case TMPCharacterChannel.Alpha:
                    return value.x == 1f;
                case TMPCharacterChannel.ScaleXY:
                    return value.x == 1f && value.y == 1f;
                case TMPCharacterChannel.Color:
                    return value.x == 1f && value.y == 1f && value.z == 1f;
                default:
                    return value.x == 0f;
            }
        }

        bool KeptIsOriginal
        {
            get
            {
                for (int c = 0; c < Channels; c++)
                    if (!IsOriginal((TMPCharacterChannel)c, in m_Kept[c].Value))
                        return false;
                return true;
            }
        }

        void Wake()
        {
            if (!Active && Registry != null && !Registry.IsClosed && !Detached)
                Registry.Activate(this);
        }

        internal override bool IsAlive => m_Text != null;

        internal override bool Pending => m_Dirty;

        internal override int LiveContributions => m_Live;

        internal override int Reserved => m_Reserved;

        internal override Vector4 BaseVector => Vector4.zero;

        // the vertices need no frame start — TMP rebuilds them, and the LateApply writes from the copy
        internal override void Revert()
        {
        }

        internal override void Apply()
        {
            if (m_Dropped || m_Text == null || (m_Live == 0 && !m_Dirty))
                return;
            m_Dirty = false;
            TMP_TextInfo info = m_Text.textInfo;
            if (info == null || info.meshInfo == null)
                return;
            if (Emptied(info))
                return;
            bool reverse = m_Text.geometrySortingOrder == VertexSortingOrder.Reverse;
            if (!m_HasCopy)
                Copy(info, reverse);
            // a text without a mesh (a UGUI text under no canvas) has nothing to write
            if (m_Characters == 0)
                return;
            if (m_Live == 0 && KeptIsOriginal)
            {
                if (m_Written)
                {
                    PutBack(info, reverse);
                    Upload();
                }
                return;
            }
            RecordOnce();
            Write(info, reverse);
            Upload();
            m_Written = true;
        }

        // a text that destroyed its mesh (its own OnDestroy ran first) takes no upload
        void Upload()
        {
            if (m_Text == null || m_Text.mesh == null)
                return;
            m_Text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        // TMP rebuilt the mesh: a fresh original before the upload and before a reverse sort — written into, TMP uploads it
        void OnPreRender(TMP_TextInfo info)
        {
            if (m_Dropped)
                return;
            m_Written = false;
            if (m_Live == 0 && KeptIsOriginal)
            {
                // a quiet text pays nothing — the next activation copies TMP's arrays
                m_HasCopy = false;
                return;
            }
            Copy(info, false);
            Write(info, false);
            m_Written = true;
        }

        internal override void Close()
        {
            Restore();
        }

        internal override void EndAll()
        {
            for (int i = 0; i < m_Contributions.Length; i++)
            {
                m_Contributions[i].Live = false;
                m_Contributions[i].Evaluator = null;
            }
            m_Live = 0;
        }

        internal override void Unreserve(int count)
        {
            m_Reserved -= count;
        }

        internal override void Dropped()
        {
            if (m_Dropped)
                return;
            Restore();
            m_Dropped = true;
            if (m_Subscribed && m_Text != null)
                m_Text.OnPreRenderText -= m_OnPreRender;
            m_Subscribed = false;
        }

        void Restore()
        {
            if (!m_Written || m_Text == null)
                return;
            TMP_TextInfo info = m_Text.textInfo;
            if (info != null && info.meshInfo != null && !Emptied(info))
            {
                PutBack(info, m_Text.geometrySortingOrder == VertexSortingOrder.Reverse);
                Upload();
            }
            m_Written = false;
        }

        // TMP drew no character: an emptied text rebuilds with no OnPreRenderText and its mesh cleared — the copy is the
        // text's before, and nothing of ours shows
        bool Emptied(TMP_TextInfo info)
        {
            if (info.characterCount != 0)
                return false;
            m_HasCopy = false;
            m_Characters = 0;
            m_Written = false;
            return true;
        }

        // TMP's arrays as they are — a reverse sort mirrored back to characterInfo's order
        void Copy(TMP_TextInfo info, bool sorted)
        {
            int materials = Math.Min(info.materialCount, info.meshInfo.Length);
            Room(materials);
            for (int m = 0; m < materials; m++)
            {
                int n = info.meshInfo[m].vertexCount;
                RoomFor(m, n);
                Vector3[] v = info.meshInfo[m].vertices;
                Color32[] c = info.meshInfo[m].colors32;
                if (!sorted)
                {
                    // a text that never built its mesh (a UGUI text under no canvas) has no arrays and no vertices
                    if (n > 0)
                    {
                        Array.Copy(v, m_Vertices[m], n);
                        Array.Copy(c, m_Colors[m], n);
                    }
                }
                else
                {
                    for (int q = 0; q < n; q += 4)
                    {
                        int from = n - 4 - q;
                        Array.Copy(v, from, m_Vertices[m], q, 4);
                        Array.Copy(c, from, m_Colors[m], q, 4);
                    }
                }
                m_VertexCounts[m] = n;
            }
            m_Materials = materials;
            int count = info.characterCount;
            RoomForCharacters(count);
            int counted = 0, lines = 0;
            for (int i = 0; i < count; i++)
            {
                ref TMP_CharacterInfo ch = ref info.characterInfo[i];
                // a space has no quad (its vertexIndex is 0 — the first character's), a hidden one a quad of size 0
                m_CharVertex[i] = ch.isVisible ? ch.vertexIndex : -1;
                m_CharMaterial[i] = ch.materialReferenceIndex;
                m_CharSize[i] = ch.ascender - ch.descender;
                m_CharCentre[i] = (ch.bottomLeft.x + ch.topRight.x) * 0.5f;
                m_CharLine[i] = ch.lineNumber;
                if (ch.lineNumber >= lines)
                    lines = ch.lineNumber + 1;
                m_CharOrdinal[i] = counted;
                m_CharCounted[i] = CharacterStagger.Counts(ch.character);
                if (m_CharCounted[i])
                    counted++;
            }
            for (int i = count - 1; i >= 0 && m_CharOrdinal[i] == counted; i--)
                m_CharOrdinal[i] = counted - 1;
            m_Characters = count;
            m_Counted = counted;
            m_Lines = lines;
            m_RightToLeft = m_Text.isRightToLeftText;
            m_HasPlaces = false;
            m_HasCopy = true;
        }

        void PutBack(TMP_TextInfo info, bool sorted)
        {
            int materials = Math.Min(m_Materials, info.meshInfo.Length);
            for (int m = 0; m < materials; m++)
            {
                int n = Math.Min(m_VertexCounts[m], info.meshInfo[m].vertexCount);
                Vector3[] v = info.meshInfo[m].vertices;
                Color32[] c = info.meshInfo[m].colors32;
                for (int q = 0; q + 3 < n; q += 4)
                {
                    int to = sorted ? n - 4 - q : q;
                    Array.Copy(m_Vertices[m], q, v, to, 4);
                    Array.Copy(m_Colors[m], q, c, to, 4);
                }
            }
        }

        void Write(TMP_TextInfo info, bool sorted)
        {
            int count = m_Characters;
            Candidates(count);
            int persistScale = m_Latest[(int)TMPCharacterChannel.Scale], persistColor = m_Latest[(int)TMPCharacterChannel.Color];
            bool general = General(persistScale);
            // a linear channel whose characters follow different Tweens folds each character's own terms
            bool ownTerms = general && !(m_Uniform[(int)TMPCharacterChannel.Scale] && m_Uniform[(int)TMPCharacterChannel.ScaleXY] && m_Uniform[(int)TMPCharacterChannel.Rotation]
                && m_Uniform[(int)TMPCharacterChannel.Spread]);
            int terms = general && !ownTerms ? Terms(0, count) : 0;
            bool tinted = persistColor >= 0 || !IsOriginal(TMPCharacterChannel.Color, in m_Kept[(int)TMPCharacterChannel.Color].Value) || Offsets(TMPCharacterChannel.Color);
            for (int i = 0; i < count; i++)
            {
                int m = m_CharMaterial[i], v = m_CharVertex[i];
                if (v < 0 || m >= m_Materials || v + 3 >= m_VertexCounts[m])
                    continue;
                int persistOffset = Follow(TMPCharacterChannel.Offset, i, count), persistAlpha = Follow(TMPCharacterChannel.Alpha, i, count);
                int scaled = general ? -1 : Follow(TMPCharacterChannel.Scale, i, count), tinting = tinted ? Follow(TMPCharacterChannel.Color, i, count) : -1;
                Vector2 offset = persistOffset >= 0 ? (Vector2)Persisted(persistOffset, i, count) : (Vector2)m_Kept[(int)TMPCharacterChannel.Offset].Value;
                float scale = general ? 1f : scaled >= 0 ? Persisted(scaled, i, count).x : m_Kept[(int)TMPCharacterChannel.Scale].Value.x;
                float alpha = persistAlpha >= 0 ? Persisted(persistAlpha, i, count).x : m_Kept[(int)TMPCharacterChannel.Alpha].Value.x;
                Vector4 tint = tinted ? (tinting >= 0 ? Persisted(tinting, i, count) : m_Kept[(int)TMPCharacterChannel.Color].Value) : Vector4.one;
                for (int k = 0; k < m_Contributions.Length; k++)
                {
                    ref Contribution c = ref m_Contributions[k];
                    if (!c.Live || !c.Set || c.Write != MotionWrite.Offset)
                        continue;
                    switch (c.Channel)
                    {
                        case TMPCharacterChannel.Offset:
                        {
                            Vector4 o = Offset(ref c, i, count) * c.Scale;
                            offset.x += o.x;
                            offset.y += o.y;
                            break;
                        }
                        case TMPCharacterChannel.Scale:
                            // the general path takes a scale as a term about its pivot
                            if (!general)
                                scale *= 1f + (Offset(ref c, i, count) * c.Scale).x;
                            break;
                        case TMPCharacterChannel.Alpha:
                            alpha *= 1f + (Offset(ref c, i, count) * c.Scale).x;
                            break;
                        case TMPCharacterChannel.Color:
                        {
                            Vector4 o = Offset(ref c, i, count) * c.Scale;
                            tint.x *= 1f + o.x;
                            tint.y *= 1f + o.y;
                            tint.z *= 1f + o.z;
                            break;
                        }
                    }
                }
                if (scale < 0f)
                    scale = 0f;
                alpha = alpha < 0f ? 0f : alpha > 1f ? 1f : alpha;
                Vector3[] src = m_Vertices[m];
                Color32[] srcColors = m_Colors[m];
                Vector3[] dst = info.meshInfo[m].vertices;
                Color32[] dstColors = info.meshInfo[m].colors32;
                int d = sorted ? m_VertexCounts[m] - 4 - v : v;
                float size = m_CharSize[i];
                if (general)
                {
                    if (ownTerms)
                        terms = Terms(i, count);
                    WriteGeneral(src, dst, v, d, i, count, terms, offset, size);
                }
                else
                {
                    Vector3 center = (src[v] + src[v + 2]) * 0.5f;
                    var shift = new Vector3(offset.x * size, offset.y * size, 0f);
                    for (int q = 0; q < 4; q++)
                        dst[d + q] = center + (src[v + q] - center) * scale + shift;
                }
                for (int q = 0; q < 4; q++)
                {
                    Color32 color = srcColors[v + q];
                    if (tinted)
                    {
                        color.r = Tint(color.r, tint.x);
                        color.g = Tint(color.g, tint.y);
                        color.b = Tint(color.b, tint.z);
                    }
                    color.a = (byte)(color.a * alpha + 0.5f);
                    dstColors[d + q] = color;
                }
            }
        }

        static byte Tint(byte channel, float tint)
        {
            float c = channel * (tint > 0f ? tint : 0f) + 0.5f;
            return c >= 255f ? (byte)255 : (byte)c;
        }

        static bool Linear(TMPCharacterChannel channel)
            => channel == TMPCharacterChannel.Scale || channel == TMPCharacterChannel.ScaleXY || channel == TMPCharacterChannel.Rotation || channel == TMPCharacterChannel.Spread;

        static bool Centred(in Vector2 pivot) => pivot.x == 0.5f && pivot.y == 0.5f;

        // a running Offset contribution on the channel
        bool Offsets(TMPCharacterChannel channel)
        {
            for (int k = 0; k < m_Contributions.Length; k++)
            {
                ref Contribution c = ref m_Contributions[k];
                if (c.Live && c.Set && c.Write == MotionWrite.Offset && c.Channel == channel)
                    return true;
            }
            return false;
        }

        // the text needs the general path: an XY scale, a turn or a spread, or a scale about another point than the centre — a
        // kept value at the original is no term, whatever its shape
        bool General(int persistScale)
        {
            for (int ch = (int)TMPCharacterChannel.ScaleXY; ch < Channels; ch++)
            {
                if (ch == (int)TMPCharacterChannel.Color)
                    continue;
                if (m_Latest[ch] >= 0 || !IsOriginal((TMPCharacterChannel)ch, in m_Kept[ch].Value))
                    return true;
            }
            if (persistScale >= 0)
            {
                if (!Centred(in m_Contributions[persistScale].Shape.Pivot))
                    return true;
                // characters following an earlier scale Tween — each Tween's pivot
                if (!m_Uniform[(int)TMPCharacterChannel.Scale])
                    for (int k = 0; k < m_Contributions.Length; k++)
                    {
                        ref Contribution c = ref m_Contributions[k];
                        if (Candidate(ref c) && c.Channel == TMPCharacterChannel.Scale && !Centred(in c.Shape.Pivot))
                            return true;
                    }
            }
            else if (!IsOriginal(TMPCharacterChannel.Scale, in m_Kept[(int)TMPCharacterChannel.Scale].Value) && !Centred(in m_Kept[(int)TMPCharacterChannel.Scale].Shape.Pivot))
                return true;
            for (int k = 0; k < m_Contributions.Length; k++)
            {
                ref Contribution c = ref m_Contributions[k];
                if (!c.Live || !c.Set || c.Write != MotionWrite.Offset || !Linear(c.Channel))
                    continue;
                if (c.Channel != TMPCharacterChannel.Scale || !Centred(in c.Shape.Pivot))
                    return true;
            }
            return false;
        }

        // the linear terms of character i in start order: each channel's persisted value (the Tween the character follows,
        // else a kept value that is not the original) and every running Offset contribution — the same for every character
        // while each linear channel's characters follow one Tween
        int Terms(int i, int count)
        {
            int n = 0;
            for (int ch = (int)TMPCharacterChannel.Scale; ch < Channels; ch++)
            {
                if (!Linear((TMPCharacterChannel)ch))
                    continue;
                int p = Follow((TMPCharacterChannel)ch, i, count);
                if (p >= 0)
                    n = AddTerm(n, p, m_Contributions[p].Order);
                else if (!IsOriginal((TMPCharacterChannel)ch, in m_Kept[ch].Value))
                    n = AddTerm(n, -1 - ch, m_Kept[ch].Order);
            }
            for (int k = 0; k < m_Contributions.Length; k++)
            {
                ref Contribution c = ref m_Contributions[k];
                if (c.Live && c.Set && c.Write == MotionWrite.Offset && Linear(c.Channel))
                    n = AddTerm(n, k, c.Order);
            }
            return n;
        }

        // kept sorted on insertion — a write has a handful
        int AddTerm(int n, int term, long order)
        {
            int at = n;
            while (at > 0 && m_TermOrders[at - 1] > order)
            {
                m_Terms[at] = m_Terms[at - 1];
                m_TermOrders[at] = m_TermOrders[at - 1];
                at--;
            }
            m_Terms[at] = term;
            m_TermOrders[at] = order;
            return n + 1;
        }

        // the terms folded into one affine map of the character's plane, each about its point of the original quad, then the
        // moves — the offset and the spreads' distances in the character's size, the pitches' in the text's units
        void WriteGeneral(Vector3[] src, Vector3[] dst, int v, int d, int i, int count, int terms, Vector2 offset, float size)
        {
            float m00 = 1f, m01 = 0f, m10 = 0f, m11 = 1f, tx = 0f, ty = 0f, apart = 0f;
            for (int n = 0; n < terms; n++)
            {
                int term = m_Terms[n];
                TMPCharacterChannel channel;
                Vector4 value;
                TMPCharacterShape shape;
                bool persisted;
                if (term >= 0)
                {
                    ref Contribution c = ref m_Contributions[term];
                    channel = c.Channel;
                    shape = c.Shape;
                    persisted = c.Write == MotionWrite.Persist;
                    value = persisted ? Persisted(term, i, count) : Offset(ref c, i, count) * c.Scale;
                }
                else
                {
                    channel = (TMPCharacterChannel)(-1 - term);
                    value = m_Kept[-1 - term].Value;
                    shape = m_Kept[-1 - term].Shape;
                    persisted = true;
                }
                float a, b, c2, d2;
                Vector2 pivot = shape.Pivot;
                switch (channel)
                {
                    case TMPCharacterChannel.Scale:
                    {
                        float s = persisted ? value.x : 1f + value.x;
                        a = d2 = s > 0f ? s : 0f;
                        b = c2 = 0f;
                        break;
                    }
                    case TMPCharacterChannel.ScaleXY:
                    {
                        float sx = persisted ? value.x : 1f + value.x, sy = persisted ? value.y : 1f + value.y;
                        a = sx > 0f ? sx : 0f;
                        d2 = sy > 0f ? sy : 0f;
                        b = c2 = 0f;
                        break;
                    }
                    case TMPCharacterChannel.Rotation:
                        Turn(value.x, out a, out b, out c2, out d2);
                        break;
                    default:
                    {
                        // a spread: the move now, the turn about its pivot as a term
                        if (shape.Pitch > 0f)
                            apart += Apart(i, in shape) * value.x;
                        if (shape.Pattern == TMPSpreadPattern.Step)
                        {
                            int k = Place(i, in shape);
                            float placed = k * value.x;
                            offset.x += shape.StepMove.x * placed;
                            offset.y += shape.StepMove.y * placed;
                            Turn(value.x * CharacterSpread.StepTurn(k, shape.StepTurn, shape.StepTurnLimit), out a, out b, out c2, out d2);
                            break;
                        }
                        int j = shape.SkipSpaces && m_Counted > 0 ? m_CharOrdinal[i] : i;
                        if (shape.Pattern == TMPSpreadPattern.Alternate)
                        {
                            offset.y += ((j & 1) == 0 ? -shape.DownRatio : shape.Ratio) * value.x;
                            continue;
                        }
                        CharacterSpread.Scatter(shape.Seed, j, out float x, out float y, out float sign);
                        offset.x += x * value.x;
                        offset.y += y * value.x;
                        Turn(sign * value.y, out a, out b, out c2, out d2);
                        break;
                    }
                }
                Vector2 p = Point(src, v, pivot);
                float n00 = a * m00 + b * m10, n01 = a * m01 + b * m11, n10 = c2 * m00 + d2 * m10, n11 = c2 * m01 + d2 * m11;
                float ux = tx - p.x, uy = ty - p.y;
                tx = a * ux + b * uy + p.x;
                ty = c2 * ux + d2 * uy + p.y;
                m00 = n00;
                m01 = n01;
                m10 = n10;
                m11 = n11;
            }
            tx += offset.x * size;
            ty += offset.y * size;
            if (apart != 0f)
                tx += apart;
            for (int q = 0; q < 4; q++)
            {
                Vector3 r = src[v + q];
                dst[d + q] = new Vector3(m00 * r.x + m01 * r.y + tx, m10 * r.x + m11 * r.y + ty, r.z);
            }
        }

        // character i's place along its line from the line's first by Place Order — among the counted ones with Skip Spaces
        // (every character on a line with none counted)
        int Place(int i, in TMPCharacterShape shape)
        {
            if (!m_HasPlaces)
                Places();
            ref LinePlaces line = ref m_LinePlaces[m_CharLine[i]];
            bool counted = shape.SkipSpaces && line.Counted > 0;
            int k = counted ? m_Places[i].Counted : m_Places[i].All;
            return shape.PlaceBackward ? (counted ? line.Counted : line.All) - 1 - k : k;
        }

        // a pitch's move of character i: to the centre of its line's first by Place Order, plus the pitch × its distance from
        // that first along the text's direction
        float Apart(int i, in TMPCharacterShape shape)
        {
            if (!m_HasPlaces)
                Places();
            ref LinePlaces line = ref m_LinePlaces[m_CharLine[i]];
            bool counted = shape.SkipSpaces && line.Counted > 0;
            float distance = counted ? m_Places[i].CountedDistance : m_Places[i].AllDistance;
            int first = counted ? line.FirstCounted : line.FirstAll;
            if (shape.PlaceBackward)
            {
                distance = (counted ? line.CountedDistance : line.AllDistance) - distance;
                first = counted ? line.LastCounted : line.LastAll;
            }
            float pitch = shape.PlaceBackward == m_RightToLeft ? shape.Pitch : -shape.Pitch;
            return m_CharCentre[first] + pitch * distance - m_CharCentre[i];
        }

        // the copy's places along its lines — one the count leaves out takes the next counted one's place in its line, the
        // line's last one's after the last
        void Places()
        {
            int count = m_Characters, lines = m_Lines;
            if (m_Places.Length < count || m_LinePlaces.Length < lines)
            {
                m_Places = new CharacterPlace[m_CharLine.Length];
                m_LinePlaces = new LinePlaces[m_CharLine.Length];
            }
            for (int l = 0; l < lines; l++)
                m_LinePlaces[l] = new LinePlaces { FirstAll = -1, LastAll = -1, FirstCounted = -1, LastCounted = -1, Next = -1 };
            for (int i = 0; i < count; i++)
            {
                ref LinePlaces line = ref m_LinePlaces[m_CharLine[i]];
                ref CharacterPlace place = ref m_Places[i];
                float size = m_CharSize[i];
                place.All = line.All;
                place.AllDistance = line.All == 0 ? 0f : line.AllDistance + (line.AllSize + size) * 0.5f;
                if (line.All == 0)
                    line.FirstAll = i;
                line.All++;
                line.AllDistance = place.AllDistance;
                line.AllSize = size;
                line.LastAll = i;
                if (!m_CharCounted[i])
                    continue;
                place.Counted = line.Counted;
                place.CountedDistance = line.Counted == 0 ? 0f : line.CountedDistance + (line.CountedSize + size) * 0.5f;
                if (line.Counted == 0)
                    line.FirstCounted = i;
                line.Counted++;
                line.CountedDistance = place.CountedDistance;
                line.CountedSize = size;
                line.LastCounted = i;
            }
            for (int i = count - 1; i >= 0; i--)
            {
                ref LinePlaces line = ref m_LinePlaces[m_CharLine[i]];
                if (m_CharCounted[i])
                {
                    line.Next = i;
                    continue;
                }
                int from = line.Next >= 0 ? line.Next : line.LastCounted;
                if (from < 0)
                    continue;
                m_Places[i].Counted = m_Places[from].Counted;
                m_Places[i].CountedDistance = m_Places[from].CountedDistance;
            }
            m_HasPlaces = true;
        }

        // degrees, counter-clockwise
        static void Turn(float degrees, out float a, out float b, out float c, out float d)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
            a = cos;
            b = -sin;
            c = sin;
            d = cos;
        }

        // a point of the quad (0 bottom left · 1 top left · 2 top right · 3 bottom right) — its centre as the one-scale way
        // takes it
        static Vector2 Point(Vector3[] src, int v, in Vector2 pivot)
        {
            if (Centred(in pivot))
                return (src[v] + src[v + 2]) * 0.5f;
            Vector3 bottom = src[v] + (src[v + 3] - src[v]) * pivot.x;
            Vector3 top = src[v + 1] + (src[v + 2] - src[v + 1]) * pivot.x;
            return bottom + (top - bottom) * pivot.y;
        }

        // a running Persist record — written while its category is on
        static bool Candidate(ref Contribution c) => c.Live && c.Set && c.Write == MotionWrite.Persist && c.Scale > 0f;

        // each channel's running Tweens: the latest started, the earliest started, and whether every character follows the
        // latest — it is the only one, or its turn came to every character
        void Candidates(int count)
        {
            for (int ch = 0; ch < Channels; ch++)
            {
                m_Latest[ch] = -1;
                m_Earliest[ch] = -1;
                m_Uniform[ch] = true;
            }
            for (int k = 0; k < m_Contributions.Length; k++)
            {
                ref Contribution c = ref m_Contributions[k];
                if (!Candidate(ref c))
                    continue;
                int ch = (int)c.Channel;
                if (m_Latest[ch] < 0)
                {
                    m_Latest[ch] = k;
                    m_Earliest[ch] = k;
                    continue;
                }
                m_Uniform[ch] = false;
                if (c.Order > m_Contributions[m_Latest[ch]].Order)
                    m_Latest[ch] = k;
                if (c.Order < m_Contributions[m_Earliest[ch]].Order)
                    m_Earliest[ch] = k;
            }
            for (int ch = 0; ch < Channels; ch++)
                if (!m_Uniform[ch])
                    m_Uniform[ch] = ReachedAll(ref m_Contributions[m_Latest[ch]], count);
        }

        // the Tween's turn came to its last place
        bool ReachedAll(ref Contribution c, int count)
        {
            if (c.Shape.SkipSpaces && m_Counted > 0)
                count = m_Counted;
            if (c.Interval)
                return CharacterStagger.IntervalReached(c.Time.Seconds, c.CharacterLag, CharacterStagger.IntervalIndex(c.Backward ? 0 : count - 1, count, c.Count, c.Backward));
            return CharacterStagger.ShareReached(c.Time.T, c.Stagger, count > 1 ? 1f : 0f);
        }

        // the Tween character i follows on the channel (−1 none)
        int Follow(TMPCharacterChannel channel, int i, int count)
        {
            int ch = (int)channel;
            if (m_Uniform[ch])
                return m_Latest[ch];
            int found = -1;
            long order = -1;
            for (int k = 0; k < m_Contributions.Length; k++)
            {
                ref Contribution c = ref m_Contributions[k];
                if (Candidate(ref c) && c.Channel == channel && c.Order > order && Reached(ref c, i, count))
                {
                    found = k;
                    order = c.Order;
                }
            }
            return found >= 0 ? found : m_Earliest[ch];
        }

        // character i's turn came on the Tween — numbered by its Skip Spaces
        bool Reached(ref Contribution c, int i, int count)
        {
            if (c.Shape.SkipSpaces && m_Counted > 0)
            {
                i = m_CharOrdinal[i];
                count = m_Counted;
            }
            if (c.Interval)
                return CharacterStagger.IntervalReached(c.Time.Seconds, c.CharacterLag, CharacterStagger.IntervalIndex(i, count, c.Count, c.Backward));
            return CharacterStagger.ShareReached(c.Time.T, c.Stagger, CharacterStagger.Share(i, count, c.Backward));
        }

        Vector4 Persisted(int k, int i, int count)
        {
            ref Contribution c = ref m_Contributions[k];
            if (c.Shape.SkipSpaces && m_Counted > 0)
            {
                i = m_CharOrdinal[i];
                count = m_Counted;
            }
            if (c.Interval)
            {
                c.Evaluator.Evaluate(in c.State, IntervalTime(ref c, i, count), out MotionSample own);
                return own.Value;
            }
            float t = CharacterStagger.Window(c.Time.T, c.Stagger, CharacterStagger.Share(i, count, c.Backward));
            c.Evaluator.Evaluate(in c.State, new MotionTime(t, c.Time.Seconds), out MotionSample sample);
            return sample.Value;
        }

        // character i as the item of the character's length started its place × the interval later — every motion
        static MotionTime IntervalTime(ref Contribution c, int i, int count)
        {
            int k = CharacterStagger.IntervalIndex(i, count, c.Count, c.Backward);
            CharacterStagger.IntervalTime(c.Time.Seconds, k == 0 ? 0.0 : k * c.CharacterLag, c.CharacterLength, out double seconds, out float t);
            return new MotionTime(t, seconds);
        }

        Vector4 Offset(ref Contribution c, int i, int count)
        {
            if (c.Shape.SkipSpaces && m_Counted > 0)
            {
                i = m_CharOrdinal[i];
                count = m_Counted;
            }
            if (c.Interval)
            {
                MotionTime time = IntervalTime(ref c, i, count);
                MotionState state = c.State;
                if (c.OwnSeeds)
                    state.Seed = Hash32.Tagged(c.State.Seed, Hash32.Copy, (uint)i);
                c.Evaluator.Evaluate(in state, in time, out MotionSample interval);
                return interval.Value;
            }
            if (c.OwnSeeds)
            {
                MotionState s = c.State;
                s.Seed = Hash32.Tagged(c.State.Seed, Hash32.Copy, (uint)i);
                c.Evaluator.Evaluate(in s, in c.Time, out MotionSample own);
                return own.Value;
            }
            double seconds = CharacterStagger.Lagged(c.Time.Seconds, c.Lag, CharacterStagger.Share(i, count, c.Backward));
            c.Evaluator.Evaluate(in c.State, new MotionTime(c.Time.T, seconds), out MotionSample sample);
            return sample.Value;
        }
    }
}
