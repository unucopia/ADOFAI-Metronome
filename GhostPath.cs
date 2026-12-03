using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Metronome
{
    internal sealed class GhostPath
    {
        private const int MaxPlanets = 8;
        private const double Pi = Math.PI;
        private readonly ChartTimeline chart;
        private readonly int[] planetOrder;
        private readonly Vector3[] pivots;
        private readonly float tileSize;

        internal GhostPath(ChartTimeline chart, float tileSize)
        {
            this.chart = chart;
            this.tileSize = tileSize;
            scrFloor[] floors = chart.Floors;
            planetOrder = new int[floors.Length * MaxPlanets];
            pivots = new Vector3[floors.Length];
            var active = new List<int> { 0, 1 };
            var available = new List<int> { 2, 3, 4, 5, 6, 7 };
            int chosen = 0;
            pivots[0] = floors[0].startPos;
            for (int i = 0; i < floors.Length; i++)
            {
                scrFloor floor = floors[i];
                if (i > 0)
                {
                    scrFloor previous = floors[i - 1];
                    double direction = previous.exitangle;
                    if (floor.midSpin && Count(floor) > 2)
                        direction += InverseAngle(Count(floor)) * TurnSign(floor);
                    pivots[i] = pivots[i - 1] + Direction(direction) * (tileSize * (floor.radiusScale + previous.holdDistance));
                }
                int count = Count(floor);
                int pivot = active.IndexOf(chosen);
                int shift = floor.midSpin && count > 2 ? -1 : 1;
                int landing = i == 0 ? chosen : active[(pivot + active.Count + shift) % active.Count];
                int removeCount = active.Count - count;
                for (int j = 1; j <= removeCount; j++)
                {
                    int removed = active[(pivot - j + active.Count) % active.Count];
                    available.Insert(j - 1, removed);
                }
                if (removeCount > 0)
                    active.RemoveAll(id => available.Contains(id));
                while (active.Count < count)
                {
                    active.Insert(active.IndexOf(chosen), available[0]);
                    available.RemoveAt(0);
                }
                if (!active.Contains(landing))
                    landing = active[(active.IndexOf(chosen) + count + shift) % count];
                chosen = landing;
                pivot = active.IndexOf(chosen);
                for (int j = 0; j < active.Count; j++)
                    planetOrder[i * MaxPlanets + j] = active[(pivot + j) % active.Count];
            }
        }

        internal int Sample(double time, double pitch, Vector3[] positions, int[] ids, out float ringRadius)
        {
            int index = chart.FloorAt(time);
            scrFloor floor = chart.Floors[index];
            scrFloor next = index + 1 < chart.Floors.Length ? chart.Floors[index + 1] : null;
            scrFloor previous = index > 0 ? chart.Floors[index - 1] : floor;
            int count = Count(floor);
            float turn = TurnSign(floor);
            float fraction = next != null && next.entryTime > floor.entryTime
                ? (float)((time - floor.entryTime) / (next.entryTime - floor.entryTime)) : 0;
            float eased = EaseFraction(Mathf.Clamp01(fraction), floor);

            Vector3 pivot = floor.stickToFloor ? floor.transform.position : pivots[index];
            float radius = tileSize * (next == null ? floor.radiusScale : Mathf.Lerp(floor.radiusScale, next.radiusScale, eased));
            ringRadius = tileSize * (next == null ? floor.radiusScale : next.radiusScale);
            double angle = floor.entryangle + turn * InverseAngle(count);
            float ending = 0;
            if (index == 0 && next != null)
                angle = floor.exitangle + turn * Pi * (time - next.entryTime) * chart.InitialBpm * floor.speed / 60.0;
            else if (next != null && floor.extraBeats > 0 && !floor.freeroam)
                angle = floor.exitangle - turn * Pi * (floor.extraBeats + floor.angleLength / Pi) * (1.0 - eased);
            else
            {
                if (previous.midSpin && count > 2)
                    angle -= 2 * InverseAngle(Count(previous)) * TurnSign(previous);
                if (next != null)
                    angle += turn * floor.angleLength * eased;
                else
                {
                    double elapsed = Math.Max(0, time - floor.entryTime);
                    angle += turn * Pi * elapsed * chart.InitialBpm * floor.speed / 60.0;
                    ending = Mathf.Sin(Mathf.PI * 0.5f * Mathf.Clamp01((float)(elapsed / (pitch * 0.3))));
                }
            }

            if (floor.stickToFloor)
                angle -= (floor.transform.rotation.eulerAngles.z - floor.startRot.z) * Mathf.Deg2Rad;

            Vector3 bob = Vector3.zero;
            if (next != null && floor.holdLength >= 0)
            {
                Vector3 destination = next.stickToFloor ? next.transform.position : pivots[index + 1];
                Vector3 landingPivot = destination - Direction(floor.exitangle) * (tileSize * next.radiusScale);
                pivot = Vector3.LerpUnclamped(pivot, landingPivot, eased);
                if (floor.holdDistance > 0)
                    bob = Vector3.one * (tileSize * 0.1f * (float)Math.Sin(angle - floor.exitangle));
            }
            else if (floor.freeroam && next != null)
            {
                // Free-roam inputs choose the route. Preview the timed route between its two chart anchors.
                Vector3 destination = next.stickToFloor ? next.transform.position : pivots[index + 1];
                pivot = Vector3.Lerp(pivot, destination - Direction(floor.exitangle) * radius, eased);
                angle += turn * Pi * floor.extraBeats * eased;
            }

            float formation = count;
            if (next != null && Count(next) > count)
                formation = Mathf.Lerp(count, Count(next), fraction);
            else if (Count(previous) > count && index > 0)
                formation = Mathf.Lerp(Count(previous), count, fraction);
            positions[0] = pivot + bob;
            double adjacentAngle = count > 2 ? angle + turn * InverseAngle(formation - 1) * ending : angle;
            positions[1] = pivot + Direction(adjacentAngle) * radius;
            if (count > 2)
            {
                double formationRadius = radius / (2 * Math.Sin(Pi / formation));
                double orbitRadius = formationRadius * (1 - ending) + radius * ending;
                double centerAngle = angle - turn * InverseAngle(formation) / 2;
                Vector3 center = pivot + Direction(centerAngle) * (float)(formationRadius * (1 - ending));
                double orbitCount = formation - ending;
                for (int j = 2; j < count; j++)
                {
                    double planetAngle = centerAngle * (1 - ending) + angle * ending - turn * 2 * Pi * (j + orbitCount / 2) / orbitCount;
                    positions[j] = center + Direction(planetAngle) * (float)orbitRadius;
                }
            }
            for (int i = 0; i < count; i++)
                ids[i] = planetOrder[index * MaxPlanets + i];
            return count;
        }

        private static float EaseFraction(float fraction, scrFloor floor)
        {
            if (floor.planetEase == Ease.Linear || floor.planetEaseParts <= 0 || fraction == 1)
                return fraction;
            float point = fraction * floor.planetEaseParts;
            int part = (int)point;
            float t = point - part;
            bool mirror = part % 2 != 0 && floor.planetEasePartBehavior == EasePartBehavior.Mirror;
            float eased = mirror ? 1 - DOVirtual.EasedValue(0, 1, 1 - t, floor.planetEase) :
                DOVirtual.EasedValue(0, 1, t, floor.planetEase);
            return (part + eased) / floor.planetEaseParts;
        }

        private static int Count(scrFloor floor) => Mathf.Clamp(floor.numPlanets, 2, MaxPlanets);
        private static double InverseAngle(double planets) => Pi * (planets - 2) / planets;
        private static float TurnSign(scrFloor floor) => floor.isCCW ? -1 : 1;
        private static Vector3 Direction(double angle) => new Vector3((float)Math.Sin(angle), (float)Math.Cos(angle), 0);
    }
}
