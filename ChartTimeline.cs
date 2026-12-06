using System;
using System.Collections.Generic;
using ADOFAI;

namespace Metronome
{
    internal sealed class ChartTimeline
    {
        internal const double TimeEpsilon = 0.00001;
        private readonly double[] times;
        private readonly TempoChange[] tempoChanges;
        internal scrFloor[] Floors { get; }
        internal IReadOnlyList<TempoChange> TempoChanges => tempoChanges;
        internal double InitialBpm { get; }
        internal double FirstPlayableTime => times[1];
        internal double EndTime => times[times.Length - 1];

        internal readonly struct TempoChange
        {
            internal readonly double Time;
            internal readonly int Floor;
            internal readonly double Bpm;

            internal TempoChange(double time, int floor, double bpm)
            {
                Time = time;
                Floor = floor;
                Bpm = bpm;
            }
        }

        private ChartTimeline(List<scrFloor> floors, double initialBpm, List<LevelEvent> events)
        {
            Floors = floors.ToArray();
            InitialBpm = initialBpm;
            times = new double[Floors.Length];
            for (int i = 0; i < Floors.Length; i++)
                times[i] = Floors[i].entryTime;
            tempoChanges = FindTempoChanges(events);
        }

        internal static ChartTimeline Create(scrLevelMaker maker, double bpm, List<LevelEvent> events)
        {
            List<scrFloor> floors = maker.listFloors;
            if (floors == null || floors.Count < 2 || !(bpm > 0) || double.IsInfinity(bpm))
                return null;
            if (floors[0] == null || floors[floors.Count - 1] == null ||
                !(floors[floors.Count - 1].entryTime > floors[0].entryTime) ||
                double.IsInfinity(floors[floors.Count - 1].entryTime))
                return null;
            for (int i = 1; i < floors.Count; i++)
                if (floors[i] == null || !(floors[i].entryTime + TimeEpsilon >= floors[i - 1].entryTime))
                    return null;
            return new ChartTimeline(floors, bpm, events);
        }

        internal int FloorAt(double time) => Math.Max(0, UpperBound(times, time + 1e-8) - 1);

        internal double PreviewLead(double leadBeats) => leadBeats * 60.0 / InitialBpm;

        internal int FirstPendingTempoChange(double time, scrFloor playerFloor)
        {
            int floor = playerFloor != null ? playerFloor.seqID : -1;
            if (floor < 0 || floor >= Floors.Length || Floors[floor] != playerFloor)
                return FirstTempoChangeAfter(time + TimeEpsilon);
            return FirstTempoChangeAfter(time + TimeEpsilon, floor);
        }

        private int FirstTempoChangeAfter(double time, int playerFloor = -1)
        {
            // A tile-entry change is crossed on landing, even for an early or late hit.
            double timeOnFloor = playerFloor < 0 ? time : Math.Max(time, times[playerFloor] + TimeEpsilon);
            int first = 0;
            int last = tempoChanges.Length;
            while (first < last)
            {
                int middle = first + (last - first) / 2;
                TempoChange change = tempoChanges[middle];
                bool passed = playerFloor < 0
                    ? change.Time <= time
                    : change.Floor < playerFloor || (change.Floor == playerFloor && change.Time <= timeOnFloor);
                if (passed)
                    first = middle + 1;
                else
                    last = middle;
            }
            return first;
        }

        internal bool TryGetTempoChangeTime(int index, out double time)
        {
            bool found = index >= 0 && index < tempoChanges.Length;
            time = found ? tempoChanges[index].Time : 0;
            return found;
        }

        internal static bool HasPreviewReached(double previewTime, double tempoTime) => previewTime + TimeEpsilon >= tempoTime;

        internal bool IsTempoCueBeat(double beatTime, double chartTime, double previewLead, int firstPending)
        {
            if (!TryGetTempoChangeTime(firstPending, out double next))
                return false;
            // Keep cueing a late hit while the player is still on the preceding tile.
            if (next <= chartTime + TimeEpsilon)
                return true;
            int nextAtBeat = Math.Max(firstPending, FirstTempoChangeAfter(beatTime - TimeEpsilon));
            return TryGetTempoChangeTime(nextAtBeat, out double tempoTime) && HasPreviewReached(beatTime + previewLead, tempoTime);
        }

