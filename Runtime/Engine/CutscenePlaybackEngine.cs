using System;
using System.Collections.Generic;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Data;
using CutsceneDirector.Runtime.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Engine
{
    /// <summary>
    /// Pure-C# cutscene orchestration engine managing priority queuing, interruption policies,
    /// dynamic Timeline track bindings, reference-counted gameplay locks, skipping, signal waits,
    /// labeled jumps, and diagnostics.
    /// </summary>
    public sealed class CutscenePlaybackEngine : ICutsceneDirectorServices
    {
        private sealed class PendingItem
        {
            public CutscenePlayRequest Request;
            public CutsceneHandle Handle;
            public long SequenceNumber;
        }

        private sealed class ActiveSession
        {
            public CutscenePlayRequest Request;
            public CutsceneHandle Handle;
            public PlayableDirector Director;
            public CutsceneContext Context;
            public CutsceneTimelineIndex Index;
            public double LastEvaluatedTime;
            public bool SkipApplied;
            public float HoldSkipElapsed;
            public string WaitingSignalId;
            public float WaitTimeoutRemaining;
            public readonly HashSet<int> FiredWaitMarkers = new HashSet<int>();
            public readonly Dictionary<int, int> JumpCounts = new Dictionary<int, int>();
            public readonly Dictionary<TrackAsset, UnityEngine.Object> BoundTracks = new Dictionary<TrackAsset, UnityEngine.Object>();
        }

        private readonly PlayableDirector _defaultDirector;
        private readonly List<PendingItem> _queue = new List<PendingItem>();
        private readonly List<ICutsceneGate> _gates = new List<ICutsceneGate>();
        private readonly Dictionary<CutsceneLockFlags, int> _lockRefCounts = new Dictionary<CutsceneLockFlags, int>();

        private ActiveSession _active;
        private long _nextSequenceNumber;
        private float _playbackSpeed = 1f;
        private bool _isFastForwarding;

        public CutsceneActorRegistry ActorRegistry { get; }
        public ICutsceneHistoryStore HistoryStore { get; set; }
        public CutsceneTraceLog TraceLog { get; }

        public ISubtitlePresenter SubtitlePresenter { get; set; }
        public ICutsceneOverlayPresenter OverlayPresenter { get; set; }
        public ICutsceneAudioPresenter AudioPresenter { get; set; }
        public ICutsceneInputProvider InputProvider { get; set; }

        public bool IsPlaying => _active != null;
        public CutscenePlaybackState CurrentState => _active != null ? _active.Handle.State : CutscenePlaybackState.Idle;
        public CutsceneContext ActiveContext => _active?.Context;
        public CutsceneHandle ActiveHandle => _active?.Handle;
        public CutscenePlayRequest ActiveRequest => _active?.Request;
        public string WaitingSignalId => _active?.WaitingSignalId ?? string.Empty;
        public float HoldToSkipProgress =>
            _active != null && _active.Request.HoldToSkipDuration > 0f
                ? Mathf.Clamp01(_active.HoldSkipElapsed / _active.Request.HoldToSkipDuration)
                : 0f;

        public float PlaybackSpeed
        {
            get => _playbackSpeed;
            set
            {
                _playbackSpeed = Mathf.Clamp(value, 0.05f, 10f);
                ApplyDirectorSpeed();
            }
        }

        public bool IsFastForwarding
        {
            get => _isFastForwarding;
            set
            {
                _isFastForwarding = value;
                ApplyDirectorSpeed();
            }
        }

        public int PendingQueueCount => _queue.Count;

        public CutsceneLockFlags ActiveLocks
        {
            get
            {
                CutsceneLockFlags result = CutsceneLockFlags.None;
                foreach (KeyValuePair<CutsceneLockFlags, int> pair in _lockRefCounts)
                {
                    if (pair.Value > 0)
                    {
                        result |= pair.Key;
                    }
                }
                return result;
            }
        }

        public IReadOnlyDictionary<TrackAsset, UnityEngine.Object> ActiveTrackBindings =>
            _active != null ? _active.BoundTracks : EmptyBindings;

        private static readonly IReadOnlyDictionary<TrackAsset, UnityEngine.Object> EmptyBindings =
            new Dictionary<TrackAsset, UnityEngine.Object>();

        public event Action<CutsceneContext> CutsceneStarted;
        public event Action<CutsceneContext, bool> CutsceneCompleted;
        public event Action<CutsceneContext> CutsceneCancelled;
        public event Action<CutsceneContext, double> CutsceneSkipped;
        public event Action<CutsceneContext, string, string, bool> NamedEventEmitted;
        public event Action<CutsceneLockFlags> ActiveLocksChanged;
        public event Action<CutsceneContext, string> WaitingForSignalChanged;

        public CutscenePlaybackEngine(
            PlayableDirector defaultDirector,
            CutsceneActorRegistry actorRegistry = null,
            ICutsceneHistoryStore historyStore = null,
            CutsceneTraceLog traceLog = null)
        {
            _defaultDirector = defaultDirector;
            ActorRegistry = actorRegistry ?? new CutsceneActorRegistry();
            HistoryStore = historyStore ?? new InMemoryCutsceneHistoryStore();
            TraceLog = traceLog ?? new CutsceneTraceLog();
        }

        public void RegisterGate(ICutsceneGate gate)
        {
            if (gate != null && !_gates.Contains(gate))
            {
                _gates.Add(gate);
            }
        }

        public void UnregisterGate(ICutsceneGate gate)
        {
            if (gate != null)
            {
                _gates.Remove(gate);
            }
        }

        public IReadOnlyList<string> GetQueuedCutsceneIds()
        {
            var ids = new List<string>(_queue.Count);
            for (int i = 0; i < _queue.Count; i++)
            {
                ids.Add($"{_queue[i].Request.CutsceneId} (P{_queue[i].Request.Priority})");
            }
            return ids;
        }

        public CutsceneHandle Play(CutsceneAsset asset, IReadOnlyDictionary<string, UnityEngine.Object> actorOverrides = null)
        {
            if (asset == null)
            {
                var empty = new CutsceneHandle(string.Empty, CutscenePlaybackState.Cancelled);
                TraceLog.Record(CutsceneTraceKind.Warning, string.Empty, 0.0, "Ignored null CutsceneAsset.");
                return empty;
            }

            return Play(CutscenePlayRequest.FromAsset(asset, actorOverrides));
        }

        public CutsceneHandle Play(CutscenePlayRequest request)
        {
            if (request == null)
            {
                return new CutsceneHandle(string.Empty, CutscenePlaybackState.Cancelled);
            }

            string id = string.IsNullOrWhiteSpace(request.CutsceneId)
                ? (request.Timeline != null ? request.Timeline.name : "UnnamedCutscene")
                : request.CutsceneId.Trim();
            request.CutsceneId = id;

            PlayableDirector targetDirector = request.ExplicitDirector != null ? request.ExplicitDirector : _defaultDirector;
            TimelineAsset targetTimeline = request.Timeline != null
                ? request.Timeline
                : (targetDirector != null ? targetDirector.playableAsset as TimelineAsset : null);

            if (targetDirector == null || targetTimeline == null)
            {
                var failed = new CutsceneHandle(id, CutscenePlaybackState.Cancelled);
                TraceLog.Record(CutsceneTraceKind.Warning, id, 0.0, "Cannot play cutscene: missing PlayableDirector or TimelineAsset.");
                return failed;
            }

            request.Timeline = targetTimeline;

            if (request.PlayOnce && HistoryStore != null && HistoryStore.HasPlayed(id))
            {
                var skipped = new CutsceneHandle(id, CutscenePlaybackState.Completed);
                TraceLog.Record(CutsceneTraceKind.Info, id, 0.0, "Skipped play-once cutscene (already recorded in history).");
                return skipped;
            }

            var handle = new CutsceneHandle(id, CutscenePlaybackState.Idle);

            if (_active == null)
            {
                StartSession(request, handle, targetDirector);
                return handle;
            }

            switch (request.InterruptionPolicy)
            {
                case CutsceneInterruptionPolicy.Ignore:
                    TraceLog.Record(CutsceneTraceKind.Info, id, _active.Context.CurrentTime, $"Ignored while '{_active.Request.CutsceneId}' is active.");
                    handle.NotifyCompleted(CutscenePlaybackState.Cancelled, false);
                    return handle;

                case CutsceneInterruptionPolicy.Replace:
                    ClearQueue(cancelHandles: true);
                    CancelActiveSession(startNextQueued: false);
                    StartSession(request, handle, targetDirector);
                    return handle;

                case CutsceneInterruptionPolicy.Interrupt:
                    if (request.Priority >= _active.Request.Priority)
                    {
                        CancelActiveSession(startNextQueued: false);
                        StartSession(request, handle, targetDirector);
                        return handle;
                    }
                    Enqueue(request, handle);
                    return handle;

                case CutsceneInterruptionPolicy.Queue:
                default:
                    Enqueue(request, handle);
                    return handle;
            }
        }

        public void Pause()
        {
            if (_active == null || _active.Handle.State != CutscenePlaybackState.Playing)
            {
                return;
            }

            _active.Handle.State = CutscenePlaybackState.Paused;
            if (_active.Director != null && _active.Director.playableGraph.IsValid())
            {
                _active.Director.playableGraph.GetRootPlayable(0).SetSpeed(0.0);
            }
            TraceLog.Record(CutsceneTraceKind.Info, _active.Request.CutsceneId, _active.Context.CurrentTime, "Paused.");
        }

        public void Resume()
        {
            if (_active == null)
            {
                return;
            }

            if (_active.Handle.State == CutscenePlaybackState.WaitingForSignal)
            {
                NotifySignal(_active.WaitingSignalId);
                return;
            }

            if (_active.Handle.State != CutscenePlaybackState.Paused)
            {
                return;
            }

            _active.Handle.State = CutscenePlaybackState.Playing;
            ApplyDirectorSpeed();
            TraceLog.Record(CutsceneTraceKind.Info, _active.Request.CutsceneId, _active.Context.CurrentTime, "Resumed.");
        }

        public void StopActive(bool clearQueue = false)
        {
            if (clearQueue)
            {
                ClearQueue(cancelHandles: true);
            }

            if (_active != null)
            {
                CancelActiveSession(startNextQueued: !clearQueue);
            }
        }

        public void ScrubTo(double time)
        {
            if (_active == null || _active.Director == null)
            {
                return;
            }

            double clamped = Math.Max(0.0, Math.Min(time, _active.Index.Duration));
            _active.Director.time = clamped;
            _active.Director.Evaluate();
            _active.LastEvaluatedTime = clamped;
        }

        public bool TrySkip()
        {
            if (_active == null)
            {
                return false;
            }

            double currentTime = _active.Context.CurrentTime;
            CutsceneSkipController.SkipResolution resolution = CutsceneSkipController.EvaluateSkip(
                _active.Index,
                _active.Request.SkipMode,
                _active.Request.SkipTarget,
                currentTime);

            if (!resolution.Allowed)
            {
                TraceLog.Record(CutsceneTraceKind.Skip, _active.Request.CutsceneId, currentTime, $"Skip blocked: {resolution.BlockedReason}");
                return false;
            }

            _active.Handle.State = CutscenePlaybackState.Skipping;
            _active.WaitingSignalId = string.Empty;
            _active.WaitTimeoutRemaining = 0f;
            _active.HoldSkipElapsed = 0f;
            OverlayPresenter?.SetSkipProgress(0f);

            if (resolution.ActionsToExecute != null)
            {
                for (int i = 0; i < resolution.ActionsToExecute.Count; i++)
                {
                    CutsceneSkipActionEntry entry = resolution.ActionsToExecute[i];
                    TraceLog.Record(CutsceneTraceKind.Event, _active.Request.CutsceneId, entry.Time, $"ExecuteOnSkip: {entry.DisplayName}");
                    entry.ExecuteOnSkip(_active.Context);
                }
            }

            _active.SkipApplied = true;
            _active.Director.time = resolution.TargetTime;
            _active.Director.Evaluate();
            _active.LastEvaluatedTime = resolution.TargetTime;

            TraceLog.Record(
                CutsceneTraceKind.Skip,
                _active.Request.CutsceneId,
                resolution.TargetTime,
                resolution.ReachesEnd
                    ? "Skipped to end of cutscene."
                    : $"Skipped to checkpoint at {resolution.TargetTime:0.00}s.");

            CutsceneSkipped?.Invoke(_active.Context, resolution.TargetTime);

            if (resolution.ReachesEnd)
            {
                CompleteActiveSession(skipped: true);
            }
            else
            {
                _active.Handle.State = CutscenePlaybackState.Playing;
                ApplyDirectorSpeed();
            }

            return true;
        }

        public bool NotifySignal(string signalId)
        {
            if (_active == null || _active.Handle.State != CutscenePlaybackState.WaitingForSignal)
            {
                return false;
            }

            bool matches = string.IsNullOrEmpty(_active.WaitingSignalId) ||
                           string.IsNullOrEmpty(signalId) ||
                           string.Equals(_active.WaitingSignalId, signalId, StringComparison.Ordinal);

            if (!matches)
            {
                return false;
            }

            string clearedSignal = _active.WaitingSignalId;
            _active.WaitingSignalId = string.Empty;
            _active.WaitTimeoutRemaining = 0f;
            _active.Handle.State = CutscenePlaybackState.Playing;
            ApplyDirectorSpeed();

            TraceLog.Record(CutsceneTraceKind.Signal, _active.Request.CutsceneId, _active.Context.CurrentTime, $"Signal received: '{clearedSignal}'.");
            WaitingForSignalChanged?.Invoke(_active.Context, string.Empty);
            return true;
        }

        public bool Advance()
        {
            if (_active == null)
            {
                return false;
            }

            if (_active.Handle.State == CutscenePlaybackState.WaitingForSignal)
            {
                return NotifySignal(_active.WaitingSignalId);
            }

            return false;
        }

        public bool JumpToLabel(string label)
        {
            if (_active == null || !_active.Index.TryGetLabelTime(label, out double targetTime))
            {
                TraceLog.Record(CutsceneTraceKind.Warning, _active?.Request.CutsceneId ?? string.Empty, 0.0, $"JumpToLabel failed: label '{label}' not found.");
                return false;
            }

            _active.Director.time = targetTime;
            _active.Director.Evaluate();
            _active.LastEvaluatedTime = targetTime;
            _active.FiredWaitMarkers.Clear();

            TraceLog.Record(CutsceneTraceKind.Jump, _active.Request.CutsceneId, targetTime, $"Jumped to label '{label}' ({targetTime:0.00}s).");
            return true;
        }

        public void Tick(float deltaTime, float unscaledDeltaTime)
        {
            if (_active == null)
            {
                return;
            }

            float dt = _active.Request.UseUnscaledTime ? unscaledDeltaTime : deltaTime;
            if (dt < 0f)
            {
                dt = 0f;
            }

            ProcessInput(unscaledDeltaTime);
            if (_active == null)
            {
                return;
            }

            if (_active.Handle.State == CutscenePlaybackState.WaitingForSignal)
            {
                if (_active.WaitTimeoutRemaining > 0f)
                {
                    _active.WaitTimeoutRemaining -= dt;
                    if (_active.WaitTimeoutRemaining <= 0f)
                    {
                        NotifySignal(_active.WaitingSignalId);
                    }
                }
                return;
            }

            if (_active.Handle.State != CutscenePlaybackState.Playing)
            {
                return;
            }

            double prevTime = _active.LastEvaluatedTime;
            double effectiveSpeed = _playbackSpeed * (_isFastForwarding ? _active.Request.FastForwardMultiplier : 1f);

            if (_active.Director.timeUpdateMode == DirectorUpdateMode.Manual)
            {
                double nextTime = Math.Min(_active.Index.Duration, _active.Director.time + dt * effectiveSpeed);
                _active.Director.time = nextTime;
                _active.Director.Evaluate();
            }

            double currentTime = _active.Director.time;
            ProcessCrossedMarkers(prevTime, currentTime);

            if (_active == null)
            {
                return;
            }

            _active.LastEvaluatedTime = _active.Director.time;

            if (_active.Handle.State == CutscenePlaybackState.Playing &&
                _active.Index.Duration > 0.0 &&
                _active.Director.time >= _active.Index.Duration - 0.0001)
            {
                CompleteActiveSession(skipped: _active.SkipApplied);
            }
        }

        /// <summary>
        /// Handles Timeline <see cref="INotification"/> events forwarded from a scene <see cref="INotificationReceiver"/>.
        /// </summary>
        public void OnTimelineNotification(INotification notification)
        {
            if (_active == null || notification == null)
            {
                return;
            }

            if (notification is WaitForSignalMarker waitMarker)
            {
                int idx = IndexOfMarker(_active.Index.WaitMarkers, waitMarker);
                if (idx >= 0 && _active.FiredWaitMarkers.Add(idx))
                {
                    RequestWaitForSignal(waitMarker.SignalId, waitMarker.TimeoutSeconds);
                }
            }
            else if (notification is JumpToLabelMarker jumpMarker)
            {
                int idx = IndexOfMarker(_active.Index.JumpMarkers, jumpMarker);
                if (idx >= 0)
                {
                    TryExecuteJumpMarker(idx, jumpMarker);
                }
            }
        }

        public void RequestWaitForSignal(string signalId, float timeoutSeconds = 0f)
        {
            if (_active == null || _active.Handle.State == CutscenePlaybackState.Skipping)
            {
                return;
            }

            _active.WaitingSignalId = signalId ?? string.Empty;
            _active.WaitTimeoutRemaining = Mathf.Max(0f, timeoutSeconds);
            _active.Handle.State = CutscenePlaybackState.WaitingForSignal;

            if (_active.Director != null && _active.Director.playableGraph.IsValid())
            {
                _active.Director.playableGraph.GetRootPlayable(0).SetSpeed(0.0);
            }

            TraceLog.Record(CutsceneTraceKind.Signal, _active.Request.CutsceneId, _active.Context.CurrentTime, $"Waiting for signal '{_active.WaitingSignalId}'.");
            WaitingForSignalChanged?.Invoke(_active.Context, _active.WaitingSignalId);
        }

        public void RequestJumpToLabel(string label, int maxJumpCount = 0)
        {
            JumpToLabel(label);
        }

        public void EmitNamedEvent(string eventName, string payload, bool triggeredBySkip)
        {
            if (_active == null)
            {
                return;
            }

            TraceLog.Record(CutsceneTraceKind.Event, _active.Request.CutsceneId, _active.Context.CurrentTime, $"Event '{eventName}' (payload='{payload}', bySkip={triggeredBySkip})");
            NamedEventEmitted?.Invoke(_active.Context, eventName, payload, triggeredBySkip);
        }

        public UnityEngine.Object ResolveActorBinding(string actorId, Type expectedType)
        {
            return ActorRegistry.Resolve(actorId, expectedType, _active?.Request.ActorOverrides);
        }

        private void Enqueue(CutscenePlayRequest request, CutsceneHandle handle)
        {
            var item = new PendingItem
            {
                Request = request,
                Handle = handle,
                SequenceNumber = _nextSequenceNumber++
            };

            _queue.Add(item);
            _queue.Sort((a, b) =>
            {
                int cmp = b.Request.Priority.CompareTo(a.Request.Priority);
                return cmp != 0 ? cmp : a.SequenceNumber.CompareTo(b.SequenceNumber);
            });

            TraceLog.Record(CutsceneTraceKind.Queued, request.CutsceneId, 0.0, $"Queued (priority={request.Priority}, queueSize={_queue.Count}).");
        }

        private void StartSession(CutscenePlayRequest request, CutsceneHandle handle, PlayableDirector director)
        {
            var index = CutsceneTimelineIndex.Build(request.Timeline);
            var context = new CutsceneContext(request.CutsceneId, request.Asset, request.Timeline, director, this);

            _active = new ActiveSession
            {
                Request = request,
                Handle = handle,
                Director = director,
                Context = context,
                Index = index,
                LastEvaluatedTime = -0.0001
            };

            director.playableAsset = request.Timeline;
            director.extrapolationMode = DirectorWrapMode.Hold;
            if (request.UseUnscaledTime && director.timeUpdateMode != DirectorUpdateMode.Manual)
            {
                director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;
            }

            ApplyDynamicBindings(_active);
            CutsceneGraphContextRegistry.Bind(director, context);

            AcquireLocks(request.LockFlags, context);

            handle.State = CutscenePlaybackState.Playing;
            director.time = 0.0;
            director.Play();
            ApplyDirectorSpeed();
            director.Evaluate();

            TraceLog.Record(CutsceneTraceKind.Started, request.CutsceneId, 0.0, $"Started (duration={index.Duration:0.00}s, priority={request.Priority}).");
            CutsceneStarted?.Invoke(context);

            if (index.Duration <= 0.0)
            {
                CompleteActiveSession(skipped: false);
            }
        }

        private void ApplyDynamicBindings(ActiveSession session)
        {
            if (session.Request.Timeline == null || session.Director == null)
            {
                return;
            }

            int outputIndex = 0;
            foreach (TrackAsset track in session.Request.Timeline.GetOutputTracks())
            {
                if (track == null)
                {
                    outputIndex++;
                    continue;
                }

                Type expectedType = GetTrackBindingType(track);
                UnityEngine.Object resolved = null;

                if (session.Request.Asset != null)
                {
                    CutsceneTrackBindingEntry entry = session.Request.Asset.FindBindingEntry(track, outputIndex);
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.actorId))
                    {
                        resolved = ActorRegistry.Resolve(entry.actorId, expectedType, session.Request.ActorOverrides);
                        if (resolved != null)
                        {
                            session.Director.SetGenericBinding(track, resolved);
                            session.BoundTracks[track] = resolved;
                            TraceLog.Record(CutsceneTraceKind.Binding, session.Request.CutsceneId, 0.0, $"Bound track '{track.name}' -> actor '{entry.actorId}' ({resolved.name}).");
                        }
                        else if (!entry.isOptional)
                        {
                            TraceLog.Record(CutsceneTraceKind.Warning, session.Request.CutsceneId, 0.0, $"Missing actor '{entry.actorId}' for track '{track.name}'.");
                        }
                    }
                }
                else if (session.Request.ActorOverrides != null &&
                         session.Request.ActorOverrides.TryGetValue(track.name, out UnityEngine.Object overrideObj))
                {
                    resolved = CutsceneActorRegistry.CoerceObjectToType(overrideObj, expectedType);
                    if (resolved != null)
                    {
                        session.Director.SetGenericBinding(track, resolved);
                        session.BoundTracks[track] = resolved;
                    }
                }

                if (resolved == null)
                {
                    UnityEngine.Object existing = session.Director.GetGenericBinding(track);
                    if (existing != null)
                    {
                        session.BoundTracks[track] = existing;
                    }
                }

                outputIndex++;
            }
        }

        private void ProcessInput(float unscaledDeltaTime)
        {
            if (InputProvider == null || _active == null)
            {
                return;
            }

            if (_active.Handle.State == CutscenePlaybackState.WaitingForSignal && InputProvider.WasAdvancePressedThisFrame)
            {
                Advance();
                return;
            }

            bool wantFastForward = InputProvider.IsFastForwardHeld;
            if (wantFastForward != _isFastForwarding)
            {
                IsFastForwarding = wantFastForward;
            }

            if (_active.Request.SkipMode == CutsceneSkipMode.Instant)
            {
                if (InputProvider.WasSkipPressedThisFrame)
                {
                    TrySkip();
                }
            }
            else if (_active.Request.SkipMode == CutsceneSkipMode.HoldToSkip)
            {
                if (InputProvider.IsSkipHeld)
                {
                    _active.HoldSkipElapsed += unscaledDeltaTime;
                    OverlayPresenter?.SetSkipProgress(HoldToSkipProgress);
                    if (_active.HoldSkipElapsed >= _active.Request.HoldToSkipDuration)
                    {
                        TrySkip();
                    }
                }
                else if (_active.HoldSkipElapsed > 0f)
                {
                    _active.HoldSkipElapsed = 0f;
                    OverlayPresenter?.SetSkipProgress(0f);
                }
            }
        }

        private void ProcessCrossedMarkers(double prevTime, double currentTime)
        {
            if (_active == null || currentTime < prevTime)
            {
                return;
            }

            for (int i = 0; i < _active.Index.WaitMarkers.Count; i++)
            {
                WaitForSignalMarker marker = _active.Index.WaitMarkers[i];
                if (marker.time > prevTime && marker.time <= currentTime && _active.FiredWaitMarkers.Add(i))
                {
                    _active.Director.time = marker.time;
                    _active.Director.Evaluate();
                    RequestWaitForSignal(marker.SignalId, marker.TimeoutSeconds);
                    return;
                }
            }

            for (int i = 0; i < _active.Index.JumpMarkers.Count; i++)
            {
                JumpToLabelMarker marker = _active.Index.JumpMarkers[i];
                if (marker.time > prevTime && marker.time <= currentTime)
                {
                    if (TryExecuteJumpMarker(i, marker))
                    {
                        return;
                    }
                }
            }
        }

        private bool TryExecuteJumpMarker(int markerIndex, JumpToLabelMarker marker)
        {
            if (_active == null || marker == null)
            {
                return false;
            }

            _active.JumpCounts.TryGetValue(markerIndex, out int count);
            if (marker.MaxJumpCount > 0 && count >= marker.MaxJumpCount)
            {
                return false;
            }

            _active.JumpCounts[markerIndex] = count + 1;
            return JumpToLabel(marker.TargetLabel);
        }

        private void CompleteActiveSession(bool skipped)
        {
            ActiveSession finished = _active;
            _active = null;
            _isFastForwarding = false;

            if (finished.Director != null)
            {
                finished.Director.Stop();
                CutsceneGraphContextRegistry.Unbind(finished.Director);
            }

            SubtitlePresenter?.HideSubtitle();
            OverlayPresenter?.ResetOverlay();
            ReleaseLocks(finished.Request.LockFlags, finished.Context);

            if (finished.Request.PlayOnce)
            {
                HistoryStore?.MarkPlayed(finished.Request.CutsceneId);
            }

            TraceLog.Record(CutsceneTraceKind.Completed, finished.Request.CutsceneId, finished.Index.Duration, $"Completed (skipped={skipped}).");
            finished.Handle.NotifyCompleted(CutscenePlaybackState.Completed, skipped);
            CutsceneCompleted?.Invoke(finished.Context, skipped);

            StartNextQueued();
        }

        private void CancelActiveSession(bool startNextQueued)
        {
            ActiveSession cancelled = _active;
            _active = null;
            _isFastForwarding = false;

            if (cancelled == null)
            {
                return;
            }

            if (cancelled.Director != null)
            {
                cancelled.Director.Stop();
                CutsceneGraphContextRegistry.Unbind(cancelled.Director);
            }

            SubtitlePresenter?.HideSubtitle();
            OverlayPresenter?.ResetOverlay();
            ReleaseLocks(cancelled.Request.LockFlags, cancelled.Context);

            TraceLog.Record(CutsceneTraceKind.Cancelled, cancelled.Request.CutsceneId, cancelled.Context.CurrentTime, "Cancelled.");
            cancelled.Handle.NotifyCompleted(CutscenePlaybackState.Cancelled, false);
            CutsceneCancelled?.Invoke(cancelled.Context);

            if (startNextQueued)
            {
                StartNextQueued();
            }
        }

        private void StartNextQueued()
        {
            while (_queue.Count > 0)
            {
                PendingItem next = _queue[0];
                _queue.RemoveAt(0);

                if (next.Request.PlayOnce && HistoryStore != null && HistoryStore.HasPlayed(next.Request.CutsceneId))
                {
                    next.Handle.NotifyCompleted(CutscenePlaybackState.Completed, false);
                    continue;
                }

                PlayableDirector dir = next.Request.ExplicitDirector != null ? next.Request.ExplicitDirector : _defaultDirector;
                if (dir == null || next.Request.Timeline == null)
                {
                    next.Handle.NotifyCompleted(CutscenePlaybackState.Cancelled, false);
                    continue;
                }

                StartSession(next.Request, next.Handle, dir);
                return;
            }
        }

        private void ClearQueue(bool cancelHandles)
        {
            if (cancelHandles)
            {
                for (int i = 0; i < _queue.Count; i++)
                {
                    _queue[i].Handle.NotifyCompleted(CutscenePlaybackState.Cancelled, false);
                }
            }
            _queue.Clear();
        }

        private void AcquireLocks(CutsceneLockFlags flags, CutsceneContext context)
        {
            if (flags == CutsceneLockFlags.None)
            {
                return;
            }

            CutsceneLockFlags newlyAcquired = CutsceneLockFlags.None;
            foreach (CutsceneLockFlags bit in EnumerateLockBits(flags))
            {
                _lockRefCounts.TryGetValue(bit, out int count);
                _lockRefCounts[bit] = count + 1;
                if (count == 0)
                {
                    newlyAcquired |= bit;
                }
            }

            if (newlyAcquired != CutsceneLockFlags.None)
            {
                for (int i = 0; i < _gates.Count; i++)
                {
                    _gates[i].ApplyLocks(newlyAcquired, context);
                }

                TraceLog.Record(CutsceneTraceKind.Lock, context.CutsceneId, context.CurrentTime, $"Acquired locks: {newlyAcquired}");
                ActiveLocksChanged?.Invoke(ActiveLocks);
            }
        }

        private void ReleaseLocks(CutsceneLockFlags flags, CutsceneContext context)
        {
            if (flags == CutsceneLockFlags.None)
            {
                return;
            }

            CutsceneLockFlags newlyReleased = CutsceneLockFlags.None;
            foreach (CutsceneLockFlags bit in EnumerateLockBits(flags))
            {
                if (_lockRefCounts.TryGetValue(bit, out int count) && count > 0)
                {
                    count--;
                    _lockRefCounts[bit] = count;
                    if (count == 0)
                    {
                        newlyReleased |= bit;
                    }
                }
            }

            if (newlyReleased != CutsceneLockFlags.None)
            {
                for (int i = 0; i < _gates.Count; i++)
                {
                    _gates[i].ReleaseLocks(newlyReleased, context);
                }

                TraceLog.Record(CutsceneTraceKind.Lock, context.CutsceneId, context.CurrentTime, $"Released locks: {newlyReleased}");
                ActiveLocksChanged?.Invoke(ActiveLocks);
            }
        }

        private void ApplyDirectorSpeed()
        {
            if (_active == null || _active.Director == null || !_active.Director.playableGraph.IsValid())
            {
                return;
            }

            if (_active.Handle.State == CutscenePlaybackState.Playing)
            {
                double speed = _playbackSpeed * (_isFastForwarding ? _active.Request.FastForwardMultiplier : 1f);
                _active.Director.playableGraph.GetRootPlayable(0).SetSpeed(speed);
            }
        }

        private static IEnumerable<CutsceneLockFlags> EnumerateLockBits(CutsceneLockFlags flags)
        {
            if ((flags & CutsceneLockFlags.PlayerInput) != 0) yield return CutsceneLockFlags.PlayerInput;
            if ((flags & CutsceneLockFlags.AI) != 0) yield return CutsceneLockFlags.AI;
            if ((flags & CutsceneLockFlags.GameTime) != 0) yield return CutsceneLockFlags.GameTime;
            if ((flags & CutsceneLockFlags.HUD) != 0) yield return CutsceneLockFlags.HUD;
        }

        private static int IndexOfMarker<T>(IReadOnlyList<T> list, T item) where T : class
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i], item))
                {
                    return i;
                }
            }
            return -1;
        }

        private static Type GetTrackBindingType(TrackAsset track)
        {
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
