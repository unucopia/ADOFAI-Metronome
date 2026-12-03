using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Metronome
{
    internal sealed class GhostVisual
    {
        private readonly scrPlanet source;
        private readonly GameObject copy;
        private readonly List<RenderPart> parts = new List<RenderPart>();

        internal GhostVisual(scrPlanet source, Transform parent)
        {
            this.source = source;
            // Clone in an inactive hierarchy so Unity never calls Awake or OnEnable on gameplay scripts.
            var staging = new GameObject("Inactive render staging");
            staging.SetActive(false);
            staging.transform.SetParent(parent, false);
            copy = Object.Instantiate(source.gameObject, staging.transform, false);
            copy.name = "Ghost " + source.name;
            copy.SetActive(false);
            foreach (Component component in copy.GetComponentsInChildren<Component>(true))
            {
                if (component != null && !(component is Transform) && !(component is Renderer) &&
                    !(component is MeshFilter) && !(component is ParticleSystem) && !(component is SortingGroup))
                    Object.DestroyImmediate(component);
            }
            foreach (ParticleSystem system in copy.GetComponentsInChildren<ParticleSystem>(true))
            {
                var collision = system.collision;
                collision.enabled = false;
                var trigger = system.trigger;
                trigger.enabled = false;
                var forces = system.externalForces;
                forces.enabled = false;
                var main = system.main;
                main.stopAction = ParticleSystemStopAction.None;
                main.playOnAwake = false;
            }
            AddParts(source.transform, copy.transform);
            copy.transform.SetParent(parent, false);
            Object.Destroy(staging);
        }

        private void AddParts(Transform original, Transform cloned)
        {
            parts.Add(new RenderPart(original, cloned));
            for (int i = 0; i < original.childCount; i++)
                AddParts(original.GetChild(i), cloned.GetChild(i));
        }

        internal bool Show(Vector3 position, bool pivot, float ringRadius, float opacity, bool effects)
        {
            if (source == null || copy == null)
                return false;
            foreach (RenderPart part in parts)
                if (!part.HasSameHierarchy)
                    return false;

            PlanetRenderer appearance = source.planetRenderer;
            bool dormantExtra = source.isExtra && !source.planetarySystem.planetList.Contains(source);
            if (!copy.activeSelf)
                copy.SetActive(true);
            copy.transform.SetPositionAndRotation(position, source.transform.rotation);
            copy.transform.localScale = source.transform.lossyScale;
            foreach (RenderPart part in parts)
                part.Sync(copy.transform, appearance, dormantExtra, pivot, ringRadius, opacity, effects);
            return true;
        }

        internal void Hide()
        {
            if (copy != null && copy.activeSelf)
                copy.SetActive(false);
        }

        internal void Dispose()
        {
            if (copy == null)
                return;
            Hide();
            Object.Destroy(copy);
        }

        private sealed class RenderPart
        {
            private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
            private static readonly int MaterialColor = Shader.PropertyToID("_Color");
            private static readonly int TintColor = Shader.PropertyToID("_TintColor");
            private readonly Transform original;
            private readonly Transform clone;
            private readonly Renderer renderer;
            private readonly Renderer clonedRenderer;
            private readonly ParticleSystem particles;
            private readonly ParticleSystem clonedParticles;
            private readonly MeshFilter filter;
            private readonly MeshFilter clonedFilter;
            private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
            private Vector3[] linePositions;
            private readonly int childCount;

            internal RenderPart(Transform original, Transform clone)
            {
                this.original = original;
                this.clone = clone;
                childCount = original.childCount;
                renderer = original.GetComponent<Renderer>();
                clonedRenderer = clone.GetComponent<Renderer>();
                particles = original.GetComponent<ParticleSystem>();
                clonedParticles = clone.GetComponent<ParticleSystem>();
                filter = original.GetComponent<MeshFilter>();
                clonedFilter = clone.GetComponent<MeshFilter>();
            }

            internal bool HasSameHierarchy => original != null && clone != null && original.childCount == childCount;

            internal void Sync(Transform root, PlanetRenderer appearance, bool dormant, bool pivot, float ringRadius, float opacity, bool effects)
            {
                bool explosion = particles != null && particles == appearance.deathExplosion;
                if (clone != root)
                {
                    clone.localPosition = original.localPosition;
                    clone.localRotation = original.localRotation;
                    clone.localScale = original.localScale;
                    bool active = original.gameObject.activeSelf && !explosion;
                    if (clone.gameObject.activeSelf != active)
                        clone.gameObject.SetActive(active);
                }
                clone.gameObject.layer = original.gameObject.layer;
                if (filter != null && clonedFilter != null)
                    clonedFilter.sharedMesh = filter.sharedMesh;
                if (renderer == null || clonedRenderer == null)
                    return;

                bool ring = renderer == appearance.ring;
                bool glow = renderer == appearance.glow;
                bool basicSkin = (appearance.planetGold == null || !appearance.planetGold.activeSelf) &&
                    (appearance.planetOverseer == null || !appearance.planetOverseer.activeSelf);
                bool revive = dormant && ((basicSkin && appearance.sprite.meshRenderer == renderer) || glow);
                bool effectPart = ring || glow || particles != null || renderer is TrailRenderer;
                clonedRenderer.enabled = !explosion && (effects || !effectPart) && (ring ? pivot : renderer.enabled || revive);
                clonedRenderer.sortingLayerID = renderer.sortingLayerID;
                clonedRenderer.sortingOrder = renderer.sortingOrder;
                clonedRenderer.sharedMaterial = renderer.sharedMaterial;
                renderer.GetPropertyBlock(properties);
                if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                {
                    Material material = renderer.sharedMaterial;
                    if (material != null)
                    {
                        int key = material.HasProperty(BaseColor) ? BaseColor : material.HasProperty(MaterialColor) ? MaterialColor : TintColor;
                        if (material.HasProperty(key))
                            properties.SetColor(key, Fade(properties.HasColor(key) ? properties.GetColor(key) : material.GetColor(key), opacity));
                    }
                }
                clonedRenderer.SetPropertyBlock(properties);

                if (renderer is SpriteRenderer sprite && clonedRenderer is SpriteRenderer spriteCopy)
                {
                    spriteCopy.sprite = sprite.sprite;
                    spriteCopy.color = Fade(sprite.color, opacity);
                    spriteCopy.flipX = sprite.flipX;
                    spriteCopy.flipY = sprite.flipY;
                    spriteCopy.maskInteraction = sprite.maskInteraction;
                }
                if (effects && renderer is LineRenderer line && clonedRenderer is LineRenderer lineCopy)
                {
                    if (ring)
                    {
                        lineCopy.startColor = Fade(line.startColor, opacity);
                        lineCopy.endColor = Fade(line.endColor, opacity);
                    }
                    else
                        lineCopy.colorGradient = Fade(line.colorGradient, opacity);
                    lineCopy.widthMultiplier = line.widthMultiplier;
                    if (linePositions == null || linePositions.Length != line.positionCount)
                        linePositions = new Vector3[line.positionCount];
                    line.GetPositions(linePositions);
                    if (line.useWorldSpace)
                    {
                        Vector3 offset = root.position - appearance.transform.position;
                        for (int i = 0; i < linePositions.Length; i++)
                            linePositions[i] += offset;
                    }
                    lineCopy.positionCount = linePositions.Length;
                    lineCopy.SetPositions(linePositions);
                    if (ring)
                        clone.localScale = Vector3.one * (ringRadius / Mathf.Max(0.001f, root.lossyScale.x));
                }
                if (renderer is TrailRenderer trail && clonedRenderer is TrailRenderer trailCopy)
                {
                    if (!effects && trailCopy.emitting)
                        trailCopy.Clear();
                    trailCopy.emitting = effects && trail.emitting;
                    if (effects)
                        trailCopy.colorGradient = Fade(trail.colorGradient, opacity);
                }
                if (particles != null && clonedParticles != null && !explosion)
                {
                    if (effects)
                        SyncParticles(appearance, dormant, pivot, opacity);
                    else if (clonedParticles.isPlaying || clonedParticles.particleCount > 0)
                        clonedParticles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            private void SyncParticles(PlanetRenderer appearance, bool dormant, bool pivot, float opacity)
            {
                var main = clonedParticles.main;
                var originalMain = particles.main;
                main.startColor = Fade(originalMain.startColor, opacity);
                main.startSize = originalMain.startSize;
                main.startSpeed = originalMain.startSpeed;
                main.simulationSpeed = originalMain.simulationSpeed;
                var colors = clonedParticles.colorOverLifetime;
                var originalColors = particles.colorOverLifetime;
                colors.enabled = originalColors.enabled;
                if (originalColors.enabled)
                    colors.color = originalColors.color;
                var emission = clonedParticles.emission;
                var originalEmission = particles.emission;
                emission.enabled = particles == appearance.coreParticles ? pivot : originalEmission.enabled;
                emission.rateOverTime = originalEmission.rateOverTime;
                emission.rateOverDistance = originalEmission.rateOverDistance;
                if (particles == appearance.tailParticles)
                {
                    var velocity = clonedParticles.velocityOverLifetime;
                    velocity.radial = particles.velocityOverLifetime.radial;
                }
                bool decorative = particles == appearance.coreParticles || particles == appearance.tailParticles || particles == appearance.sparks;
                bool running = particles.isPlaying || (dormant && decorative);
                if (!clone.gameObject.activeInHierarchy)
                    return;
                if (running && !clonedParticles.isPlaying)
                    clonedParticles.Play(false);
                else if (!running && clonedParticles.isPlaying)
                    clonedParticles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }

            private static Color Fade(Color color, float opacity)
            {
                color.a *= opacity;
                return color;
            }

            private static Gradient Fade(Gradient source, float opacity)
            {
                if (source == null || opacity == 1f)
                    return source;
                GradientAlphaKey[] keys = source.alphaKeys;
                for (int i = 0; i < keys.Length; i++)
                    keys[i].alpha *= opacity;
                var result = new Gradient { mode = source.mode };
                result.SetKeys(source.colorKeys, keys);
                return result;
            }

            private static ParticleSystem.MinMaxGradient Fade(ParticleSystem.MinMaxGradient color, float opacity)
            {
                switch (color.mode)
                {
                    case ParticleSystemGradientMode.Color:
                        color.color = Fade(color.color, opacity);
                        break;
                    case ParticleSystemGradientMode.TwoColors:
                        color.colorMin = Fade(color.colorMin, opacity);
                        color.colorMax = Fade(color.colorMax, opacity);
                        break;
                    case ParticleSystemGradientMode.Gradient:
                    case ParticleSystemGradientMode.RandomColor:
                        color.gradient = Fade(color.gradient, opacity);
                        break;
                    case ParticleSystemGradientMode.TwoGradients:
                        color.gradientMin = Fade(color.gradientMin, opacity);
                        color.gradientMax = Fade(color.gradientMax, opacity);
                        break;
                }
                return color;
            }
        }
    }
}
