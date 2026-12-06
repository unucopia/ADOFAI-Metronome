using System;
using System.Collections.Generic;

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
        private readonly TempoSection[] sections;
        internal double FirstBeat { get; }
        internal int Meter { get; }

        private readonly struct TempoSection
        {
            internal readonly double Time;
            internal readonly double Step;
            internal readonly double StepDuration;

            internal TempoSection(double time, double step, double stepDuration)
            {
                Time = time;
                Step = step;
                StepDuration = stepDuration;
            }
        }

        internal BeatGrid(double firstBeat, double bpm, int meter, int noteValue,
            IReadOnlyList<ChartTimeline.TempoChange> changes, double chartToSongTime)
        {
            FirstBeat = firstBeat;
            Meter = meter;
            // Compound meters use groups of three. Other meters split into two groups if they have a secondary accent.
            groupBeats = meter < 4 ? meter : meter % 3 == 0 ? 3 : (meter + 1) / 2;

            double secondsPerStepAtOneBpm = 240.0 / noteValue;
            var mapped = new List<TempoSection> { new TempoSection(firstBeat, 0, secondsPerStepAtOneBpm / bpm) };
            if (changes != null)
            {
                foreach (ChartTimeline.TempoChange change in changes)
                {
                    double time = change.Time + chartToSongTime;
                    double stepDuration = secondsPerStepAtOneBpm / change.Bpm;
                    if (time <= firstBeat)
                    {
                        mapped[0] = new TempoSection(firstBeat, 0, stepDuration);
                        continue;
                    }

                    // Carry fractional steps through a tempo change to preserve beat and accent order.
                    TempoSection previous = mapped[mapped.Count - 1];
                    double step = previous.Step + (time - previous.Time) / previous.StepDuration;
                    mapped.Add(new TempoSection(time, step, stepDuration));
                }
            }
            sections = mapped.ToArray();
        }

        internal long FirstStepAt(double time)
        {
            TempoSection section = SectionAt(time, byStep: false);
            double step = section.Step + (time - section.Time) / section.StepDuration;
            return Math.Max(0L, (long)Math.Ceiling(step - 1e-8));
        }

        internal double TimeOf(long step)
        {
            TempoSection section = SectionAt(step, byStep: true);
            return section.Time + (step - section.Step) * section.StepDuration;
        }

        private TempoSection SectionAt(double position, bool byStep)
        {
            int first = 0;
            int last = sections.Length;
            while (first + 1 < last)
            {
                int middle = first + (last - first) / 2;
                double start = byStep ? sections[middle].Step : sections[middle].Time;
                if (start <= position)
                    first = middle;
                else
                    last = middle;
            }
            return sections[first];
        }

        internal BeatAccent AccentAt(long step)
        {
            long beat = step % Meter;
            if (beat == 0)
                return BeatAccent.Strong;
            return beat % groupBeats == 0 ? BeatAccent.Secondary : BeatAccent.Weak;
        }
    }
}
