using System;
using UnityEngine;
using UnityModManagerNet;

namespace Metronome
{
    public enum PracticeLanguage
    {
        Chinese,
        English
    }

    public enum CountdownPositionMode
    {
        Legacy,
        Default,
        Custom
    }

    public sealed class PracticeSettings : UnityModManager.ModSettings
    {
        internal const float MaxMetronomeVolume = 4f;
        public PracticeLanguage Language;
        public bool GhostEnabled;
        public float LeadBeats = 1f;
        public float GhostOpacity = 0.5f;
        public bool GhostEffects = true;
        public bool CountdownEnabled;
        public float CountdownSize = 54f;
        public float CountdownX = -1f;
        public float CountdownY = -1f;
        public bool CountdownUsesPixels;
        public CountdownPositionMode CountdownPlacement;
        public float Hue;
        public float Saturation;
        public float Value = 1f;
        public bool CountdownColorChange = true;
        public float WarningHue = 0.10f;
        public float WarningSaturation = 0.82f;
        public float WarningValue = 1f;
        public bool TempoBeatCue;
        public bool MetronomeEnabled;
        public bool MetronomeAccents = true;
        public float MetronomeVolume = 1f;
        public bool LowCbpmOnly;
        public int MeterNumerator = 4;
        public int MeterDenominator = 4;
        public double MetronomeBpm;
        public int MetronomeOffsetMs;
        public bool MetronomeFollowBpm;

        internal static readonly int[] Denominators = { 1, 2, 4, 8, 16, 32 };
        internal Color CountdownColor => Color.HSVToRGB(Hue, Saturation, Value);
        internal Color WarningColor => Color.HSVToRGB(WarningHue, WarningSaturation, WarningValue);
        internal Vector2 CountdownPosition => CountdownPlacement == CountdownPositionMode.Default
            ? DefaultCountdownPosition : new Vector2(CountdownX, CountdownY);
        private static Vector2 DefaultCountdownPosition => new Vector2(Mathf.Round(Screen.width * (1280f / 2560f)),
            Mathf.Round(Screen.height * (325f / 1440f)));

        public override void Save(UnityModManager.ModEntry entry) => Save(this, entry);

        internal void Normalize()
        {
            if (Language != PracticeLanguage.English)
                Language = PracticeLanguage.Chinese;
            LeadBeats = IsFinite(LeadBeats) ? Mathf.Max(0.01f, LeadBeats) : 1f;
            GhostOpacity = Clamp(GhostOpacity, 0f, 1f, 0.5f);
            CountdownSize = Clamp(CountdownSize, 12f, 160f, 54f);
            if (!CountdownUsesPixels && Hue == 0.13f && Saturation == 0.15f && Value == 1f)
                Hue = Saturation = 0;
            if (CountdownPlacement == CountdownPositionMode.Legacy)
            {
                bool startsWithPreset = CountdownX < 0 && CountdownY < 0 || CountdownUsesPixels && CountdownX == 1280 && CountdownY == 325;
                CountdownPlacement = startsWithPreset ? CountdownPositionMode.Default : CountdownPositionMode.Custom;
            }
            EnsurePixelCoordinates();
            if (CountdownUsesPixels)
            {
                Vector2 preset = DefaultCountdownPosition;
                CountdownX = IsFinite(CountdownX) ? Mathf.Max(0, CountdownX) : preset.x;
                CountdownY = IsFinite(CountdownY) ? Mathf.Max(0, CountdownY) : preset.y;
            }
            Hue = Clamp(Hue, 0f, 1f, 0f);
            Saturation = Clamp(Saturation, 0f, 1f, 0f);
            Value = Clamp(Value, 0f, 1f, 1f);
            WarningHue = Clamp(WarningHue, 0f, 1f, 0.10f);
            WarningSaturation = Clamp(WarningSaturation, 0f, 1f, 0.82f);
            WarningValue = Clamp(WarningValue, 0f, 1f, 1f);
            MetronomeVolume = Clamp(MetronomeVolume, 0, MaxMetronomeVolume, 1f);
            MeterNumerator = Mathf.Clamp(MeterNumerator, 1, 32);
            if (Array.IndexOf(Denominators, MeterDenominator) < 0)
                MeterDenominator = 4;
            if (!IsBpm(MetronomeBpm))
                MetronomeBpm = 0;
        }

        internal void EnsurePixelCoordinates()
        {
            if (CountdownUsesPixels || Screen.width <= 0 || Screen.height <= 0)
                return;
            Vector2 preset = DefaultCountdownPosition;
            CountdownX = CountdownX >= 0 ? Mathf.Round(Mathf.Clamp01(CountdownX) * Screen.width) : preset.x;
            CountdownY = CountdownY >= 0 ? Mathf.Round(Mathf.Clamp01(CountdownY) * Screen.height) : preset.y;
            CountdownUsesPixels = true;
        }

        internal static bool IsBpm(double bpm) => bpm >= 1 && bpm <= 2000;

        internal static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static float Clamp(float value, float min, float max, float fallback) =>
            float.IsNaN(value) ? fallback : Mathf.Clamp(value, min, max);
    }
}
