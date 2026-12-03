using System;

namespace Metronome
{
    internal enum BeatAccent
    {
        Weak,
        Secondary,
        Strong
    }

    internal readonly struct BeatGrid
    {
        private readonly int groupBeats;
        internal double FirstBeat { get; }
        internal double StepDuration { get; }
        internal int Meter { get; }

        internal BeatGrid(double firstBeat, double bpm, int meter, int noteValue)
        {
            FirstBeat = firstBeat;
            StepDuration = 60.0 / bpm * 4 / noteValue;
            Meter = meter;
            // Compound meters use groups of three. Other meters split into two groups if they have a secondary accent.
            groupBeats = meter < 4 ? meter : meter % 3 == 0 ? 3 : (meter + 1) / 2;
        }

        internal long FirstStepAt(double chartTime) => Math.Max(0L,
            (long)Math.Ceiling((chartTime - FirstBeat) / StepDuration - 1e-8));

        internal double TimeOf(long step) => FirstBeat + step * StepDuration;

        internal BeatAccent AccentAt(long step)
        {
            long beat = step % Meter;
            if (beat == 0)
                return BeatAccent.Strong;
            return beat % groupBeats == 0 ? BeatAccent.Secondary : BeatAccent.Weak;
        }
    }
}
