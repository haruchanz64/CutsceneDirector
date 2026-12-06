using CutsceneDirector.Runtime.Components;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Data;
using CutsceneDirector.Runtime.Timeline;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Timeline;

namespace CutsceneDirector.Samples.SampleScene
{
    /// <summary>
    /// Builds and plays a self-contained runtime demo cutscene showcasing dynamic camera shots,
    /// fade/letterbox overlays, subtitles, skip locks, and skip-aware events.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(CutsceneDirectorManager))]
    public sealed class CutsceneSampleSceneController : MonoBehaviour
    {
        private CutsceneDirectorManager _manager;
        private CutsceneAsset _runtimeCutscene;
        private TimelineAsset _runtimeTimeline;

        private void OnEnable()
        {
            ApplyActiveRenderPipelineDefaultMaterial();
        }

        private void Awake()
        {
            ApplyActiveRenderPipelineDefaultMaterial();
            if (!Application.isPlaying) return;
            _manager = GetComponent<CutsceneDirectorManager>();
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            BuildRuntimeDemoCutscene();
            _manager.Play(_runtimeCutscene);
        }

        private void OnDestroy()
        {
            if (!Application.isPlaying) return;
            if (_runtimeCutscene != null) Destroy(_runtimeCutscene);
            if (_runtimeTimeline != null) Destroy(_runtimeTimeline);
        }

        private void BuildRuntimeDemoCutscene()
        {
            _runtimeTimeline = ScriptableObject.CreateInstance<TimelineAsset>();

            var overlayTrack = _runtimeTimeline.CreateTrack<ScreenOverlayTrack>(null, "Screen Overlay");
            var fadeClip = overlayTrack.CreateClip<ScreenOverlayClip>();
            fadeClip.start = 0.0;
            fadeClip.duration = 1.5;
            var fadeAsset = (ScreenOverlayClip)fadeClip.asset;
            fadeAsset.fadeColor = Color.black;
            fadeAsset.fadeAlpha = 1f;
            fadeAsset.fadeCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
            fadeAsset.letterboxAmount = 1f;

            var holdClip = overlayTrack.CreateClip<ScreenOverlayClip>();
            holdClip.start = 1.5;
            holdClip.duration = 6.5;
            var holdAsset = (ScreenOverlayClip)holdClip.asset;
            holdAsset.fadeAlpha = 0f;
            holdAsset.letterboxAmount = 1f;

            var subTrack = _runtimeTimeline.CreateTrack<SubtitleTrack>(null, "Subtitles");
            var sub1 = subTrack.CreateClip<SubtitleClip>();
            sub1.start = 0.5;
            sub1.duration = 3.0;
            var sub1Asset = (SubtitleClip)sub1.asset;
            sub1Asset.speakerName = "Director";
            sub1Asset.text = "Welcome to CutsceneDirector! Dynamic camera shots and letterbox are active.";

            var sub2 = subTrack.CreateClip<SubtitleClip>();
            sub2.start = 4.0;
            sub2.duration = 3.5;
            var sub2Asset = (SubtitleClip)sub2.asset;
            sub2Asset.speakerName = "Director";
            sub2Asset.text = "Click Advance or Skip in the top-left HUD to control playback.";
            sub2Asset.waitForAdvanceAtEnd = true;

            var camTrack = _runtimeTimeline.CreateTrack<CameraShotTrack>(null, "MainCamera");
            var shot1 = camTrack.CreateClip<CameraShotClip>();
            shot1.start = 0.0;
            shot1.duration = 3.8;
            var shot1Asset = (CameraShotClip)shot1.asset;
            shot1Asset.targetActorId = "ShotA";
            shot1Asset.fieldOfView = 55f;

            var shot2 = camTrack.CreateClip<CameraShotClip>();
            shot2.start = 3.5;
            shot2.duration = 4.5;
            var shot2Asset = (CameraShotClip)shot2.asset;
            shot2Asset.targetActorId = "ShotB";
            shot2Asset.fieldOfView = 38f;

            var lockTrack = _runtimeTimeline.CreateTrack<SkipLockTrack>(null, "Skip Locks");
            var lockClip = lockTrack.CreateClip<SkipLockClip>();
            lockClip.start = 0.0;
            lockClip.duration = 1.2;
            ((SkipLockClip)lockClip.asset).Reason = "Intro fade cannot be skipped.";

            _runtimeCutscene = ScriptableObject.CreateInstance<CutsceneAsset>();
            _runtimeCutscene.CutsceneId = "sample.intro";
            _runtimeCutscene.Timeline = _runtimeTimeline;
            _runtimeCutscene.Priority = 10;
            _runtimeCutscene.SkipMode = CutsceneSkipMode.Instant;
            _runtimeCutscene.SkipTarget = CutsceneSkipTarget.EndOfCutscene;
            _runtimeCutscene.TrackBindings.Add(new CutsceneTrackBindingEntry
            {
                trackName = "MainCamera",
                trackIndex = 2,
                expectedTypeName = nameof(Camera),
                actorId = "MainCamera",
                isOptional = false
            });
        }

        private void OnGUI()
        {
            if (!Application.isPlaying || _manager == null) return;
            GUILayout.BeginArea(new Rect(16f, 16f, 280f, 150f), "CutsceneDirector Sample", GUI.skin.window);
            if (GUILayout.Button("Replay Cutscene"))
            {
                _manager.StopActive(true);
                _manager.Play(_runtimeCutscene);
            }

            if (GUILayout.Button("Advance Subtitle"))
            {
                _manager.Advance();
            }

            if (GUILayout.Button("Skip Cutscene"))
            {
                _manager.TrySkip();
            }

            GUILayout.EndArea();
        }

        private static void ApplyActiveRenderPipelineDefaultMaterial()
        {
            var rp = GraphicsSettings.currentRenderPipeline ?? GraphicsSettings.defaultRenderPipeline;
            if (rp == null || rp.defaultMaterial == null) return;
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (renderer.sharedMaterial == null ||
                    renderer.sharedMaterial.name == "Default-Material" ||
                    renderer.sharedMaterial.shader == null ||
                    renderer.sharedMaterial.shader.name == "Hidden/InternalErrorShader")
                {
                    renderer.sharedMaterial = rp.defaultMaterial;
                }
            }
        }
    }
}
