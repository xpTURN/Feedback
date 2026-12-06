using TMPro;
using UnityEngine;

namespace xpTURN.Feedback
{
    // the Character items' binding — no value slot. A record's motion goes to the text's shared slot as a contribution
    // (its state, time and shape — a pivot, a spread's pattern); the slot evaluates each character where it writes. A Tween
    // is Persist: it writes the channel's kept value — its start is the kept value when it begins, its end stays in the
    // record's shape (Completed), Revert puts the start back, Restore the first value, each with its shape. A category
    // turned off keeps a Persist record from writing; its scale multiplies the offsets only (a Persist value takes none —
    // the framework's rule)
    internal sealed class TMPCharacterBinding : ItemBinding
    {
        readonly TargetItem m_Item;
        readonly TMPCharacterChannel m_Channel;
        PropertyLayerRegistry m_Layers;
        TMPCharacterSlot m_Slot;
        MotionEvaluator m_Evaluator;
        MotionWrite m_Write;
        CategoryGate m_Gate;
        FeedbackCategory m_Category;
        float m_Stagger;
        bool m_Backward;
        // the Interval stagger: the item's Duration · Interval · Characters (the nominal count) and the text whose characters a
        // play's length follows
        bool m_Interval;
        float m_Duration;
        float m_IntervalSeconds;
        int m_Characters;
        bool m_Infinite;
        TMP_Text m_Text;
        float m_Frequency;
        bool m_OwnSeeds;
        TMPCharacterShape m_Shape;
        int m_Reserved;
        MotionState[] m_States;
        MotionTime[] m_Times;
        int[] m_Handles;
        bool[] m_Reverse;
        TMPCharacterKept[] m_Starts;
        long[] m_Serials;
        bool[] m_HasStart;
        // each record's start order in its play and occurrence — a record begun again in them (a seek back over its end) keeps
        // it
        long[] m_Orders;
        long[] m_OrderSerials;
        long[] m_OrderOccurrences;
        TMPCharacterKept m_First;
        bool m_HasFirst;

        internal TMPCharacterBinding(TargetItem item, TMPCharacterChannel channel)
        {
            m_Item = item;
            m_Channel = channel;
        }

