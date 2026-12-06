using System;
using CutsceneDirector.Runtime.Core;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Timeline
{
    /// <summary>
    /// Timeline track emitting skip-aware named events and polymorphic <see cref="ICutsceneAction"/> callbacks.
    /// </summary>
    [TrackColor(0.95f, 0.62f, 0.18f)]
    [TrackClipType(typeof(CutsceneEventClip))]
    public sealed class CutsceneEventTrack : TrackAsset
    {
    }

    /// <summary>
    /// Clip that fires a named event and/or <see cref="ICutsceneAction"/> on entry, with configurable skip policy.
    /// </summary>
    [Serializable]
    public sealed class CutsceneEventClip : PlayableAsset, ITimelineClipAsset
    {
        public string eventName = "OnCutsceneEvent";
        public string payload = string.Empty;
        public CutsceneSkipEventPolicy skipPolicy = CutsceneSkipEventPolicy.ExecuteOnSkip;

        [SerializeReference] public ICutsceneAction action;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<CutsceneEventBehaviour>.Create(graph);
            CutsceneEventBehaviour behaviour = playable.GetBehaviour();
            behaviour.eventName = eventName;
            behaviour.payload = payload;
            behaviour.action = action;
            return playable;
        }

        /// <summary>
        /// Executes this clip's event and action directly (used by <c>CutsceneSkipController</c> on skip).
        /// </summary>
        public void ExecuteDirect(CutsceneContext context, bool triggeredBySkip)
        {
            if (context == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(eventName))
            {
                context.Services?.EmitNamedEvent(eventName, payload, triggeredBySkip);
            }

            action?.Execute(context, triggeredBySkip);
        }
    }

    public sealed class CutsceneEventBehaviour : PlayableBehaviour
    {
        public string eventName;
        public string payload;
        public ICutsceneAction action;

        private bool _hasTriggered;

        public override void OnBehaviourPlay(Playable playable, FrameData info)
        {
            if (_hasTriggered)
            {
                return;
            }

            CutsceneContext context = CutsceneGraphContextRegistry.Resolve(playable);
            if (context == null)
            {
                return;
            }

            _hasTriggered = true;
            if (!string.IsNullOrEmpty(eventName))
            {
                context.Services?.EmitNamedEvent(eventName, payload, triggeredBySkip: false);
            }

            action?.Execute(context, triggeredBySkip: false);
        }

        public override void OnGraphStop(Playable playable)
        {
            _hasTriggered = false;
        }
    }
}
