using System;
using CutsceneDirector.Runtime.Core;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Timeline
{
    /// <summary>
    /// Timeline track driving subtitles and dialogue cues via <see cref="ISubtitlePresenter"/>.
    /// </summary>
    [TrackColor(0.20f, 0.62f, 0.86f)]
    [TrackClipType(typeof(SubtitleClip))]
    public sealed class SubtitleTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            return ScriptPlayable<SubtitleMixerBehaviour>.Create(graph, inputCount);
        }
    }

    /// <summary>
    /// Subtitle clip with speaker name, text, optional localization key, and optional wait-for-advance pause.
    /// </summary>
    [Serializable]
    public sealed class SubtitleClip : PlayableAsset, ITimelineClipAsset
    {
        public string speakerName = string.Empty;
        [TextArea(2, 5)] public string text = string.Empty;
        public string localizationKey = string.Empty;
        public bool waitForAdvanceAtEnd;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<SubtitleBehaviour>.Create(graph);
            SubtitleBehaviour behaviour = playable.GetBehaviour();
            behaviour.speakerName = speakerName;
            behaviour.text = text;
            behaviour.localizationKey = localizationKey;
            behaviour.waitForAdvanceAtEnd = waitForAdvanceAtEnd;
            return playable;
        }
    }

    public sealed class SubtitleBehaviour : PlayableBehaviour
    {
        public string speakerName;
        public string text;
        public string localizationKey;
        public bool waitForAdvanceAtEnd;
        internal bool HasRequestedAdvance;
    }

    public sealed class SubtitleMixerBehaviour : PlayableBehaviour
    {
        private ISubtitlePresenter _lastPresenter;
        private bool _showingSubtitle;
        private int _lastActiveIndex = -1;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            CutsceneContext context = CutsceneGraphContextRegistry.Resolve(playable);
            ISubtitlePresenter presenter = context?.Services?.SubtitlePresenter;
            if (presenter == null && context?.Services == null)
            {
                return;
            }

            if (presenter != null)
            {
                _lastPresenter = presenter;
            }

            int inputCount = playable.GetInputCount();
            int bestIndex = -1;
            float bestWeight = 0f;

            for (int i = 0; i < inputCount; i++)
            {
                float w = playable.GetInputWeight(i);
                if (w > bestWeight)
                {
                    bestWeight = w;
                    bestIndex = i;
                }
            }

            if (bestIndex >= 0)
            {
                var inputPlayable = (ScriptPlayable<SubtitleBehaviour>)playable.GetInput(bestIndex);
                SubtitleBehaviour behaviour = inputPlayable.GetBehaviour();

                if (_lastActiveIndex != bestIndex)
                {
                    behaviour.HasRequestedAdvance = false;
                    _lastActiveIndex = bestIndex;
                }

                double duration = inputPlayable.GetDuration();
                double localTime = inputPlayable.GetTime();
                bool nearEnd = duration > 0.0 && (duration - localTime) <= 0.05;

                if (behaviour.waitForAdvanceAtEnd && nearEnd && !behaviour.HasRequestedAdvance)
                {
                    behaviour.HasRequestedAdvance = true;
                    context.Services.RequestWaitForSignal($"Subtitle:{bestIndex}", 0f);
                }

                presenter?.ShowSubtitle(new SubtitleCue
                {
                    speakerName = behaviour.speakerName,
                    text = behaviour.text,
                    localizationKey = behaviour.localizationKey,
                    waitingForAdvance = behaviour.waitForAdvanceAtEnd && behaviour.HasRequestedAdvance
                });
                _showingSubtitle = true;
            }
            else if (_showingSubtitle)
            {
                _lastActiveIndex = -1;
                _showingSubtitle = false;
                presenter?.HideSubtitle();
            }
        }

        public override void OnGraphStop(Playable playable)
        {
            if (_showingSubtitle && _lastPresenter != null)
            {
                _lastPresenter.HideSubtitle();
            }

            _showingSubtitle = false;
            _lastActiveIndex = -1;
            _lastPresenter = null;
        }
    }
}
