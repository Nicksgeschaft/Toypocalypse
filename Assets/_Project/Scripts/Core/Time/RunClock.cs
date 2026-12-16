using System;

namespace Toypocalypse.Core
{
    /// <summary>
    /// Fixed-step simulation clock of a run. The host advances it with real time and runs one
    /// simulation tick per returned step. Pausing (level-up) stops run time; real time keeps going.
    /// </summary>
    public sealed class RunClock
    {
        private readonly int maxStepsPerFrame;
        private double accumulator;

        public RunClock(int tickRate, int maxStepsPerFrame = 4)
        {
            if (tickRate <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tickRate));
            }

            TickRate = tickRate;
            TickDelta = 1f / tickRate;
            this.maxStepsPerFrame = Math.Max(1, maxStepsPerFrame);
        }

        public int TickRate { get; }

        /// <summary>Seconds per simulation tick.</summary>
        public float TickDelta { get; }

        /// <summary>Number of simulation ticks run so far.</summary>
        public long Tick { get; private set; }

        /// <summary>Run time in seconds (stops while paused). The GDD's 15:00 boss timer reads this.</summary>
        public double RunTime => Tick * (double)TickDelta;

        public bool IsPaused { get; private set; }

        /// <summary>
        /// Interpolation factor between the last two ticks (0..1), for smooth rendering between ticks.
        /// </summary>
        public float Alpha => (float)(accumulator / TickDelta);

        public void SetPaused(bool paused)
        {
            // The accumulator is kept, so interpolation does not jump when the pause ends.
            IsPaused = paused;
        }

        /// <summary>
        /// Adds real time and returns how many ticks to simulate this frame.
        /// Caps catch-up so a hitch does not cause a spiral of long frames.
        /// </summary>
        public int Accumulate(float realDeltaTime)
        {
            if (IsPaused)
            {
                return 0;
            }

            accumulator += realDeltaTime;
            int steps = (int)(accumulator / TickDelta);
            if (steps > maxStepsPerFrame)
            {
                steps = maxStepsPerFrame;
                accumulator = 0d;
            }
            else
            {
                accumulator -= steps * (double)TickDelta;
            }

            return steps;
        }

        /// <summary>Marks one simulation tick as done. Call once per step returned by <see cref="Accumulate"/>.</summary>
        public void CompleteTick()
        {
            Tick++;
        }

        /// <summary>Moves run time forward without simulating (cheat menu "skip time"). Rounds down to whole ticks.</summary>
        public void SkipTime(double seconds)
        {
            if (seconds > 0d)
            {
                Tick += (long)(seconds / TickDelta);
            }
        }
    }
}
