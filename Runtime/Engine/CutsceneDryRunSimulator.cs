using System;
using System.Collections.Generic;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Data;
using CutsceneDirector.Runtime.Timeline;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Engine
{
    /// <summary>
    /// Single step recorded during an EditMode dry-run simulation.
    /// </summary>
    public readonly struct CutsceneSimulationStep
    {
        public readonly double Time;
        public readonly string Category;
        public readonly string Description;

        public CutsceneSimulationStep(double time, string category, string description)
        {
            Time = time;
            Category = category ?? string.Empty;
            Description = description ?? string.Empty;
        }
    }

    /// <summary>
    /// Deterministic report returned by <see cref="CutsceneDryRunSimulator"/>.
    /// </summary>
    public sealed class CutsceneSimulationReport
    {
        public string CutsceneId { get; }
        public double Duration { get; }
        public bool SkipAttempted { get; set; }
        public double SkipAttemptTime { get; set; }
        public bool SkipAllowed { get; set; }
        public string SkipOutcome { get; set; }
        public double SkipLandingTime { get; set; }
        public List<CutsceneSimulationStep> Steps { get; } = new List<CutsceneSimulationStep>();
        public List<string> Warnings { get; } = new List<string>();

        public CutsceneSimulationReport(string cutsceneId, double duration)
        {
            CutsceneId = cutsceneId ?? string.Empty;
            Duration = duration;
        }
    }

    /// <summary>
    /// EditMode simulator that evaluates markers, jumps, skip locks, checkpoints, and skip-aware events
    /// without entering Play Mode.
    /// </summary>
    public static class CutsceneDryRunSimulator
    {
        public static CutsceneSimulationReport Simulate(
            CutsceneAsset asset,
            bool simulateSkip = false,
            double skipAtTime = 0.0)
        {
            if (asset == null)
            {
                var empty = new CutsceneSimulationReport("NullAsset", 0.0);
                empty.Warnings.Add("CutsceneAsset is null.");
                return empty;
            }

            return Simulate(
                asset.GetEffectiveCutsceneId(),
                asset.Timeline,
                asset.SkipMode,
                asset.SkipTarget,
                simulateSkip,
                skipAtTime);
        }

        public static CutsceneSimulationReport Simulate(
            string cutsceneId,
            TimelineAsset timeline,
            CutsceneSkipMode skipMode,
            CutsceneSkipTarget skipTarget,
            bool simulateSkip = false,
            double skipAtTime = 0.0)
        {
            if (timeline == null)
            {
                var empty = new CutsceneSimulationReport(cutsceneId, 0.0);
                empty.Warnings.Add("TimelineAsset is not assigned.");
                return empty;
            }

            CutsceneTimelineIndex index = CutsceneTimelineIndex.Build(timeline);
            var report = new CutsceneSimulationReport(cutsceneId, index.Duration);

            foreach (CutsceneTimeRange lockRange in index.SkipLocks)
            {
                report.Steps.Add(new CutsceneSimulationStep(
                    lockRange.Start,
                    "SkipLock",
                    $"Non-skippable [{lockRange.Start:0.00}s -> {lockRange.End:0.00}s]: {lockRange.Reason}"));
            }

            foreach (double cp in index.Checkpoints)
            {
                report.Steps.Add(new CutsceneSimulationStep(cp, "Checkpoint", $"Skip checkpoint at {cp:0.00}s"));
            }

            foreach (KeyValuePair<string, double> label in index.Labels)
            {
                report.Steps.Add(new CutsceneSimulationStep(label.Value, "Label", $"Label '{label.Key}'"));
            }

            foreach (WaitForSignalMarker wait in index.WaitMarkers)
            {
                string timeoutText = wait.TimeoutSeconds > 0f ? $", timeout={wait.TimeoutSeconds:0.00}s" : string.Empty;
                report.Steps.Add(new CutsceneSimulationStep(wait.time, "WaitSignal", $"Pause for signal '{wait.SignalId}'{timeoutText}"));
            }

            foreach (JumpToLabelMarker jump in index.JumpMarkers)
            {
                if (index.TryGetLabelTime(jump.TargetLabel, out double targetTime))
                {
                    report.Steps.Add(new CutsceneSimulationStep(
                        jump.time,
                        "Jump",
                        $"Jump to '{jump.TargetLabel}' ({targetTime:0.00}s, maxJumps={jump.MaxJumpCount})"));
                }
                else
                {
                    report.Warnings.Add($"JumpToLabelMarker at {jump.time:0.00}s references missing label '{jump.TargetLabel}'.");
                }
            }

            foreach (CutsceneSkipActionEntry action in index.SkipActions)
            {
                report.Steps.Add(new CutsceneSimulationStep(
                    action.Time,
                    "Action",
                    $"{action.DisplayName} ({action.Policy})"));
            }

            report.Steps.Sort((a, b) => a.Time.CompareTo(b.Time));

            if (simulateSkip)
            {
                report.SkipAttempted = true;
                report.SkipAttemptTime = Math.Max(0.0, Math.Min(skipAtTime, index.Duration));

                CutsceneSkipController.SkipResolution res = CutsceneSkipController.EvaluateSkip(
                    index,
                    skipMode,
                    skipTarget,
                    report.SkipAttemptTime);

                report.SkipAllowed = res.Allowed;
                report.SkipLandingTime = res.TargetTime;

                if (!res.Allowed)
                {
                    report.SkipOutcome = $"Blocked: {res.BlockedReason}";
                }
                else
                {
                    int execCount = res.ActionsToExecute != null ? res.ActionsToExecute.Count : 0;
                    report.SkipOutcome = res.ReachesEnd
                        ? $"Allowed -> End ({res.TargetTime:0.00}s), ExecuteOnSkip actions: {execCount}"
                        : $"Allowed -> Checkpoint ({res.TargetTime:0.00}s), ExecuteOnSkip actions: {execCount}";

                    if (res.ActionsToExecute != null)
                    {
                        for (int i = 0; i < res.ActionsToExecute.Count; i++)
                        {
                            CutsceneSkipActionEntry entry = res.ActionsToExecute[i];
                            report.Steps.Add(new CutsceneSimulationStep(
                                entry.Time,
                                "SkipExec",
                                $"Would execute on skip: {entry.DisplayName}"));
                        }
                    }
                }
            }

            return report;
        }
    }
}
