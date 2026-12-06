using System;
using System.Collections.Generic;
using CutsceneDirector.Runtime.Components;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Data;
using CutsceneDirector.Runtime.Engine;
using CutsceneDirector.Runtime.Timeline;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Editor.Validation
{
    public enum CutsceneValidationSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    public readonly struct CutsceneValidationIssue
    {
        public readonly CutsceneValidationSeverity Severity;
        public readonly string Message;

        public CutsceneValidationIssue(CutsceneValidationSeverity severity, string message)
        {
            Severity = severity;
            Message = message ?? string.Empty;
        }
    }

    /// <summary>
    /// Validates <see cref="CutsceneAsset"/>s, <see cref="CutsceneRig"/>s, and <see cref="TimelineAsset"/> marker integrity,
    /// and provides track-to-binding synchronization utilities.
    /// </summary>
    public static class CutsceneValidator
    {
        public static List<CutsceneValidationIssue> ValidateAsset(CutsceneAsset asset, bool checkProjectDuplicates = false)
        {
            var issues = new List<CutsceneValidationIssue>();
            if (asset == null)
            {
                issues.Add(new CutsceneValidationIssue(CutsceneValidationSeverity.Error, "CutsceneAsset is null."));
                return issues;
            }

            string effectiveId = asset.GetEffectiveCutsceneId();
            if (string.IsNullOrWhiteSpace(effectiveId))
            {
                issues.Add(new CutsceneValidationIssue(CutsceneValidationSeverity.Warning, "CutsceneId is empty."));
            }

            if (asset.Timeline == null)
            {
                issues.Add(new CutsceneValidationIssue(CutsceneValidationSeverity.Error, "No TimelineAsset assigned."));
                return issues;
            }

            ValidateTimelineFlow(asset.Timeline, asset.SkipMode, issues);

            int outputIndex = 0;
            foreach (TrackAsset track in asset.Timeline.GetOutputTracks())
            {
                if (track == null || track.muted)
                {
                    outputIndex++;
                    continue;
                }

                Type bindingType = GetTrackBindingType(track);
                if (bindingType != null)
                {
                    CutsceneTrackBindingEntry entry = asset.FindBindingEntry(track, outputIndex);
                    if (entry == null || string.IsNullOrWhiteSpace(entry.actorId))
                    {
                        if (entry == null || !entry.isOptional)
                        {
                            issues.Add(new CutsceneValidationIssue(
                                CutsceneValidationSeverity.Warning,
                                $"Track '{track.name}' expects '{bindingType.Name}' but has no ActorId binding configured."));
                        }
                    }
                }

                outputIndex++;
            }

            if (checkProjectDuplicates && !string.IsNullOrWhiteSpace(effectiveId))
            {
                string[] guids = AssetDatabase.FindAssets("t:CutsceneAsset");
                int matches = 0;
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    CutsceneAsset other = AssetDatabase.LoadAssetAtPath<CutsceneAsset>(path);
                    if (other != null && string.Equals(other.GetEffectiveCutsceneId(), effectiveId, StringComparison.Ordinal))
                    {
                        matches++;
                    }
                }

                if (matches > 1)
                {
                    issues.Add(new CutsceneValidationIssue(
                        CutsceneValidationSeverity.Error,
                        $"Duplicate CutsceneId '{effectiveId}' found across {matches} assets."));
                }
            }

            return issues;
        }

        public static List<CutsceneValidationIssue> ValidateRig(CutsceneRig rig)
        {
            var issues = new List<CutsceneValidationIssue>();
            if (rig == null)
            {
                issues.Add(new CutsceneValidationIssue(CutsceneValidationSeverity.Error, "CutsceneRig is null."));
                return issues;
            }

            if (rig.Director == null)
            {
                issues.Add(new CutsceneValidationIssue(CutsceneValidationSeverity.Error, "Missing PlayableDirector component."));
                return issues;
            }

            if (rig.Timeline == null)
            {
                issues.Add(new CutsceneValidationIssue(CutsceneValidationSeverity.Error, "PlayableDirector has no TimelineAsset assigned."));
                return issues;
            }

            ValidateTimelineFlow(rig.Timeline, rig.SkipMode, issues);

            foreach (TrackAsset track in rig.Timeline.GetOutputTracks())
            {
                if (track == null || track.muted)
                {
                    continue;
                }

                Type bindingType = GetTrackBindingType(track);
                if (bindingType != null && rig.Director.GetGenericBinding(track) == null)
                {
                    issues.Add(new CutsceneValidationIssue(
                        CutsceneValidationSeverity.Warning,
                        $"Scene track '{track.name}' expects '{bindingType.Name}' but has no binding on PlayableDirector."));
                }
            }

            return issues;
        }

        public static void ValidateTimelineFlow(
            TimelineAsset timeline,
            CutsceneSkipMode skipMode,
            List<CutsceneValidationIssue> issues)
        {
            if (timeline == null || issues == null)
            {
                return;
            }

            CutsceneTimelineIndex index = CutsceneTimelineIndex.Build(timeline);

            if (index.Duration <= 0.0)
            {
                issues.Add(new CutsceneValidationIssue(CutsceneValidationSeverity.Warning, "Timeline duration is 0 seconds."));
            }

            if (skipMode == CutsceneSkipMode.Disabled && index.SkipLocks.Count > 0)
            {
                issues.Add(new CutsceneValidationIssue(
                    CutsceneValidationSeverity.Info,
                    $"Timeline has {index.SkipLocks.Count} SkipLock clip(s), but SkipMode is already Disabled."));
            }

            for (int i = 0; i < index.JumpMarkers.Count; i++)
            {
                JumpToLabelMarker jump = index.JumpMarkers[i];
                if (string.IsNullOrWhiteSpace(jump.TargetLabel))
                {
                    issues.Add(new CutsceneValidationIssue(
                        CutsceneValidationSeverity.Error,
                        $"JumpToLabelMarker at {jump.time:0.00}s has an empty TargetLabel."));
                }
                else if (!index.TryGetLabelTime(jump.TargetLabel, out _))
                {
                    issues.Add(new CutsceneValidationIssue(
                        CutsceneValidationSeverity.Error,
                        $"JumpToLabelMarker at {jump.time:0.00}s targets missing label '{jump.TargetLabel}'."));
                }
            }
        }

        /// <summary>
        /// Scans <paramref name="asset"/>'s <see cref="TimelineAsset"/> and adds missing binding entries
        /// for all output tracks that require a Unity binding object.
        /// </summary>
        public static int SyncBindingsFromTimeline(CutsceneAsset asset)
        {
            if (asset == null || asset.Timeline == null)
            {
                return 0;
            }

            Undo.RecordObject(asset, "Sync Cutscene Track Bindings");
            int added = 0;
            int outputIndex = 0;

            foreach (TrackAsset track in asset.Timeline.GetOutputTracks())
            {
                if (track == null)
                {
                    outputIndex++;
                    continue;
                }

                Type bindingType = GetTrackBindingType(track);
                if (bindingType != null)
                {
                    CutsceneTrackBindingEntry existing = asset.FindBindingEntry(track, outputIndex);
                    if (existing == null)
                    {
                        asset.TrackBindings.Add(new CutsceneTrackBindingEntry
                        {
                            trackName = track.name,
                            trackIndex = outputIndex,
                            expectedTypeName = bindingType.Name,
                            actorId = string.Empty,
                            isOptional = false
                        });
                        added++;
                    }
                    else
                    {
                        existing.trackIndex = outputIndex;
                        existing.expectedTypeName = bindingType.Name;
                    }
                }

                outputIndex++;
            }

            EditorUtility.SetDirty(asset);
            return added;
        }

        public static Type GetTrackBindingType(TrackAsset track)
        {
            if (track == null)
            {
                return null;
            }

            foreach (PlayableBinding output in track.outputs)
            {
                if (output.outputTargetType != null)
                {
                    return output.outputTargetType;
                }
            }

            return null;
        }
    }
}
