using System.Collections.Generic;
using UnityEngine;

namespace Metronome
{
    internal sealed class GhostPlanets
    {
        private readonly Dictionary<scrPlanet, GhostVisual> replicas = new Dictionary<scrPlanet, GhostVisual>();
        private readonly HashSet<scrPlanet> visible = new HashSet<scrPlanet>();
        private readonly Vector3[] positions = new Vector3[8];
        private readonly int[] ids = new int[8];
        private GhostPath path;
        private PlanetarySystem lastSystem;

        internal void Render(ChartTimeline chart, scrController controller, Transform owner, double previewTime, double pitch, PracticeSettings settings)
        {
            PlanetarySystem system = controller.playerOne?.planetarySystem;
            if (system == null || system.allPlanets == null || settings.GhostOpacity <= 0)
            {
                Hide();
                return;
            }
            if (system != lastSystem)
            {
                Dispose();
                lastSystem = system;
            }
            if (path == null)
                path = new GhostPath(chart, controller.tileSize);

            int count = path.Sample(previewTime, pitch, positions, ids, out float ringRadius);
            visible.Clear();
            for (int i = 0; i < count; i++)
            {
                if (ids[i] >= system.allPlanets.Count)
                    continue;
                scrPlanet source = system.allPlanets[ids[i]];
                if (source == null || source.planetRenderer == null)
                    continue;
                visible.Add(source);
                if (!replicas.TryGetValue(source, out GhostVisual visual))
                    replicas[source] = visual = new GhostVisual(source, owner);
                Vector3 position = positions[i];
                position.z = system.transform.position.z;
                if (!visual.Show(position, i == 0, ringRadius, settings.GhostOpacity, settings.GhostEffects))
                {
                    visual.Dispose();
                    replicas[source] = new GhostVisual(source, owner);
                }
            }
            foreach (var pair in replicas)
                if (!visible.Contains(pair.Key))
                    pair.Value.Hide();
        }

        internal void Hide()
        {
            foreach (GhostVisual visual in replicas.Values)
                visual.Hide();
        }

        internal void ResetPath()
        {
            path = null;
            Hide();
        }

        internal void Dispose()
        {
            foreach (GhostVisual visual in replicas.Values)
                visual.Dispose();
            replicas.Clear();
            visible.Clear();
            path = null;
            lastSystem = null;
        }
    }
}
