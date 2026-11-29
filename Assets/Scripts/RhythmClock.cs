using System;
using UnityEngine;

namespace RhythmMilestone
{
    // Interpolate between mixer blocks while staying locked to the audio clock.
    internal sealed class RhythmClock
    {
        double lastDsp, lastFrame, blockSeconds;
        public double Time { get; private set; }

        public void Reset()
        {
            AudioSettings.GetDSPBufferSize(out int samples, out _);
            Reset(AudioSettings.dspTime, UnityEngine.Time.realtimeSinceStartupAsDouble,
                (double)samples / Math.Max(1, AudioSettings.outputSampleRate));
        }

        internal void Reset(double dsp, double frame, double block)
        {
            Time = lastDsp = dsp;
            lastFrame = frame;
            blockSeconds = block;
        }

        public void Sample() => Sample(AudioSettings.dspTime, UnityEngine.Time.realtimeSinceStartupAsDouble);

        internal void Sample(double dsp, double frame)
        {
            double elapsed = frame - lastFrame;
            if (elapsed < 0 || elapsed > .25 || dsp < lastDsp || dsp - lastDsp - elapsed > .25)
            {
                Reset(dsp, frame, blockSeconds);
                return;
            }
            double next = Time + elapsed;
            if (dsp != lastDsp)
            {
                // The latest block began sometime after the previous frame.
                double boundaryAge = Math.Min(elapsed, blockSeconds) * .5;
                double error = dsp + boundaryAge - next;
                next += Math.Clamp(error * .12, -elapsed * .12, elapsed * .12);
            }
            // A stalled mixer must not keep scrolling notes indefinitely.
            Time = Math.Max(Time, Math.Min(next, dsp + blockSeconds));
            lastDsp = dsp;
            lastFrame = frame;
        }
    }
}
