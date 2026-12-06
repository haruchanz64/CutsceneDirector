using System.Collections.Generic;
using CutsceneDirector.Editor.Validation;
using CutsceneDirector.Runtime.Data;
using CutsceneDirector.Runtime.Timeline;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Timeline;

namespace CutsceneDirector.Tests
{
    public sealed class CutsceneValidationTests
    {
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_created[i]);
                }
            }
            _created.Clear();
        }

        [Test]
        public void ValidateAsset_FlagsNullTimelineAndBrokenJumpLabel()
        {
            var asset = ScriptableObject.CreateInstance<CutsceneAsset>();
            _created.Add(asset);
            asset.CutsceneId = "ValidationCase";

            List<CutsceneValidationIssue> nullIssues = CutsceneValidator.ValidateAsset(asset);
            Assert.IsTrue(nullIssues.Exists(i => i.Severity == CutsceneValidationSeverity.Error && i.Message.Contains("TimelineAsset")));

            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            _created.Add(timeline);
            ScreenOverlayTrack overlay = timeline.CreateTrack<ScreenOverlayTrack>(null, "Overlay");
            TimelineClip clip = overlay.CreateClip<ScreenOverlayClip>();
            clip.start = 0.0;
            clip.duration = 2.0;

            timeline.CreateMarkerTrack();
            MarkerTrack markers = timeline.markerTrack;
            JumpToLabelMarker brokenJump = markers.CreateMarker<JumpToLabelMarker>(1.0);
            brokenJump.TargetLabel = "NonExistentLabel";

            asset.Timeline = timeline;
            List<CutsceneValidationIssue> flowIssues = CutsceneValidator.ValidateAsset(asset);
            Assert.IsTrue(flowIssues.Exists(i => i.Severity == CutsceneValidationSeverity.Error && i.Message.Contains("NonExistentLabel")));
        }

        [Test]
        public void SyncBindingsFromTimeline_PopulatesRequiredTracks_AndClearsBindingWarning()
        {
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            _created.Add(timeline);
            CameraShotTrack camTrack = timeline.CreateTrack<CameraShotTrack>(null, "MainCamera");
            TimelineClip clip = camTrack.CreateClip<CameraShotClip>();
            clip.start = 0.0;
            clip.duration = 2.0;

            var asset = ScriptableObject.CreateInstance<CutsceneAsset>();
            _created.Add(asset);
            asset.CutsceneId = "SyncTest";
            asset.Timeline = timeline;

            List<CutsceneValidationIssue> beforeSync = CutsceneValidator.ValidateAsset(asset);
            Assert.IsTrue(beforeSync.Exists(i => i.Severity == CutsceneValidationSeverity.Warning && i.Message.Contains("MainCamera")));

            int added = CutsceneValidator.SyncBindingsFromTimeline(asset);
            Assert.AreEqual(1, added);
            Assert.AreEqual(1, asset.TrackBindings.Count);
            Assert.AreEqual("MainCamera", asset.TrackBindings[0].trackName);
            Assert.AreEqual(nameof(Camera), asset.TrackBindings[0].expectedTypeName);

            asset.TrackBindings[0].actorId = "HeroCam";
            List<CutsceneValidationIssue> afterBind = CutsceneValidator.ValidateAsset(asset);
            Assert.AreEqual(0, afterBind.Count);
        }
    }
}
