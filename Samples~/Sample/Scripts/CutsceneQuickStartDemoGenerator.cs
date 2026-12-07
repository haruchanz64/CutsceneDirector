#if UNITY_EDITOR
using System.IO;
using CutsceneDirector.Runtime.Components;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Data;
using CutsceneDirector.Runtime.Presentation;
using CutsceneDirector.Runtime.Timeline;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Samples.QuickStartDemo
{
    /// <summary>
    /// Programmatically generates a ready-to-play QuickStart demo scene and CutsceneAsset + TimelineAsset
    /// showcasing dynamic actor bindings, camera shots, fades/letterbox, subtitles, skip locks, checkpoints,
    /// wait-for-signal, and skip-aware events without committing binary scene bloat.
    /// </summary>
    public static class CutsceneQuickStartDemoGenerator
    {
        private const string OutputFolder = "Assets/CutsceneDirectorDemo";

        [MenuItem("Tools/Cutscene Director/Generate QuickStart Demo", false, 139)]
        public static void GenerateDemo()
        {
            Directory.CreateDirectory(OutputFolder);

            string timelinePath = $"{OutputFolder}/IntroDemoTimeline.playable";
            string assetPath = $"{OutputFolder}/IntroDemoCutscene.asset";

            TimelineAsset timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, timelinePath);

            // 1. Screen Overlay Track (Fade in + Letterbox)
            ScreenOverlayTrack overlayTrack = timeline.CreateTrack<ScreenOverlayTrack>(null, "Screen Overlay");
            TimelineClip fadeInClip = overlayTrack.CreateClip<ScreenOverlayClip>();
            fadeInClip.start = 0.0;
            fadeInClip.duration = 2.0;
            fadeInClip.displayName = "Fade In & Letterbox";
            var fadeInAsset = (ScreenOverlayClip)fadeInClip.asset;
            fadeInAsset.fadeColor = Color.black;
            fadeInAsset.fadeAlpha = 1f;
            fadeInAsset.fadeCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
            fadeInAsset.letterboxAmount = 1f;

            TimelineClip holdLetterbox = overlayTrack.CreateClip<ScreenOverlayClip>();
            holdLetterbox.start = 2.0;
            holdLetterbox.duration = 6.0;
            holdLetterbox.displayName = "Hold Letterbox";
            var holdAsset = (ScreenOverlayClip)holdLetterbox.asset;
            holdAsset.fadeAlpha = 0f;
            holdAsset.letterboxAmount = 1f;

            // 2. Subtitle Track
            SubtitleTrack subTrack = timeline.CreateTrack<SubtitleTrack>(null, "Subtitles");
            TimelineClip sub1 = subTrack.CreateClip<SubtitleClip>();
            sub1.start = 0.5;
            sub1.duration = 3.0;
            sub1.displayName = "Line 1";
            var sub1Asset = (SubtitleClip)sub1.asset;
            sub1Asset.speakerName = "Commander";
            sub1Asset.text = "Welcome to CutsceneDirector. Notice the non-skippable intro lock and dynamic camera shots.";

            TimelineClip sub2 = subTrack.CreateClip<SubtitleClip>();
            sub2.start = 4.2;
            sub2.duration = 3.0;
            sub2.displayName = "Line 2 (Wait)";
            var sub2Asset = (SubtitleClip)sub2.asset;
            sub2Asset.speakerName = "Commander";
            sub2Asset.text = "Press Advance (or Space) to continue, or hold Skip to jump straight to the end!";
            sub2Asset.waitForAdvanceAtEnd = true;

            // 3. Camera Shot Track
            CameraShotTrack camTrack = timeline.CreateTrack<CameraShotTrack>(null, "MainCamera");
            TimelineClip shot1 = camTrack.CreateClip<CameraShotClip>();
            shot1.start = 0.0;
            shot1.duration = 4.0;
            shot1.displayName = "Wide Establishing Shot";
            var shot1Asset = (CameraShotClip)shot1.asset;
            shot1Asset.targetActorId = "ShotA";
            shot1Asset.fieldOfView = 55f;

            TimelineClip shot2 = camTrack.CreateClip<CameraShotClip>();
            shot2.start = 3.5;
            shot2.duration = 4.5;
            shot2.displayName = "Close-Up Shot";
            var shot2Asset = (CameraShotClip)shot2.asset;
            shot2Asset.targetActorId = "ShotB";
            shot2Asset.fieldOfView = 38f;

            // 4. SkipLock Track
            SkipLockTrack lockTrack = timeline.CreateTrack<SkipLockTrack>(null, "Skip Locks");
            TimelineClip lockClip = lockTrack.CreateClip<SkipLockClip>();
            lockClip.start = 0.0;
            lockClip.duration = 1.5;
            lockClip.displayName = "Intro Lock";
            ((SkipLockClip)lockClip.asset).Reason = "Initial fade-in cannot be skipped.";

            // 5. Skip-Aware Event Track
            CutsceneEventTrack evtTrack = timeline.CreateTrack<CutsceneEventTrack>(null, "Cutscene Events");
            TimelineClip evtClip = evtTrack.CreateClip<CutsceneEventClip>();
            evtClip.start = 7.5;
            evtClip.duration = 0.5;
            evtClip.displayName = "Grant Quest Flag";
            var evtAsset = (CutsceneEventClip)evtClip.asset;
            evtAsset.eventName = "IntroCutsceneCompletedFlag";
            evtAsset.payload = "Quest_01_Started";
            evtAsset.skipPolicy = CutsceneSkipEventPolicy.ExecuteOnSkip;

            // 6. Flow Markers on Marker Track
            timeline.CreateMarkerTrack();
            MarkerTrack markers = timeline.markerTrack;
            SkipCheckpointMarker cp = markers.CreateMarker<SkipCheckpointMarker>(4.0);
            cp.CheckpointId = "Act2";
            CutsceneLabelMarker label = markers.CreateMarker<CutsceneLabelMarker>(4.0);
            label.Label = "Act2";

            // 7. CutsceneAsset
            CutsceneAsset cutscene = ScriptableObject.CreateInstance<CutsceneAsset>();
            cutscene.CutsceneId = "demo.intro";
            cutscene.Timeline = timeline;
            cutscene.Priority = 10;
            cutscene.SkipMode = CutsceneSkipMode.HoldToSkip;
            cutscene.SkipTarget = CutsceneSkipTarget.EndOfCutscene;
            cutscene.HoldToSkipDuration = 0.6f;
            cutscene.LockFlags = CutsceneLockFlags.PlayerInput | CutsceneLockFlags.HUD;
            cutscene.TrackBindings.Add(new CutsceneTrackBindingEntry
            {
                trackName = "MainCamera",
                trackIndex = 2,
                expectedTypeName = nameof(Camera),
                actorId = "MainCamera",
                isOptional = false
            });

            AssetDatabase.CreateAsset(cutscene, assetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 8. Scene Hierarchy
            var managerGo = new GameObject("CutsceneDirectorManager", typeof(PlayableDirector), typeof(CutsceneDirectorManager), typeof(SampleCutsceneGate));
            new GameObject("CutsceneOverlay", typeof(BuiltInCutsceneOverlay)).transform.SetParent(managerGo.transform, false);
            new GameObject("CutsceneSubtitles", typeof(BuiltInSubtitlePresenter)).transform.SetParent(managerGo.transform, false);
            new GameObject("CutsceneAudio", typeof(BuiltInCutsceneAudioPlayer)).transform.SetParent(managerGo.transform, false);

            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera));
                camGo.tag = "MainCamera";
                mainCam = camGo.GetComponent<Camera>();
            }
            CutsceneActor camActor = mainCam.GetComponent<CutsceneActor>() ?? mainCam.gameObject.AddComponent<CutsceneActor>();
            camActor.ActorId = "MainCamera";

            var shotA = new GameObject("CameraShot_A", typeof(CutsceneActor));
            shotA.transform.SetPositionAndRotation(new Vector3(0f, 3f, -8f), Quaternion.Euler(12f, 0f, 0f));
            shotA.GetComponent<CutsceneActor>().ActorId = "ShotA";

            var shotB = new GameObject("CameraShot_B", typeof(CutsceneActor));
            shotB.transform.SetPositionAndRotation(new Vector3(2.5f, 1.8f, -3.5f), Quaternion.Euler(8f, -30f, 0f));
            shotB.GetComponent<CutsceneActor>().ActorId = "ShotB";

            var triggerGo = new GameObject("DemoCutsceneTrigger", typeof(CutsceneTrigger));
            var so = new SerializedObject(triggerGo.GetComponent<CutsceneTrigger>());
            so.FindProperty("cutsceneAsset").objectReferenceValue = cutscene;
            so.FindProperty("triggerMode").enumValueIndex = (int)CutsceneTriggerMode.OnStart;
            so.ApplyModifiedPropertiesWithoutUndo();

            Selection.activeObject = cutscene;
            Debug.Log($"[CutsceneDirector] QuickStart Demo created at '{OutputFolder}'. Enter Play Mode to test!", cutscene);
        }
    }
}
#endif