        internal override bool Prepare(in PrepareContext context)
        {
            FeedbackMotion motion = m_Item.m_Motion;
            if (motion == null)
                return Refuse("no motion");
            if (!m_Item.Traits.Supports(motion.Kind))
            {
#if DEBUG
                return Refuse("the target does not take " + motion.Kind);
#else
                return Refuse(null);
#endif
            }
            TMP_Text text = TargetResolver.Find<TMP_Text>(in m_Item.m_Target, in context, out TargetFailure failure);
            if (text == null)
                return Refuse(TargetResolver.Describe(failure));
            if (!FloatingTextBinding.s_TmpResources())
                return Refuse(FloatingTextBinding.NoTmpResources);
            m_Evaluator = MotionEvaluators.Create(motion, Dimension(m_Channel));
            if (m_Evaluator == null)
                return Refuse("an unknown motion");
            if (m_Item is ITMPCharacterStagger stagger)
            {
                m_Stagger = stagger.Stagger;
                m_Backward = stagger.Order == TMPCharacterOrder.Backward;
                m_Interval = stagger.StaggerMode == TMPStaggerMode.Interval;
                m_IntervalSeconds = stagger.Interval > 0f ? stagger.Interval : 0f;
                m_Characters = stagger.Characters;
            }
            m_Duration = m_Item.m_Timing.m_Duration;
            m_Infinite = m_Item.m_Timing.m_Infinite;
            m_Text = text;
            m_Write = m_Evaluator.Write;
            m_Frequency = motion is OscillateMotion oscillate ? oscillate.m_Params.m_Frequency : 0f;
            m_OwnSeeds = motion is WiggleMotion;
            m_Shape = TMPCharacterShape.Centre;
            m_Shape.SkipSpaces = m_Item is ITMPCharacterStagger skip && skip.SkipSpaces;
            if (m_Item is ITMPCharacterPivot pivot)
                m_Shape.Pivot = pivot.Pivot;
            if (m_Item is TMPCharacterSpreadItem spread)
            {
                m_Shape.Pattern = spread.m_Pattern;
                m_Shape.Seed = unchecked((uint)spread.m_Seed);
                m_Shape.Ratio = spread.m_AlternateRatio;
                m_Shape.DownRatio = spread.m_AlternateDownRatio >= 0f ? spread.m_AlternateDownRatio : spread.m_AlternateRatio;
                m_Shape.PlaceBackward = spread.m_PlaceOrder == TMPCharacterOrder.Backward;
                m_Shape.StepMove = spread.m_StepMove;
                m_Shape.StepTurn = spread.m_StepTurn;
                m_Shape.StepTurnLimit = spread.m_StepTurnLimit > 0f ? spread.m_StepTurnLimit : 0f;
                m_Shape.Pitch = spread.m_Pitch > 0f ? spread.m_Pitch : 0f;
            }
            // a text never drawn has no mesh yet — a UGUI text under no canvas gets none at all
            if (text.textInfo == null || text.textInfo.characterCount == 0)
                text.ForceMeshUpdate();
            m_Layers = context.Context.Layers;
            m_Gate = context.Context.Categories;
            m_Category = m_Item.EffectiveCategory;
            m_Slot = m_Layers.GetOrCreate(text, 0, 0, () => new TMPCharacterSlot(text));
            int n = context.MaxOverlap;
            m_Slot.Reserve(n);
            m_Reserved = n;
            m_States = new MotionState[n];
            m_Times = new MotionTime[n];
            m_Handles = new int[n];
            m_Reverse = new bool[n];
            m_Starts = new TMPCharacterKept[n];
            m_Serials = new long[n];
            m_HasStart = new bool[n];
            m_Orders = new long[n];
            m_OrderSerials = new long[n];
            m_OrderOccurrences = new long[n];
            for (int i = 0; i < n; i++)
                m_Handles[i] = -1;
            return true;
        }

        internal override bool IsAlive => m_Slot != null && m_Slot.IsAlive;

        // the components a channel's motion reads — a colour's four (its alpha not written)
        static int Dimension(TMPCharacterChannel channel)
        {
            switch (channel)
            {
                case TMPCharacterChannel.Offset:
                case TMPCharacterChannel.ScaleXY:
                case TMPCharacterChannel.Spread:
                    return 2;
                case TMPCharacterChannel.Color:
                    return 4;
                default:
                    return 1;
            }
        }

        // an Interval stagger's play runs Duration + (n − 1) × Interval for the n characters the text shows now — with Skip
        // Spaces the counted ones, none of them the nominal length: a SetText of this frame is rebuilt here instead of at the
        // canvas update. A text still dirty after it (inactive · outside a canvas) keeps its last text's count — the nominal
        // length then
        internal override float PlayLength(out int count)
        {
            count = 0;
            if (!m_Interval || m_Text == null)
                return -1f;
            if (m_Text.havePropertiesChanged)
                m_Text.ForceMeshUpdate();
            TMP_TextInfo info = m_Text.textInfo;
            if (m_Text.havePropertiesChanged || info == null || info.characterCount <= 0)
                return -1f;
            int n = info.characterCount;
            if (m_Shape.SkipSpaces)
            {
                int counted = 0;
                for (int i = 0; i < n; i++)
                    if (CharacterStagger.Counts(info.characterInfo[i].character))
                        counted++;
                if (counted == 0)
                    return -1f;
                n = counted;
            }
            count = n;
            return m_Infinite ? -1f : CharacterStagger.IntervalLength(m_Duration, m_IntervalSeconds, count);
        }

