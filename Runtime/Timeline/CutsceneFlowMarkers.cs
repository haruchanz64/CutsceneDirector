using System;
using System.ComponentModel;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Timeline
{
    /// <summary>
    /// Marks a safe skip landing point when <c>CutsceneSkipTarget.NextCheckpoint</c> is active.
    /// </summary>
    [Serializable]
    [DisplayName("Cutscene/Skip Checkpoint")]
    public sealed class SkipCheckpointMarker : Marker
    {
        [SerializeField] private string checkpointId = string.Empty;

        public string CheckpointId
        {
            get => checkpointId;
            set => checkpointId = value ?? string.Empty;
        }
    }

    /// <summary>
    /// Named anchor marker targeted by <see cref="JumpToLabelMarker"/> or <c>JumpToLabel(string)</c>.
    /// </summary>
    [Serializable]
    [DisplayName("Cutscene/Label")]
    public sealed class CutsceneLabelMarker : Marker
    {
        [SerializeField] private string label = "Section";

        public string Label
        {
            get => label;
            set => label = value ?? string.Empty;
        }
    }

    /// <summary>
    /// Notification marker that pauses the cutscene until <c>NotifySignal(signalId)</c> or <c>Advance()</c> is called.
    /// </summary>
    [Serializable]
    [DisplayName("Cutscene/Wait For Signal")]
    public sealed class WaitForSignalMarker : Marker, INotification, INotificationOptionProvider
    {
        [SerializeField] private string signalId = "Continue";
        [SerializeField] [Min(0f)] private float timeoutSeconds;
        [SerializeField] private bool retroactive;
        [SerializeField] private bool emitOnce = true;

        public string SignalId
        {
            get => signalId;
            set => signalId = value ?? string.Empty;
        }

        public float TimeoutSeconds
        {
            get => timeoutSeconds;
            set => timeoutSeconds = Mathf.Max(0f, value);
        }

        public PropertyName id => new PropertyName(string.IsNullOrEmpty(signalId) ? nameof(WaitForSignalMarker) : signalId);

        public NotificationFlags flags =>
            (retroactive ? NotificationFlags.Retroactive : default) |
            (emitOnce ? NotificationFlags.TriggerOnce : default);
    }

    /// <summary>
    /// Notification marker that jumps playback to a matching <see cref="CutsceneLabelMarker"/>.
    /// </summary>
    [Serializable]
    [DisplayName("Cutscene/Jump To Label")]
    public sealed class JumpToLabelMarker : Marker, INotification, INotificationOptionProvider
    {
        [SerializeField] private string targetLabel = string.Empty;
        [SerializeField] [Min(0)] private int maxJumpCount = 1;
        [SerializeField] private bool emitOnce;

        public string TargetLabel
        {
            get => targetLabel;
            set => targetLabel = value ?? string.Empty;
        }

        /// <summary>
        /// Maximum times this marker may jump during a single playback session (0 = unlimited).
        /// </summary>
        public int MaxJumpCount
        {
            get => maxJumpCount;
            set => maxJumpCount = Mathf.Max(0, value);
        }

        public PropertyName id => new PropertyName(string.IsNullOrEmpty(targetLabel) ? nameof(JumpToLabelMarker) : targetLabel);

        public NotificationFlags flags => emitOnce ? NotificationFlags.TriggerOnce : default;
    }

    /// <summary>
    /// Track containing <see cref="SkipLockClip"/> ranges where skipping is blocked.
    /// </summary>
    [TrackColor(0.85f, 0.25f, 0.25f)]
    [TrackClipType(typeof(SkipLockClip))]
    public sealed class SkipLockTrack : TrackAsset
    {
    }

    /// <summary>
    /// Clip marking a non-skippable window on a <see cref="SkipLockTrack"/>.
    /// </summary>
    [Serializable]
    public sealed class SkipLockClip : PlayableAsset, ITimelineClipAsset
    {
        [SerializeField] private string reason = "Non-skippable moment";

        public string Reason
        {
            get => reason;
            set => reason = value ?? string.Empty;
        }

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            return ScriptPlayable<SkipLockBehaviour>.Create(graph);
        }
    }

    /// <summary>
    /// Marker-only behaviour for <see cref="SkipLockClip"/>; actual enforcement is performed by <c>CutsceneSkipController</c>.
    /// </summary>
    public sealed class SkipLockBehaviour : PlayableBehaviour
    {
    }
}
