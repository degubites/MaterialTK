using System;

namespace Ceui.Runtime
{
    public enum UiScrollState
    {
        Idle,
        Dragging,
        Ballistic,
        SpringBack,
        Programmatic,
        ScrollbarDragging,
    }

    internal static class ScrollPhysics
    {
        internal static double ApplyDrag(double offset, double pointerDelta, double min, double max, double viewport)
        {
            if (pointerDelta == 0 || viewport <= 0 || (offset >= min && offset <= max))
                return pointerDelta;

            var overshoot = Math.Max(min - offset, offset - max);
            var magnitude = Math.Abs(pointerDelta);
            var easing = (offset < min && pointerDelta < 0) || (offset > max && pointerDelta > 0);
            var fraction = (overshoot - (easing ? magnitude : 0)) / viewport;
            var gamma = PilotTokens.DragResistance * Math.Pow(1 - fraction, 2);
            if (gamma == 0)
                return 0;

            var untilLimit = overshoot / gamma;
            var applied = magnitude < untilLimit ? magnitude * gamma : overshoot + magnitude - untilLimit;
            return Math.Sign(pointerDelta) * applied;
        }

        internal static double CarriedMomentum(double velocity) =>
            Math.Sign(velocity) * Math.Min(0.000816 * Math.Pow(Math.Abs(velocity), 1.967), 40000);
    }

    internal sealed class ElasticMotion
    {
        private static readonly double Decay = Math.Log(PilotTokens.BallisticDecay);
        private readonly double initialOffset;
        private readonly double initialVelocity;
        private readonly double distanceTolerance;
        private readonly double velocityTolerance;
        private readonly double springAt;
        private readonly double springTarget;
        private readonly double springStart;
        private readonly double springVelocity;

        internal ElasticMotion(double offset, double velocity, double min, double max, double dpr)
        {
            initialOffset = offset;
            initialVelocity = velocity;
            distanceTolerance = PilotTokens.ToleranceDistance / dpr;
            velocityTolerance = distanceTolerance / (PilotTokens.ToleranceWindowMs / 1000d);

            if (offset < min || offset > max)
            {
                springAt = 0;
                springTarget = Math.Min(Math.Max(offset, min), max);
                springStart = offset;
                springVelocity = velocity;
                return;
            }

            var final = offset - velocity / Decay;
            springTarget = velocity < 0 ? min : max;
            if ((velocity < 0 && final < min) || (velocity > 0 && final > max))
            {
                springAt = Math.Log(1 + (springTarget - offset) * Decay / velocity) / Decay;
                springStart = springTarget;
                springVelocity = Math.Min(velocity * Math.Exp(Decay * springAt), PilotTokens.SpringTransferCap);
            }
            else
            {
                springAt = double.PositiveInfinity;
                springStart = springTarget;
            }
        }

        internal ScrollSample At(double time)
        {
            if (time >= springAt)
                return SampleSpring(time - springAt);

            var factor = Math.Exp(Decay * time);
            var velocity = initialVelocity * factor;
            var offset = initialOffset + initialVelocity * (factor - 1) / Decay;
            return new ScrollSample(offset, velocity, UiScrollState.Ballistic, Math.Abs(velocity) < velocityTolerance);
        }

        private ScrollSample SampleSpring(double time)
        {
            var frequency = Math.Sqrt(PilotTokens.SpringStiffness / PilotTokens.SpringMass);
            var ratio = PilotTokens.SpringDampingRatio;
            var radical = Math.Sqrt(ratio * ratio - 1);
            var slow = frequency * (-ratio + radical);
            var fast = frequency * (-ratio - radical);
            var y0 = springStart - springTarget;
            var slowPart = (springVelocity - fast * y0) / (slow - fast) * Math.Exp(slow * time);
            var fastPart = (y0 - (springVelocity - fast * y0) / (slow - fast)) * Math.Exp(fast * time);
            var displacement = slowPart + fastPart;
            var speed = slow * slowPart + fast * fastPart;
            var done = Math.Abs(displacement) < distanceTolerance && Math.Abs(speed) < velocityTolerance;
            return new ScrollSample(done ? springTarget : springTarget + displacement, speed, UiScrollState.SpringBack, done);
        }
    }

    internal readonly struct ScrollSample
    {
        internal ScrollSample(double offset, double velocity, UiScrollState state, bool done)
        {
            Offset = offset;
            Velocity = velocity;
            State = state;
            Done = done;
        }

        internal double Offset { get; }
        internal double Velocity { get; }
        internal UiScrollState State { get; }
        internal bool Done { get; }
    }
}
