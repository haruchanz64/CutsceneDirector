using System;
using CutsceneDirector.Runtime.Core;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Timeline
{
    /// <summary>
    /// Timeline track driving screen fades and cinematic letterbox bars via <see cref="ICutsceneOverlayPresenter"/>.
    /// </summary>
    [TrackColor(0.18f, 0.22f, 0.30f)]
    [TrackClipType(typeof(ScreenOverlayClip))]
    public sealed class ScreenOverlayTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            return ScriptPlayable<ScreenOverlayMixerBehaviour>.Create(graph, inputCount);
        }
    }

    /// <summary>
    /// Clip specifying fade color/alpha and letterbox amount over its duration.
    /// </summary>
    [Serializable]
    public sealed class ScreenOverlayClip : PlayableAsset, ITimelineClipAsset
    {
        [Header("Screen Fade")]
        public Color fadeColor = Color.black;
        [Range(0f, 1f)] public float fadeAlpha = 0f;
        public AnimationCurve fadeCurve = AnimationCurve.Constant(0f, 1f, 1f);

        [Header("Cinematic Letterbox")]
        [Range(0f, 1f)] public float letterboxAmount = 0f;
        public Color letterboxColor = Color.black;

        public ClipCaps clipCaps => ClipCaps.Blending;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<ScreenOverlayBehaviour>.Create(graph);
            ScreenOverlayBehaviour behaviour = playable.GetBehaviour();
            behaviour.fadeColor = fadeColor;
            behaviour.fadeAlpha = fadeAlpha;
            behaviour.fadeCurve = fadeCurve;
            behaviour.letterboxAmount = letterboxAmount;
            behaviour.letterboxColor = letterboxColor;
            return playable;
        }
    }

    public sealed class ScreenOverlayBehaviour : PlayableBehaviour
    {
        public Color fadeColor = Color.black;
        public float fadeAlpha;
        public AnimationCurve fadeCurve;
        public float letterboxAmount;
        public Color letterboxColor = Color.black;
    }

    public sealed class ScreenOverlayMixerBehaviour : PlayableBehaviour
    {
        private ICutsceneOverlayPresenter _lastPresenter;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            CutsceneContext context = CutsceneGraphContextRegistry.Resolve(playable);
            ICutsceneOverlayPresenter presenter = context?.Services?.OverlayPresenter;
            if (presenter == null)
            {
                return;
            }

            _lastPresenter = presenter;
            int inputCount = playable.GetInputCount();

            float totalWeight = 0f;
            float blendedFadeAlpha = 0f;
            Color blendedFadeColor = Color.clear;
            float blendedLetterbox = 0f;
            Color blendedLetterboxColor = Color.clear;

            for (int i = 0; i < inputCount; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight <= 0f)
                {
                    continue;
                }

                var inputPlayable = (ScriptPlayable<ScreenOverlayBehaviour>)playable.GetInput(i);
                ScreenOverlayBehaviour input = inputPlayable.GetBehaviour();
                double duration = inputPlayable.GetDuration();
                float normalizedTime = duration > 0.0
                    ? Mathf.Clamp01((float)(inputPlayable.GetTime() / duration))
                    : 1f;

                float curveMult = input.fadeCurve != null ? Mathf.Clamp01(input.fadeCurve.Evaluate(normalizedTime)) : 1f;
                float effectiveAlpha = Mathf.Clamp01(input.fadeAlpha * curveMult);

                blendedFadeAlpha += effectiveAlpha * weight;
                blendedFadeColor += input.fadeColor * weight;
                blendedLetterbox += Mathf.Clamp01(input.letterboxAmount) * weight;
                blendedLetterboxColor += input.letterboxColor * weight;
                totalWeight += weight;
            }

            if (totalWeight > 0f)
            {
                Color finalFadeColor = blendedFadeColor / totalWeight;
                Color finalLetterboxColor = blendedLetterboxColor / totalWeight;
                presenter.SetFade(finalFadeColor, Mathf.Clamp01(blendedFadeAlpha));
                presenter.SetLetterbox(Mathf.Clamp01(blendedLetterbox), finalLetterboxColor);
            }
            else
            {
                presenter.SetFade(Color.black, 0f);
                presenter.SetLetterbox(0f, Color.black);
            }
        }

        public override void OnGraphStop(Playable playable)
        {
            if (_lastPresenter != null)
            {
                _lastPresenter.ResetOverlay();
                _lastPresenter = null;
            }
        }
    }
}