        internal override void Begin(int record, in BeginContext context)
        {
            if (m_Handles[record] >= 0)
                m_Slot.End(m_Handles[record]);
            Vector4 start = Vector4.zero;
            if (m_Write == MotionWrite.Persist)
            {
                TMPCharacterKept now = m_Slot.Kept(m_Channel);
                if (!m_HasFirst)
                {
                    m_First = now;
                    m_HasFirst = true;
                }
                if (!m_HasStart[record] || m_Serials[record] != context.Serial)
                {
                    m_Starts[record] = now;
                    m_HasStart[record] = true;
                    m_Serials[record] = context.Serial;
                }
                start = now.Value;
            }
            m_Reverse[record] = context.Reverse;
            uint seed = PlayMath.OccurrenceSeed(context.ItemSeed, context.Occurrence);
            m_Evaluator.Begin(ref m_States[record], start, new MotionBegin { Seed = seed, Intensity = context.Intensity, Endless = context.Endless });
            // the play's count, else the nominal one (a free play · a Motion Driver)
            int count = context.Count > 0 ? context.Count : m_Characters;
            bool again = m_Orders[record] > 0 && m_OrderSerials[record] == context.Serial && m_OrderOccurrences[record] == context.Occurrence;
            m_Handles[record] = m_Slot.Open(m_Channel, m_Write, m_Evaluator, m_Stagger, m_Backward, m_Frequency, m_OwnSeeds, in m_Shape,
                m_Interval, m_Duration, m_IntervalSeconds, count, context.Endless, again ? m_Orders[record] : 0);
            if (!again)
            {
                m_Orders[record] = m_Slot.OrderOf(m_Handles[record]);
                m_OrderSerials[record] = context.Serial;
                m_OrderOccurrences[record] = context.Occurrence;
            }
        }

        internal override void Evaluate(int record, in MotionTime time)
        {
            int h = m_Handles[record];
            if (h < 0)
                return;
            m_Times[record] = time;
            m_Slot.Set(h, in m_States[record], in time, m_Gate.Scale(m_Category));
        }

        internal override void End(int record, EndReason reason)
        {
            int h = m_Handles[record];
            m_Handles[record] = -1;
            // a Revert comes to the records that ended earlier in the play too (ItemBinding.End)
            if (m_Write == MotionWrite.Persist && m_Slot != null)
            {
                if (reason == EndReason.Revert)
                {
                    if (m_HasStart[record])
                        m_Slot.Keep(m_Channel, in m_Starts[record]);
                }
                else if (h >= 0 && m_Gate.Scale(m_Category) > 0f)
                {
                    // Completed · Complete: the end · Hold · Aborted: the item's value where it stopped — one value for every character
                    float t = reason == EndReason.Completed || reason == EndReason.Complete ? (m_Reverse[record] ? 0f : 1f) : m_Times[record].T;
                    m_Slot.KeepEnd(h, At(record, t));
                }
            }
            if (h >= 0)
                m_Slot?.End(h);
        }

        Vector4 At(int record, float t)
        {
            m_Evaluator.Evaluate(in m_States[record], new MotionTime(t, m_Times[record].Seconds), out MotionSample sample);
            return sample.Value;
        }

        internal override bool ApplyInitial(in MotionTime time, float intensity)
        {
            if (m_Write != MotionWrite.Persist || m_Slot == null)
                return false;
            TMPCharacterKept now = m_Slot.Kept(m_Channel);
            if (!m_HasFirst)
            {
                m_First = now;
                m_HasFirst = true;
            }
            var state = default(MotionState);
            m_Evaluator.Begin(ref state, now.Value, new MotionBegin { Seed = 0, Intensity = intensity });
            m_Evaluator.Evaluate(in state, in time, out MotionSample sample);
            m_Slot.KeepNew(m_Channel, sample.Value, in m_Shape);
            return true;
        }

        internal override void Restore()
        {
            if (m_Write == MotionWrite.Persist && m_HasFirst && m_Slot != null)
                m_Slot.Keep(m_Channel, in m_First);
            m_HasFirst = false;
            if (m_HasStart != null)
                for (int i = 0; i < m_HasStart.Length; i++)
                    m_HasStart[i] = false;
        }

        internal override void Release()
        {
            if (m_Slot == null)
                return;
            m_Layers.Release(m_Slot, m_Reserved);
            m_Slot = null;
        }
    }
}