        internal bool IsMetronomeBeatInCbpmRange(double time)
        {
            // A beat at the transition can be the last beat of the previous audible interval.
            return AtOrBelowInitialCbpm(time) || AtOrBelowInitialCbpm(time - TimeEpsilon);
        }

        private bool AtOrBelowInitialCbpm(double time)
        {
            int floor = FloorAt(time);
            return floor > 0 && floor + 1 < times.Length &&
                times[floor + 1] - times[floor] >= 60.0 / InitialBpm - TimeEpsilon;
        }

        private TempoChange[] FindTempoChanges(List<LevelEvent> events)
        {
            var byFloor = new Dictionary<int, List<LevelEvent>>();
            if (events != null)
            {
                foreach (LevelEvent levelEvent in events)
                {
                    if (!levelEvent.active || levelEvent.eventType != LevelEventType.SetSpeed ||
                        levelEvent.floor < 0 || levelEvent.floor >= Floors.Length)
                        continue;
                    if (!byFloor.TryGetValue(levelEvent.floor, out var list))
                        byFloor.Add(levelEvent.floor, list = new List<LevelEvent>());
                    list.Add(levelEvent);
                }
            }

            var changes = new List<TempoChange>();
            double bpm = InitialBpm;
            for (int i = 0; i < Floors.Length; i++)
            {
                if (!byFloor.TryGetValue(i, out var changesOnFloor))
                {
                    // Built-in levels store BPM changes directly on their tiles.
                    if (events == null)
                    {
                        double tileBpm = InitialBpm * Floors[i].speed;
                        if (tileBpm > 0 && !double.IsInfinity(tileBpm))
                        {
                            if (Changed(bpm, tileBpm))
                                AddChange(changes, times[i], i, tileBpm);
                            bpm = tileBpm;
                        }
                    }
                    continue;
                }

                // The game stores an averaged speed on tiles with an angle-offset SetSpeed.
                // Reconstruct the event times from the original successive angular spans.
                var byAngle = new SortedDictionary<float, List<LevelEvent>>();
                foreach (LevelEvent speed in changesOnFloor)
                {
                    float angle = speed.GetFloat("angleOffset");
                    if (float.IsNaN(angle) || float.IsInfinity(angle))
                        continue;
                    if (!byAngle.TryGetValue(angle, out var list))
                        byAngle.Add(angle, list = new List<LevelEvent>());
                    list.Add(speed);
                }
                double at = times[i];
                double fromAngle = 0;
                double end = i + 1 < times.Length ? times[i + 1] : at;
                foreach (var point in byAngle)
                {
                    double angle = Math.Max(0, point.Key);
                    at += (angle - fromAngle) / 180.0 * 60.0 / bpm;
                    fromAngle = angle;
                    double next = bpm;
                    foreach (LevelEvent speed in point.Value)
                        next = (SpeedType)speed["speedType"] == SpeedType.Bpm
                            ? speed.GetFloat("beatsPerMinute") : next * speed.GetFloat("bpmMultiplier");
                    if (!(next > 0) || double.IsInfinity(next))
                        continue;
                    if (Changed(bpm, next))
                        AddChange(changes, Math.Min(at, end), i, next);
                    bpm = next;
                }
            }
            return changes.ToArray();
        }

        private static bool Changed(double previous, double current) => Math.Abs(previous - current) > 0.0001;

        private static void AddChange(List<TempoChange> changes, double time, int floor, double bpm)
        {
            int last = changes.Count - 1;
            if (last < 0 || time - changes[last].Time > TimeEpsilon)
                changes.Add(new TempoChange(time, floor, bpm));
            else
                changes[last] = new TempoChange(changes[last].Time, floor, bpm);
        }

        private static int UpperBound(double[] points, double time)
        {
            int first = 0;
            int last = points.Length;
            while (first < last)
            {
                int middle = first + (last - first) / 2;
                if (points[middle] <= time)
                    first = middle + 1;
                else
                    last = middle;
            }
            return first;
        }
    }
}
