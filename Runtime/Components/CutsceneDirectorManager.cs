using System;
using System.Collections.Generic;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Data;
using CutsceneDirector.Runtime.Engine;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;

namespace CutsceneDirector.Runtime.Components
{
    [Serializable] public sealed class CutsceneContextUnityEvent : UnityEvent<CutsceneContext> { }
    [Serializable] public sealed class CutsceneCompletedUnityEvent : UnityEvent<CutsceneContext, bool> { }
    [Serializable] public sealed class CutsceneNamedUnityEvent : UnityEvent<string, string, bool> { }
    [Serializable] public sealed class CutsceneLocksUnityEvent : UnityEvent<CutsceneLockFlags> { }
    [Serializable] public sealed class CutsceneSignalUnityEvent : UnityEvent<string> { }

    /// <summary>
    /// Central scene MonoBehaviour hosting <see cref="CutscenePlaybackEngine"/>, an owned <see cref="PlayableDirector"/>,
    /// built-in or custom presenters, gameplay lock gates, and Inspector UnityEvents.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayableDirector))]
    public sealed class CutsceneDirectorManager : MonoBehaviour, INotificationReceiver
    {
        public static CutsceneDirectorManager ActiveInstance { get; private set; }

        /// <summary>
        /// Shared actor registry populated automatically by active <see cref="CutsceneActor"/> components.
        /// </summary>
        public static CutsceneActorRegistry SharedActorRegistry { get; } = new CutsceneActorRegistry();

        [Header("Lifecycle & History")]
        [SerializeField] private bool persistAcrossScenes;
        [SerializeField] private bool usePlayerPrefsHistory;
        [SerializeField] private string playerPrefsPrefix = "CutsceneDirector.Played.";
        [SerializeField] [Min(32)] private int traceCapacity = 512;

        [Header("Optional Custom Services (Auto-discovered on this GameObject/children if empty)")]
        [SerializeField] private MonoBehaviour subtitlePresenterBehaviour;
        [SerializeField] private MonoBehaviour overlayPresenterBehaviour;
        [SerializeField] private MonoBehaviour audioPresenterBehaviour;
        [SerializeField] private MonoBehaviour inputProviderBehaviour;
        [SerializeField] private List<MonoBehaviour> lockGateBehaviours = new List<MonoBehaviour>();

        [Header("Inspector Events")]
        public CutsceneContextUnityEvent onCutsceneStarted = new CutsceneContextUnityEvent();
        public CutsceneCompletedUnityEvent onCutsceneCompleted = new CutsceneCompletedUnityEvent();
        public CutsceneContextUnityEvent onCutsceneCancelled = new CutsceneContextUnityEvent();
        public CutsceneNamedUnityEvent onNamedEvent = new CutsceneNamedUnityEvent();
        public CutsceneLocksUnityEvent onLocksChanged = new CutsceneLocksUnityEvent();
        public CutsceneSignalUnityEvent onWaitingForSignal = new CutsceneSignalUnityEvent();

        private PlayableDirector _director;
        private CutscenePlaybackEngine _engine;

        public CutscenePlaybackEngine Engine
        {
            get
            {
                EnsureInitialized();
                return _engine;
            }
        }

        public PlayableDirector Director
        {
            get
            {
                if (_director == null)
                {
                    _director = GetComponent<PlayableDirector>();
                }
                return _director;
            }
        }

        private void Awake()
        {
            if (ActiveInstance != null && ActiveInstance != this)
            {
                if (persistAcrossScenes)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            ActiveInstance = this;
            if (persistAcrossScenes)
            {
                DontDestroyOnLoad(gameObject);
            }

            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (ActiveInstance == this)
            {
                ActiveInstance = null;
            }

            if (_engine != null)
            {
                _engine.StopActive(clearQueue: true);
            }
        }

        private void Update()
        {
            if (_engine != null)
            {
                _engine.Tick(Time.deltaTime, Time.unscaledDeltaTime);
            }
        }

        public void EnsureInitialized()
        {
            if (_engine != null)
            {
                return;
            }

            _director = GetComponent<PlayableDirector>();
            _director.playOnAwake = false;

            ICutsceneHistoryStore history = usePlayerPrefsHistory
                ? (ICutsceneHistoryStore)new PlayerPrefsCutsceneHistoryStore(playerPrefsPrefix)
                : new InMemoryCutsceneHistoryStore();

            _engine = new CutscenePlaybackEngine(
                _director,
                SharedActorRegistry,
                history,
                new CutsceneTraceLog(traceCapacity));

            _engine.SubtitlePresenter = ResolveService<ISubtitlePresenter>(subtitlePresenterBehaviour);
            _engine.OverlayPresenter = ResolveService<ICutsceneOverlayPresenter>(overlayPresenterBehaviour);
            _engine.AudioPresenter = ResolveService<ICutsceneAudioPresenter>(audioPresenterBehaviour);
            _engine.InputProvider = ResolveService<ICutsceneInputProvider>(inputProviderBehaviour);

            if (lockGateBehaviours != null)
            {
                for (int i = 0; i < lockGateBehaviours.Count; i++)
                {
                    if (lockGateBehaviours[i] is ICutsceneGate gate)
                    {
                        _engine.RegisterGate(gate);
                    }
                }
            }

            ICutsceneGate[] childGates = GetComponentsInChildren<ICutsceneGate>(true);
            for (int i = 0; i < childGates.Length; i++)
            {
                _engine.RegisterGate(childGates[i]);
            }

            _engine.CutsceneStarted += ctx => onCutsceneStarted?.Invoke(ctx);
            _engine.CutsceneCompleted += (ctx, skipped) => onCutsceneCompleted?.Invoke(ctx, skipped);
            _engine.CutsceneCancelled += ctx => onCutsceneCancelled?.Invoke(ctx);
            _engine.NamedEventEmitted += (_, name, payload, bySkip) => onNamedEvent?.Invoke(name, payload, bySkip);
            _engine.ActiveLocksChanged += flags => onLocksChanged?.Invoke(flags);
            _engine.WaitingForSignalChanged += (_, signalId) => onWaitingForSignal?.Invoke(signalId);
        }

        public CutsceneHandle Play(CutsceneAsset asset, IReadOnlyDictionary<string, UnityEngine.Object> actorOverrides = null)
        {
            return Engine.Play(asset, actorOverrides);
        }

        public CutsceneHandle Play(CutscenePlayRequest request)
        {
            return Engine.Play(request);
        }

        public bool TrySkip() => Engine.TrySkip();
        public void Pause() => Engine.Pause();
        public void Resume() => Engine.Resume();
        public bool Advance() => Engine.Advance();
        public bool NotifySignal(string signalId) => Engine.NotifySignal(signalId);
        public bool JumpToLabel(string label) => Engine.JumpToLabel(label);
        public void StopActive(bool clearQueue = false) => Engine.StopActive(clearQueue);

        public void OnNotify(Playable origin, INotification notification, object context)
        {
            _engine?.OnTimelineNotification(notification);
        }

        private T ResolveService<T>(MonoBehaviour explicitTarget) where T : class
        {
            if (explicitTarget is T typed)
            {
                return typed;
            }

            return GetComponentInChildren<T>(true);
        }
    }
}
