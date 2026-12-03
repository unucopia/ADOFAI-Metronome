using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Metronome
{
    internal sealed class MetronomeAudio
    {
        private const double MinimumLead = 0.025;
        private const double ScheduleAhead = 0.15;
        private readonly GameObject owner;
        private readonly List<Voice> voices = new List<Voice>();
        private AudioClip click;
        private float[] sample;
        private float[] amplifiedSample;
        private float sampleGain = 1f;
        private bool triedLoad;
        private ChartTimeline lastChart;
        private BeatGrid grid;
        private double origin;
        private double pitch;
        private double bpm;
        private int denominator;
        private bool accents;
        private float volume;

        private sealed class Voice
        {
            internal AudioSource Source;
            internal long Step;
            internal double StartsAt;
            internal double BusyUntil;
        }

        internal MetronomeAudio(GameObject owner) => this.owner = owner;

        internal void Update(ChartTimeline chart, scrConductor conductor, double chartOrigin, double previewLead,
            int firstPendingTempo, PracticeSettings settings)
        {
            bool tempoCue = settings.TempoBeatCue && settings.CountdownEnabled && settings.CountdownColorChange;
            if ((!settings.MetronomeEnabled && !tempoCue) || settings.MetronomeVolume <= 0 || AudioListener.pause)
            {
                Stop();
                return;
            }
            if (!triedLoad)
                LoadSample();
            if (click == null)
                return;

            double clock = AudioSettings.dspTime;
            double songPitch = conductor.song.pitch;
            double selectedBpm = settings.MetronomeBpm > 0 ? settings.MetronomeBpm : chart.InitialBpm;
            if (conductor.dspTimeSong <= 0 || !(songPitch > 0))
            {
                Stop();
                return;
            }
            // The audio start moves past the count-in only on charts with a separate countdown.
            double separateCountIn = conductor.separateCountdownTime ? conductor.adjustedCountdownTicks * conductor.crotchetAtStart : 0;
            if (chart != lastChart || Math.Abs(chartOrigin - origin) > 0.00001 || songPitch != pitch ||
                selectedBpm != bpm || settings.MeterNumerator != grid.Meter || settings.MeterDenominator != denominator ||
                settings.MetronomeAccents != accents || settings.MetronomeVolume != volume ||
                Math.Abs(separateCountIn - grid.FirstBeat) > 0.00001)
            {
                Stop();
                lastChart = chart;
                origin = chartOrigin;
                pitch = songPitch;
                bpm = selectedBpm;
                denominator = settings.MeterDenominator;
                accents = settings.MetronomeAccents;
                volume = settings.MetronomeVolume;
                ApplySampleGain(Mathf.Max(1f, volume));
                grid = new BeatGrid(separateCountIn, bpm, settings.MeterNumerator, denominator);
            }

            double chartTime = (conductor.dspTime - origin) * pitch;
            bool PlaysAt(double beatTime) =>
                (settings.MetronomeEnabled && beatTime + ChartTimeline.TimeEpsilon >= chart.FirstPlayableTime &&
                    (!settings.LowCbpmOnly || chart.IsMetronomeBeatInCbpmRange(beatTime))) ||
                (tempoCue && chart.IsTempoCueBeat(beatTime, chartTime, previewLead, firstPendingTempo));

            double safeStart = clock + MinimumLead;
            // Recheck queued clicks after actual hits and let any click already due finish.
            foreach (Voice voice in voices)
            {
                if (voice.StartsAt > safeStart && !PlaysAt(grid.TimeOf(voice.Step)))
                {
                    voice.Source.Stop();
                    voice.StartsAt = voice.BusyUntil = 0;
                }
            }

            double earliest = (safeStart - origin) * pitch;
            if (!tempoCue)
                earliest = Math.Max(chart.FirstPlayableTime, earliest);
            long step = grid.FirstStepAt(earliest);
            double horizon = (clock + ScheduleAhead - origin) * pitch;
            for (int stepCount = 0; stepCount < 128; stepCount++, step++)
            {
                double beatTime = grid.TimeOf(step);
                if (beatTime > horizon || beatTime >= chart.EndTime)
                    return;
                if (PlaysAt(beatTime))
                    Schedule(step, origin + beatTime / pitch, clock, conductor);
            }
        }

        private void Schedule(long step, double dspTime, double now, scrConductor conductor)
        {
            Voice voice = null;
            foreach (Voice candidate in voices)
            {
                if (candidate.BusyUntil <= now)
                    voice ??= candidate;
                else if (candidate.Step == step)
                    return;
            }
            if (voice == null)
            {
                var source = owner.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0;
                source.priority = 32;
                source.clip = click;
                voice = new Voice { Source = source };
                voices.Add(voice);
            }
            voice.Source.outputAudioMixerGroup = conductor.hitSoundGroup;
            BeatAccent accent = accents ? grid.AccentAt(step) : BeatAccent.Weak;
            switch (accent)
            {
                case BeatAccent.Strong:
                    voice.Source.volume = Mathf.Min(volume, 1f);
                    voice.Source.pitch = 1.54f;
                    break;
                case BeatAccent.Secondary:
                    voice.Source.volume = Mathf.Min(volume, 1f) * 0.90f;
                    voice.Source.pitch = 1.20f;
                    break;
                default:
                    voice.Source.volume = Mathf.Min(volume, 1f) * 0.72f;
                    voice.Source.pitch = 0.91f;
                    break;
            }
            voice.Step = step;
            voice.StartsAt = dspTime;
            voice.BusyUntil = dspTime + click.length / voice.Source.pitch;
            voice.Source.PlayScheduled(dspTime);
        }

        private void ApplySampleGain(float gain)
        {
            if (gain == sampleGain)
                return;
            sampleGain = gain;
            if (gain == 1f)
            {
                click.SetData(sample, 0);
                return;
            }

            if (amplifiedSample == null)
                amplifiedSample = new float[sample.Length];
            for (int i = 0; i < sample.Length; i++)
            {
                float amplitude = Mathf.Abs(sample[i] * gain);
                // Compress only the peaks to keep the mechanical click clear at boosted volumes.
                if (amplitude > 0.8f)
                    amplitude = 1f - 0.2f * Mathf.Exp((0.8f - amplitude) / 0.2f);
                amplifiedSample[i] = sample[i] < 0 ? -amplitude : amplitude;
            }
            click.SetData(amplifiedSample, 0);
        }

        internal void Stop()
        {
            if (lastChart == null)
                return;
            lastChart = null;
            foreach (Voice voice in voices)
            {
                voice.Source.Stop();
                voice.StartsAt = voice.BusyUntil = 0;
            }
        }

        internal void Dispose()
        {
            Stop();
            if (click != null)
                UnityEngine.Object.Destroy(click);
        }

        private void LoadSample()
        {
            triedLoad = true;
            try
            {
                string path = Path.Combine(MetronomeMod.Entry.Path, "Assets", "metronome.wav");
                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    // The bundled asset is mono PCM 16-bit WAV with a standard 44-byte header.
                    if (reader.ReadUInt32() != 0x46464952)
                        throw new InvalidDataException("Missing RIFF header.");
                    reader.BaseStream.Position = 8;
                    if (reader.ReadUInt32() != 0x45564157 || reader.ReadUInt32() != 0x20746d66 ||
                        reader.ReadInt32() != 16 || reader.ReadInt16() != 1 || reader.ReadInt16() != 1)
                        throw new InvalidDataException("Expected mono PCM WAV.");
                    int frequency = reader.ReadInt32();
                    reader.BaseStream.Position = 34;
                    if (reader.ReadInt16() != 16 || reader.ReadUInt32() != 0x61746164)
                        throw new InvalidDataException("Expected 16-bit WAV data.");
                    int length = reader.ReadInt32() / 2;
                    if (frequency < 8000 || frequency > 192000 || length < 1 || length > frequency)
                        throw new InvalidDataException("Invalid metronome sample format.");
                    sample = new float[length];
                    for (int i = 0; i < length; i++)
                        sample[i] = reader.ReadInt16() / 32768f;
                    click = AudioClip.Create("Metronome", length, 1, frequency, false);
                    click.SetData(sample, 0);
                }
            }
            catch (Exception error)
            {
                MetronomeMod.Entry.Logger.Error("Assets/metronome.wav: " + error.Message);
            }
        }
    }
}
