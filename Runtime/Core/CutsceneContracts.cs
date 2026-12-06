using System;
using System.Collections.Generic;
using CutsceneDirector.Runtime.Data;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Core
{
    /// <summary>
    /// Lifecycle state of a cutscene playback session.
    /// </summary>
    public enum CutscenePlaybackState
    {
        Idle = 0,
        Playing = 1,
        Paused = 2,
        WaitingForSignal = 3,
        Skipping = 4,
        Completed = 5,
        Cancelled = 6
    }

    /// <summary>
    /// Determines how a new cutscene request behaves when another cutscene is already active.
    /// </summary>
    public enum CutsceneInterruptionPolicy
    {
        /// <summary>Enqueue the request according to priority and play after the active cutscene completes.</summary>
        Queue = 0,

        /// <summary>Cancel the active cutscene if this request has higher or equal priority; otherwise queue it.</summary>
        Interrupt = 1,

        /// <summary>Drop this request immediately if any cutscene is currently playing.</summary>
        Ignore = 2,

        /// <summary>Cancel the active cutscene and clear the pending queue, then play this request immediately.</summary>
        Replace = 3
    }

    /// <summary>
    /// Controls how players can skip an active cutscene.
    /// </summary>
    public enum CutsceneSkipMode
    {
        Disabled = 0,
        Instant = 1,
        HoldToSkip = 2
    }

    /// <summary>
    /// Controls where a skip jumps to within the Timeline.
    /// </summary>
    public enum CutsceneSkipTarget
    {
        EndOfCutscene = 0,
        NextCheckpoint = 1
    }

    /// <summary>
    /// Controls whether a Timeline event or audio cue executes when skipped over.
    /// </summary>
    public enum CutsceneSkipEventPolicy
    {
        IgnoreOnSkip = 0,
        ExecuteOnSkip = 1
    }

    /// <summary>
    /// Gameplay systems locked while a cutscene is playing.
    /// </summary>
    [Flags]
    public enum CutsceneLockFlags
    {
        None = 0,
        PlayerInput = 1 << 0,
        AI = 1 << 1,
        GameTime = 1 << 2,
        HUD = 1 << 3,
        All = PlayerInput | AI | GameTime | HUD
    }

    /// <summary>
    /// Categories for structured runtime trace entries recorded by <see cref="CutsceneTraceLog"/>.
    /// </summary>
    public enum CutsceneTraceKind
    {
        Info = 0,
        Queued = 1,
        Started = 2,
        Binding = 3,
        Lock = 4,
        Marker = 5,
        Event = 6,
        Signal = 7,
        Skip = 8,
        Jump = 9,
        Completed = 10,
        Cancelled = 11,
        Warning = 12
    }

    /// <summary>
    /// Payload describing a single subtitle cue displayed by <see cref="ISubtitlePresenter"/>.
    /// </summary>
    [Serializable]
    public struct SubtitleCue
    {
        public string speakerName;
        public string text;
        public string localizationKey;
        public bool waitingForAdvance;
    }

    /// <summary>
    /// Pluggable gameplay lock hook invoked when cutscenes acquire or release <see cref="CutsceneLockFlags"/>.
    /// </summary>
    public interface ICutsceneGate
    {
        /// <summary>Applies the newly acquired lock flags.</summary>
        void ApplyLocks(CutsceneLockFlags flags, CutsceneContext context);

        /// <summary>Releases previously acquired lock flags.</summary>
        void ReleaseLocks(CutsceneLockFlags flags, CutsceneContext context);
    }

    /// <summary>
    /// Pluggable subtitle/dialogue presenter driven by <c>SubtitleTrack</c>.
    /// </summary>
    public interface ISubtitlePresenter
    {
        void ShowSubtitle(SubtitleCue cue);
        void HideSubtitle();
    }

    /// <summary>
    /// Pluggable screen fade and letterbox presenter driven by <c>ScreenOverlayTrack</c> and hold-to-skip UI.
    /// </summary>
    public interface ICutsceneOverlayPresenter
    {
        void SetFade(Color color, float alpha);
        void SetLetterbox(float amount, Color color);
        void SetSkipProgress(float normalizedProgress);
        void ResetOverlay();
    }

    /// <summary>
    /// Pluggable audio presenter driven by <c>CutsceneAudioTrack</c>.
    /// </summary>
    public interface ICutsceneAudioPresenter
    {
        void PlaySfx(AudioClip clip, float volume, float pitch);
        void PlayBgm(AudioClip clip, float volume, float fadeSeconds, bool loop);
        void StopBgm(float fadeSeconds);
    }

    /// <summary>
    /// Pluggable persistence store for play-once cutscenes.
    /// </summary>
    public interface ICutsceneHistoryStore
    {
        bool HasPlayed(string cutsceneId);
        void MarkPlayed(string cutsceneId);
        void Clear(string cutsceneId);
        void ClearAll();
    }

    /// <summary>
    /// Pluggable input abstraction for skipping, fast-forwarding, and advancing paused cutscenes.
    /// </summary>
    public interface ICutsceneInputProvider
    {
        bool IsSkipHeld { get; }
        bool WasSkipPressedThisFrame { get; }
        bool IsFastForwardHeld { get; }
        bool WasAdvancePressedThisFrame { get; }
    }

    /// <summary>
    /// Serializable runtime action executed from a <c>CutsceneEventClip</c>, either during playback or on skip.
    /// </summary>
    public interface ICutsceneAction
    {
        void Execute(CutsceneContext context, bool triggeredBySkip);
    }

    /// <summary>
    /// Target registered in <see cref="Engine.CutsceneActorRegistry"/> to resolve dynamic Timeline track bindings.
    /// </summary>
    public interface ICutsceneActorTarget
    {
        string ActorId { get; }
        UnityEngine.Object ResolveBinding(Type expectedType);
    }

    /// <summary>
    /// Service facade exposed to custom Timeline playable behaviours via <see cref="CutsceneContext"/>.
    /// </summary>
    public interface ICutsceneDirectorServices
    {
        ISubtitlePresenter SubtitlePresenter { get; }
        ICutsceneOverlayPresenter OverlayPresenter { get; }
        ICutsceneAudioPresenter AudioPresenter { get; }
        void RequestWaitForSignal(string signalId, float timeoutSeconds = 0f);
        void RequestJumpToLabel(string label, int maxJumpCount = 0);
        void EmitNamedEvent(string eventName, string payload, bool triggeredBySkip);
        UnityEngine.Object ResolveActorBinding(string actorId, Type expectedType);
    }

    /// <summary>
    /// Runtime context passed to gates, actions, and callbacks during an active cutscene session.
    /// </summary>
    public sealed class CutsceneContext
    {
        public string CutsceneId { get; }
        public CutsceneAsset Asset { get; }
        public TimelineAsset Timeline { get; }
        public PlayableDirector Director { get; }
        public ICutsceneDirectorServices Services { get; }
        public double CurrentTime => Director != null ? Director.time : 0.0;
        public double Duration => Timeline != null ? Timeline.duration : (Director != null ? Director.duration : 0.0);

        public CutsceneContext(
            string cutsceneId,
            CutsceneAsset asset,
            TimelineAsset timeline,
            PlayableDirector director,
            ICutsceneDirectorServices services)
        {
            CutsceneId = cutsceneId ?? string.Empty;
            Asset = asset;
            Timeline = timeline;
            Director = director;
            Services = services;
        }
    }

    /// <summary>
    /// Request parameters for starting a cutscene via <see cref="Engine.CutscenePlaybackEngine"/>.
    /// </summary>
    public sealed class CutscenePlayRequest
    {
        public string CutsceneId { get; set; }
        public CutsceneAsset Asset { get; set; }
        public TimelineAsset Timeline { get; set; }
        public PlayableDirector ExplicitDirector { get; set; }
        public int Priority { get; set; }
        public CutsceneInterruptionPolicy InterruptionPolicy { get; set; } = CutsceneInterruptionPolicy.Queue;
        public CutsceneSkipMode SkipMode { get; set; } = CutsceneSkipMode.HoldToSkip;
        public CutsceneSkipTarget SkipTarget { get; set; } = CutsceneSkipTarget.EndOfCutscene;
        public float HoldToSkipDuration { get; set; } = 0.75f;
        public float FastForwardMultiplier { get; set; } = 2.5f;
        public CutsceneLockFlags LockFlags { get; set; } = CutsceneLockFlags.PlayerInput | CutsceneLockFlags.HUD;
        public bool PlayOnce { get; set; }
        public bool UseUnscaledTime { get; set; }
        public IReadOnlyDictionary<string, UnityEngine.Object> ActorOverrides { get; set; }

        public static CutscenePlayRequest FromAsset(
            CutsceneAsset asset,
            IReadOnlyDictionary<string, UnityEngine.Object> actorOverrides = null)
        {
            if (asset == null)
            {
                throw new ArgumentNullException(nameof(asset));
            }

            return new CutscenePlayRequest
            {
                CutsceneId = asset.GetEffectiveCutsceneId(),
                Asset = asset,
                Timeline = asset.Timeline,
                Priority = asset.Priority,
                InterruptionPolicy = asset.InterruptionPolicy,
                SkipMode = asset.SkipMode,
                SkipTarget = asset.SkipTarget,
                HoldToSkipDuration = asset.HoldToSkipDuration,
                FastForwardMultiplier = asset.FastForwardMultiplier,
                LockFlags = asset.LockFlags,
                PlayOnce = asset.PlayOnce,
                UseUnscaledTime = asset.UseUnscaledTime,
                ActorOverrides = actorOverrides
            };
        }
    }

    /// <summary>
    /// Handle returned when a cutscene is requested, allowing callers to inspect state or subscribe to completion.
    /// </summary>
    public sealed class CutsceneHandle
    {
        public string CutsceneId { get; }
        public CutscenePlaybackState State { get; internal set; }
        public bool WasSkipped { get; internal set; }
        public bool IsFinished => State == CutscenePlaybackState.Completed || State == CutscenePlaybackState.Cancelled;

        public event Action<CutsceneHandle> Completed;

        public CutsceneHandle(string cutsceneId, CutscenePlaybackState initialState = CutscenePlaybackState.Idle)
        {
            CutsceneId = cutsceneId ?? string.Empty;
            State = initialState;
        }

        internal void NotifyCompleted(CutscenePlaybackState finalState, bool skipped)
        {
            State = finalState;
            WasSkipped = skipped;
            Completed?.Invoke(this);
        }
    }

    /// <summary>
    /// Single diagnostic event recorded in <see cref="CutsceneTraceLog"/>.
    /// </summary>
    public readonly struct CutsceneTraceEntry
    {
        public readonly float RealTime;
        public readonly double TimelineTime;
        public readonly CutsceneTraceKind Kind;
        public readonly string CutsceneId;
        public readonly string Message;

        public CutsceneTraceEntry(
            float realTime,
            double timelineTime,
            CutsceneTraceKind kind,
            string cutsceneId,
            string message)
        {
            RealTime = realTime;
            TimelineTime = timelineTime;
            Kind = kind;
            CutsceneId = cutsceneId ?? string.Empty;
            Message = message ?? string.Empty;
        }

        public override string ToString()
        {
            return $"[{RealTime:0.00}s | t={TimelineTime:0.00}s] [{Kind}] {CutsceneId}: {Message}";
        }
    }
}
