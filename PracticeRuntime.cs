using System;
using UnityEngine;
using static Metronome.MetronomeMod;

namespace Metronome
{
    [DefaultExecutionOrder(9000)]
    internal sealed class PracticeRuntime : MonoBehaviour
    {
        private readonly GhostPlanets ghost = new GhostPlanets();
        private readonly MetronomeControl metronomeControl = new MetronomeControl();
        private readonly CountdownOverlay countdown = new CountdownOverlay();
        private MetronomeAudio metronome;
        private scrLevelMaker chartMaker;
        private ChartTimeline chart;
        private double? secondsRemaining;
        private double? nextInterval;
        private bool warnTempoChange;
        private bool warnNextInterval;
        private bool chartDirty = true;
        private bool chartErrorLogged;
        private bool visualErrorLogged;
        private bool controlErrorLogged;

        private void Awake() => metronome = new MetronomeAudio(gameObject);

        internal void Invalidate(scrLevelMaker maker)
        {
            if (chartMaker == maker)
                chartDirty = true;
        }

        private void LateUpdate()
        {
            if (!controlErrorLogged)
            {
                try
                {
                    metronomeControl.Update(ADOBase.editor);
                }
                catch (Exception error)
                {
                    controlErrorLogged = true;
                    metronomeControl.Dispose();
                    Entry.Logger.Error("Metronome control: " + error);
                }
            }

            var controller = ADOBase.controller;
            var conductor = ADOBase.conductor;
            var maker = ADOBase.lm;
            var editor = ADOBase.editor;
            States state = controller != null ? controller.state : States.None;
            bool onTrack = state == States.Countdown || state == States.PlayerControl;
            if (!(Settings.GhostEnabled || Settings.CountdownEnabled || Settings.MetronomeEnabled) ||
                controller == null || conductor == null || conductor.song == null || maker == null ||
                (editor != null && !editor.playMode) || ADOBase.isCLS || ADOBase.isFreeroamScene ||
                (!onTrack && !(Settings.GhostEnabled && state == States.Won)) ||
                (!controller.gameworld && (controller.currFloor == null || !controller.currFloor.freeroam)) ||
                !(conductor.song.pitch > 0) || conductor.dspTimeSong <= 0)
            {
                StopPlayback();
                return;
            }

            if (controller.paused || AudioListener.pause)
            {
                metronome.Stop();
                if (!Settings.GhostEnabled)
                    ghost.Hide();
                countdown.Draw(transform, Settings, secondsRemaining, nextInterval, warnTempoChange, warnNextInterval);
                return;
            }

            if (chartMaker != maker || chartDirty || ChangedFloors(maker))
            {
                chartMaker = maker;
                chartDirty = false;
                visualErrorLogged = false;
                ghost.ResetPath();
                try
                {
                    var level = ADOBase.customLevel;
                    chart = ChartTimeline.Create(maker, conductor.bpm, level != null ? level.levelData?.levelEvents : null);
                    chartErrorLogged = false;
                }
                catch (Exception error)
                {
                    chart = null;
                    if (!chartErrorLogged)
                    {
                        chartErrorLogged = true;
                        Entry.Logger.Error("Chart timeline: " + error);
                    }
                }
            }
            double songPitch = conductor.song.pitch;
            // Use the same chart offset and active input calibration as the game's judgement.
            double chartOrigin = AsyncInputUtils.GetSongPositionAt(conductor, 0);
            double chartTime = (conductor.dspTime - chartOrigin) * songPitch;
            if (chart == null || double.IsInfinity(chartTime) || double.IsNaN(chartTime))
            {
                StopPlayback();
                return;
            }

            double previewLead = chart.PreviewLead(Settings.LeadBeats);
            double previewTime = chartTime + previewLead;
            if (Settings.GhostEnabled && !visualErrorLogged)
            {
                try
                {
                    ghost.Render(chart, controller, transform, previewTime, songPitch, Settings);
                }
                catch (Exception error)
                {
                    visualErrorLogged = true;
                    ghost.Dispose();
                    Entry.Logger.Error("Ghost planets: " + error);
                }
            }
            else
                ghost.Hide();

            secondsRemaining = null;
            nextInterval = null;
            warnTempoChange = false;
            warnNextInterval = false;
            int firstPendingTempo = 0;
            if (onTrack && Settings.CountdownEnabled)
            {
                var playerFloor = Settings.CountdownColorChange && state == States.PlayerControl
                    ? controller.playerOne?.planetarySystem?.chosenPlanet?.currfloor : null;
                firstPendingTempo = chart.FirstPendingTempoChange(chartTime, playerFloor);
                if (chart.TryGetTempoChangeTime(firstPendingTempo, out double marker))
                {
                    secondsRemaining = Math.Max(0, (marker - chartTime) / songPitch);
                    warnTempoChange = ChartTimeline.HasPreviewReached(previewTime, marker);
                    if (chart.TryGetTempoChangeTime(firstPendingTempo + 1, out double nextMarker))
                    {
                        nextInterval = (nextMarker - marker) / songPitch;
                        warnNextInterval = ChartTimeline.HasPreviewReached(previewTime, nextMarker);
                    }
                }
            }
            countdown.Draw(transform, Settings, secondsRemaining, nextInterval, warnTempoChange, warnNextInterval);
            if (onTrack)
                metronome.Update(chart, conductor, chartOrigin, previewLead, firstPendingTempo, Settings);
            else
                metronome.Stop();
        }

        private bool ChangedFloors(scrLevelMaker maker)
        {
            var floors = maker.listFloors;
            return chart != null && (floors == null || floors.Count != chart.Floors.Length ||
                floors[0] != chart.Floors[0] || floors[floors.Count - 1] != chart.Floors[chart.Floors.Length - 1]);
        }

        private void StopPlayback()
        {
            if (chart != null)
            {
                chart = null;
                chartDirty = true;
                ghost.ResetPath();
            }
            secondsRemaining = null;
            nextInterval = null;
            warnTempoChange = false;
            warnNextInterval = false;
            countdown.Draw(transform, Settings, null, null, false, false);
            metronome.Stop();
        }

        internal void ShutDown()
        {
            enabled = false;
            metronomeControl.Dispose();
            ghost.Dispose();
            metronome?.Dispose();
        }
    }
}
