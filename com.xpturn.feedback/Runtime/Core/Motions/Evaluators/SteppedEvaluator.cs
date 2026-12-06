namespace xpTURN.Feedback
{
    // an evaluator read at stepped times: the time floored to the last whole step since the item's start, the inner evaluator's
    // value there — the value holds between boundaries and the end is the inner's own
    internal sealed class SteppedEvaluator : MotionEvaluator
    {
        readonly MotionEvaluator m_Inner;
        readonly long m_Step;

        internal SteppedEvaluator(MotionEvaluator inner, long step)
            : base(inner.Dimension)
        {
            m_Inner = inner;
            m_Step = step;
        }

        internal override MotionWrite Write => m_Inner.Write;

        internal override bool IsInstant => m_Inner.IsInstant;

        internal override float NaturalDuration => m_Inner.NaturalDuration;

        internal override void Evaluate(in MotionState s, in MotionTime time, out MotionSample sample)
        {
            MotionStep.Floor(time.T, time.Seconds, m_Step, out float t, out double seconds);
            m_Inner.Evaluate(in s, new MotionTime(t, seconds), out sample);
        }

        internal override float EvaluateShape(in MotionState s, in MotionTime time)
        {
            MotionStep.Floor(time.T, time.Seconds, m_Step, out float t, out double seconds);
            return m_Inner.EvaluateShape(in s, new MotionTime(t, seconds));
        }
    }
}
