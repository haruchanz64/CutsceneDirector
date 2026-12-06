using System;
using CutsceneDirector.Runtime.Core;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Timeline
{
    /// <summary>
    /// Kind of audio cue triggered by <see cref="CutsceneAudioClip"/>.
    /// </summary>
    public enum CutsceneAudioCueKind
    {
        SfxOneShot = 0,
        BgmStart = 1,
        BgmStop = 2
    }

    /// <summary>
    /// Timeline track routing SFX and BGM cues through <see cref="ICutsceneAudioPresenter"/> with skip-safe policies.
    /// </summary>
    [TrackColor(0.24f, 0.74f, 0.45f)]
    [TrackClipType(typeof(CutsceneAudioClip))]
    public sealed class CutsceneAudioTrack : TrackAsset
    {
    }

    /// <summary>
    /// Clip triggering an SFX one-shot or BGM start/stop cue.
    /// </summary>
    [Serializable]
    public sealed class CutsceneAudioClip : PlayableAsset, ITimelineClipAsset
    {
        public CutsceneAudioCueKind cueKind = CutsceneAudioCueKind.SfxOneShot;
        public AudioClip audioClip;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0.25f, 3f)] public float pitch = 1f;
        [Min(0f)] public float fadeSeconds = 0.5f;
        public bool loop = true;
        public CutsceneSkipEventPolicy skipPolicy = CutsceneSkipEventPolicy.IgnoreOnSkip;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<CutsceneAudioBehaviour>.Create(graph);
            CutsceneAudioBehaviour behaviour = playable.GetBehaviour();
            behaviour.clip = this;
            return playable;
        }

        public void ExecuteDirect(CutsceneContext context)
        {
            ICutsceneAudioPresenter presenter = context?.Services?.AudioPresenter;
            if (presenter == null)
            {
                return;
            }

            switch (cueKind)
            {
                case CutsceneAudioCueKind.SfxOneShot:
                    if (audioClip != null)
                    {
                        presenter.PlaySfx(audioClip, volume, pitch);
                    }
                    break;
                case CutsceneAudioCueKind.BgmStart:
                    if (audioClip != null)
                    {
                        presenter.PlayBgm(audioClip, volume, fadeSeconds, loop);
                    }
                    break;
                case CutsceneAudioCueKind.BgmStop:
                    presenter.StopBgm(fadeSeconds);
                    break;
            }
        }
    }

    public sealed class CutsceneAudioBehaviour : PlayableBehaviour
    {
        public CutsceneAudioClip clip;
        private bool _hasTriggered;

        public override void OnBehaviourPlay(Playable playable, FrameData info)
        {
            if (_hasTriggered || clip == null)
            {
                return;
            }

            CutsceneContext context = CutsceneGraphContextRegistry.Resolve(playable);
            if (context == null)
            {
                return;
            }

            _hasTriggered = true;
            clip.ExecuteDirect(context);
        }

        public override void OnGraphStop(Playable playable)
        {
            _hasTriggered = false;
        }
    }
}
