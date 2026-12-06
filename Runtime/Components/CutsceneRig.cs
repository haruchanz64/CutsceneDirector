using System.Collections.Generic;
using CutsceneDirector.Runtime.Core;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Components
{
    /// <summary>
    /// Scene-embedded cutscene wrapper attaching to an existing <see cref="PlayableDirector"/> with direct scene
    /// track bindings while participating in <see cref="CutsceneDirectorManager"/> queuing, skipping, and locking.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayableDirector))]
    public sealed class CutsceneRig : MonoBehaviour, INotificationReceiver
    {
        [Header("Identity & Scheduling")]
        [SerializeField] private string cutsceneId = string.Empty;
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

        private PlayableDirector _director;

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

        public string CutsceneId => string.IsNullOrWhiteSpace(cutsceneId) ? gameObject.name : cutsceneId.Trim();
        public TimelineAsset Timeline => Director != null ? Director.playableAsset as TimelineAsset : null;
        public CutsceneSkipMode SkipMode => skipMode;
        public CutsceneSkipTarget SkipTarget => skipTarget;
        public CutsceneLockFlags LockFlags => lockFlags;

        private void Awake()
        {
            if (Director != null)
            {
                Director.playOnAwake = false;
            }
        }

        public CutscenePlayRequest BuildRequest(IReadOnlyDictionary<string, UnityEngine.Object> actorOverrides = null)
        {
            return new CutscenePlayRequest
            {
                CutsceneId = CutsceneId,
                Timeline = Timeline,
                ExplicitDirector = Director,
                Priority = priority,
                InterruptionPolicy = interruptionPolicy,
                SkipMode = skipMode,
                SkipTarget = skipTarget,
                HoldToSkipDuration = holdToSkipDuration,
                FastForwardMultiplier = fastForwardMultiplier,
                LockFlags = lockFlags,
                PlayOnce = playOnce,
                UseUnscaledTime = useUnscaledTime,
                ActorOverrides = actorOverrides
            };
        }

        public CutsceneHandle Play(CutsceneDirectorManager manager = null, IReadOnlyDictionary<string, UnityEngine.Object> actorOverrides = null)
        {
            CutsceneDirectorManager target = manager != null ? manager : CutsceneDirectorManager.ActiveInstance;
            if (target == null)
            {
                Debug.LogWarning($"[CutsceneRig] No active CutsceneDirectorManager found to play '{CutsceneId}'.", this);
                return new CutsceneHandle(CutsceneId, CutscenePlaybackState.Cancelled);
            }

            return target.Play(BuildRequest(actorOverrides));
        }

        public void OnNotify(Playable origin, INotification notification, object context)
        {
            CutsceneDirectorManager.ActiveInstance?.Engine.OnTimelineNotification(notification);
        }
    }
}
