using System;
using System.Collections.Generic;
using CutsceneDirector.Runtime.Core;
using UnityEngine;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Data
{
    /// <summary>
    /// Maps a Timeline track (by name or index) to a runtime <c>ActorId</c> in <see cref="Engine.CutsceneActorRegistry"/>.
    /// </summary>
    [Serializable]
    public sealed class CutsceneTrackBindingEntry
    {
        [Tooltip("Name of the Timeline track to bind.")]
        public string trackName = string.Empty;

        [Tooltip("Zero-based index among output tracks (used as fallback if multiple tracks share a name).")]
        public int trackIndex = -1;

        [Tooltip("Informational assembly-qualified or short name of the expected Unity binding type.")]
        public string expectedTypeName = string.Empty;

        [Tooltip("Runtime ActorId registered via CutsceneActor or actor overrides.")]
        public string actorId = string.Empty;

        [Tooltip("When true, missing bindings do not emit validation errors.")]
        public bool isOptional;
    }

    /// <summary>
    /// Reusable ScriptableObject defining a cutscene's TimelineAsset, playback policies, skip rules,
    /// gameplay locks, and dynamic actor track bindings.
    /// </summary>
    [CreateAssetMenu(menuName = "CutsceneDirector/Cutscene Asset", fileName = "NewCutsceneAsset")]
    public sealed class CutsceneAsset : ScriptableObject
    {
        [Header("Identity & Timeline")]
        [SerializeField] private string cutsceneId = string.Empty;
        [SerializeField] private TimelineAsset timeline;

        [Header("Scheduling & Priority")]
        [SerializeField] private int priority;
        [SerializeField] private CutsceneInterruptionPolicy interruptionPolicy = CutsceneInterruptionPolicy.Queue;
        [SerializeField] private bool playOnce;
        [SerializeField] private bool useUnscaledTime;

        [Header("Skipping & Fast-Forward")]
        [SerializeField] private CutsceneSkipMode skipMode = CutsceneSkipMode.HoldToSkip;
        [SerializeField] private CutsceneSkipTarget skipTarget = CutsceneSkipTarget.EndOfCutscene;
        [SerializeField] [Min(0.05f)] private float holdToSkipDuration = 0.75f;
        [SerializeField] [Min(1f)] private float fastForwardMultiplier = 2.5f;

        [Header("Gameplay Locks")]
        [SerializeField] private CutsceneLockFlags lockFlags = CutsceneLockFlags.PlayerInput | CutsceneLockFlags.HUD;

        [Header("Dynamic Track Bindings")]
        [SerializeField] private List<CutsceneTrackBindingEntry> trackBindings = new List<CutsceneTrackBindingEntry>();

        public string CutsceneId
        {
            get => cutsceneId;
            set => cutsceneId = value ?? string.Empty;
        }

        public TimelineAsset Timeline
        {
            get => timeline;
            set => timeline = value;
        }

        public int Priority
        {
            get => priority;
            set => priority = value;
        }

        public CutsceneInterruptionPolicy InterruptionPolicy
        {
            get => interruptionPolicy;
            set => interruptionPolicy = value;
        }

        public bool PlayOnce
        {
            get => playOnce;
            set => playOnce = value;
        }

        public bool UseUnscaledTime
        {
            get => useUnscaledTime;
            set => useUnscaledTime = value;
        }

        public CutsceneSkipMode SkipMode
        {
            get => skipMode;
            set => skipMode = value;
        }

        public CutsceneSkipTarget SkipTarget
        {
            get => skipTarget;
            set => skipTarget = value;
        }

        public float HoldToSkipDuration
        {
            get => holdToSkipDuration;
            set => holdToSkipDuration = Mathf.Max(0.05f, value);
        }

        public float FastForwardMultiplier
        {
            get => fastForwardMultiplier;
            set => fastForwardMultiplier = Mathf.Max(1f, value);
        }

        public CutsceneLockFlags LockFlags
        {
            get => lockFlags;
            set => lockFlags = value;
        }

        public List<CutsceneTrackBindingEntry> TrackBindings => trackBindings;

        /// <summary>
        /// Returns <see cref="CutsceneId"/> when set, falling back to the asset name.
        /// </summary>
        public string GetEffectiveCutsceneId()
        {
            return string.IsNullOrWhiteSpace(cutsceneId) ? name : cutsceneId.Trim();
        }

        /// <summary>
        /// Finds the binding entry matching the specified Timeline track, if configured.
        /// </summary>
        public CutsceneTrackBindingEntry FindBindingEntry(TrackAsset track, int outputIndex)
        {
            if (track == null || trackBindings == null)
            {
                return null;
            }

            for (int i = 0; i < trackBindings.Count; i++)
            {
                CutsceneTrackBindingEntry entry = trackBindings[i];
                if (entry == null)
                {
                    continue;
                }

                if (entry.trackIndex >= 0 && entry.trackIndex == outputIndex &&
                    (string.IsNullOrEmpty(entry.trackName) || string.Equals(entry.trackName, track.name, StringComparison.Ordinal)))
                {
                    return entry;
                }
            }

            for (int i = 0; i < trackBindings.Count; i++)
            {
                CutsceneTrackBindingEntry entry = trackBindings[i];
                if (entry != null && string.Equals(entry.trackName, track.name, StringComparison.Ordinal))
                {
                    return entry;
                }
            }

            return null;
        }

        private void OnValidate()
        {
            holdToSkipDuration = Mathf.Max(0.05f, holdToSkipDuration);
            fastForwardMultiplier = Mathf.Max(1f, fastForwardMultiplier);
            if (string.IsNullOrWhiteSpace(cutsceneId) && !string.IsNullOrWhiteSpace(name))
            {
                cutsceneId = name;
            }
        }
    }
}
