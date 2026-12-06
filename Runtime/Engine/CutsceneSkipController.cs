using System;
using System.Collections.Generic;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Timeline;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Engine
{
    /// <summary>
    /// Immutable time interval on a Timeline (used for non-skippable <see cref="SkipLockClip"/> ranges).
    /// </summary>
    public readonly struct CutsceneTimeRange
    {
        public readonly double Start;
        public readonly double End;
        public readonly string Reason;

        public CutsceneTimeRange(double start, double end, string reason)
        {
            Start = start;
            End = end;
            Reason = reason ?? string.Empty;
        }

        public bool Contains(double time) => time >= Start && time < End;
    }

    /// <summary>
    /// Skip-aware event or audio clip extracted from a <see cref="TimelineAsset"/>.
    /// </summary>
    public sealed class CutsceneSkipActionEntry
    {
        public double Time { get; }
        public string DisplayName { get; }
        public CutsceneSkipEventPolicy Policy { get; }
        public CutsceneEventClip EventClip { get; }
        public CutsceneAudioClip AudioClip { get; }

        public CutsceneSkipActionEntry(double time, string displayName, CutsceneSkipEventPolicy policy, CutsceneEventClip eventClip)
        {
            Time = time;
            DisplayName = displayName ?? string.Empty;
            Policy = policy;
            EventClip = eventClip;
        }

        public CutsceneSkipActionEntry(double time, string displayName, CutsceneSkipEventPolicy policy, CutsceneAudioClip audioClip)
        {
            Time = time;
            DisplayName = displayName ?? string.Empty;
            Policy = policy;
            AudioClip = audioClip;
        }

        public void ExecuteOnSkip(CutsceneContext context)
        {
            if (EventClip != null)
            {
                EventClip.ExecuteDirect(context, triggeredBySkip: true);
            }
            else if (AudioClip != null)
            {
                AudioClip.ExecuteDirect(context);
            }
        }
    }

    /// <summary>
    /// Pre-indexed metadata extracted from a <see cref="TimelineAsset"/> for deterministic skipping,
    /// marker jumps, signal waits, and EditMode dry-run simulation.
    /// </summary>
    public sealed class CutsceneTimelineIndex
    {
        public double Duration { get; }
        public IReadOnlyList<double> Checkpoints => _checkpoints;
        public IReadOnlyList<CutsceneTimeRange> SkipLocks => _skipLocks;
        public IReadOnlyDictionary<string, double> Labels => _labels;
        public IReadOnlyList<WaitForSignalMarker> WaitMarkers => _waitMarkers;
        public IReadOnlyList<JumpToLabelMarker> JumpMarkers => _jumpMarkers;
        public IReadOnlyList<CutsceneSkipActionEntry> SkipActions => _skipActions;

        private readonly List<double> _checkpoints = new List<double>();
        private readonly List<CutsceneTimeRange> _skipLocks = new List<CutsceneTimeRange>();
        private readonly Dictionary<string, double> _labels = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly List<WaitForSignalMarker> _waitMarkers = new List<WaitForSignalMarker>();
        private readonly List<JumpToLabelMarker> _jumpMarkers = new List<JumpToLabelMarker>();
        private readonly List<CutsceneSkipActionEntry> _skipActions = new List<CutsceneSkipActionEntry>();

        private CutsceneTimelineIndex(double duration)
        {
            Duration = Math.Max(0.0, duration);
        }

        public static CutsceneTimelineIndex Build(TimelineAsset timeline)
        {
            if (timeline == null)
            {
                return new CutsceneTimelineIndex(0.0);
            }

            var index = new CutsceneTimelineIndex(timeline.duration);

            if (timeline.markerTrack != null)
            {
                CollectMarkers(timeline.markerTrack, index);
            }

            foreach (TrackAsset track in timeline.GetOutputTracks())
            {
                if (track == null || track.muted)
                {
                    continue;
                }

                CollectMarkers(track, index);

                if (track is SkipLockTrack)
                {
                    foreach (TimelineClip clip in track.GetClips())
                    {
                        SkipLockClip lockClip = clip.asset as SkipLockClip;
                        index._skipLocks.Add(new CutsceneTimeRange(
                            clip.start,
                            clip.end,
                            lockClip != null ? lockClip.Reason : string.Empty));
                    }
                }
                else if (track is CutsceneEventTrack)
                {
                    foreach (TimelineClip clip in track.GetClips())
                    {
                        if (clip.asset is CutsceneEventClip eventClip)
                        {
                            index._skipActions.Add(new CutsceneSkipActionEntry(
                                clip.start,
                                string.IsNullOrEmpty(eventClip.eventName) ? clip.displayName : eventClip.eventName,
                                eventClip.skipPolicy,
                                eventClip));
                        }
                    }
                }
                else if (track is CutsceneAudioTrack)
                {
                    foreach (TimelineClip clip in track.GetClips())
                    {
                        if (clip.asset is CutsceneAudioClip audioClip)
                        {
                            index._skipActions.Add(new CutsceneSkipActionEntry(
                                clip.start,
                                $"{audioClip.cueKind}: {(audioClip.audioClip != null ? audioClip.audioClip.name : "None")}",
                                audioClip.skipPolicy,
                                audioClip));
                        }
                    }
                }
            }

            index._checkpoints.Sort();
            index._skipLocks.Sort((a, b) => a.Start.CompareTo(b.Start));
            index._waitMarkers.Sort((a, b) => a.time.CompareTo(b.time));
            index._jumpMarkers.Sort((a, b) => a.time.CompareTo(b.time));
            index._skipActions.Sort((a, b) => a.Time.CompareTo(b.Time));
            return index;
        }

        private static void CollectMarkers(TrackAsset track, CutsceneTimelineIndex index)
        {
            int count = track.GetMarkerCount();
            for (int i = 0; i < count; i++)
            {
                IMarker marker = track.GetMarker(i);
                if (marker is SkipCheckpointMarker)
                {
                    index._checkpoints.Add(marker.time);
                }
                else if (marker is CutsceneLabelMarker labelMarker && !string.IsNullOrWhiteSpace(labelMarker.Label))
                {
                    string key = labelMarker.Label.Trim();
                    if (!index._labels.ContainsKey(key))
                    {
                        index._labels[key] = labelMarker.time;
                    }
                }
                else if (marker is WaitForSignalMarker waitMarker)
                {
                    index._waitMarkers.Add(waitMarker);
                }
                else if (marker is JumpToLabelMarker jumpMarker)
                {
                    index._jumpMarkers.Add(jumpMarker);
                }
            }
        }

        public bool IsSkipLockedAt(double time, out string reason)
        {
            for (int i = 0; i < _skipLocks.Count; i++)
            {
                if (_skipLocks[i].Contains(time))
                {
                    reason = _skipLocks[i].Reason;
                    return true;
                }
            }

            reason = string.Empty;
            return false;
        }

        public bool TryGetLabelTime(string label, out double time)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                time = 0.0;
                return false;
            }

            return _labels.TryGetValue(label.Trim(), out time);
        }
    }

    /// <summary>
    /// Computes skip landing times and collects skip-safe actions between current and target time.
    /// </summary>
    public static class CutsceneSkipController
    {
        public readonly struct SkipResolution
        {
            public readonly bool Allowed;
            public readonly string BlockedReason;
            public readonly double TargetTime;
            public readonly bool ReachesEnd;
            public readonly List<CutsceneSkipActionEntry> ActionsToExecute;

            public SkipResolution(
                bool allowed,
                string blockedReason,
                double targetTime,
                bool reachesEnd,
                List<CutsceneSkipActionEntry> actionsToExecute)
            {
                Allowed = allowed;
                BlockedReason = blockedReason ?? string.Empty;
                TargetTime = targetTime;
                ReachesEnd = reachesEnd;
                ActionsToExecute = actionsToExecute;
            }
        }

        public static SkipResolution EvaluateSkip(
            CutsceneTimelineIndex index,
            CutsceneSkipMode skipMode,
            CutsceneSkipTarget skipTarget,
            double currentTime)
        {
            if (index == null)
            {
                return new SkipResolution(false, "No timeline index.", currentTime, false, null);
            }

            if (skipMode == CutsceneSkipMode.Disabled)
            {
                return new SkipResolution(false, "Skipping is disabled for this cutscene.", currentTime, false, null);
            }

            if (index.IsSkipLockedAt(currentTime, out string lockReason))
            {
                return new SkipResolution(
                    false,
                    string.IsNullOrEmpty(lockReason) ? "Currently inside a SkipLock window." : lockReason,
                    currentTime,
                    false,
                    null);
            }

            double targetTime = index.Duration;
            bool reachesEnd = true;

            if (skipTarget == CutsceneSkipTarget.NextCheckpoint)
            {
                const double epsilon = 0.001;
                for (int i = 0; i < index.Checkpoints.Count; i++)
                {
                    if (index.Checkpoints[i] > currentTime + epsilon)
                    {
                        targetTime = index.Checkpoints[i];
                        reachesEnd = targetTime >= index.Duration - epsilon;
                        break;
                    }
                }
            }

            var actionsToExecute = new List<CutsceneSkipActionEntry>();
            for (int i = 0; i < index.SkipActions.Count; i++)
            {
                CutsceneSkipActionEntry entry = index.SkipActions[i];
                if (entry.Policy == CutsceneSkipEventPolicy.ExecuteOnSkip &&
                    entry.Time > currentTime &&
                    entry.Time <= targetTime)
                {
                    actionsToExecute.Add(entry);
                }
            }

            return new SkipResolution(true, string.Empty, targetTime, reachesEnd, actionsToExecute);
        }
    }
}
