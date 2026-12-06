using System.Collections.Generic;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Data;
using CutsceneDirector.Runtime.Engine;
using CutsceneDirector.Runtime.Timeline;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Tests
{
    public sealed class CutsceneSkipAndFlowTests
    {
        private sealed class MockInputProvider : ICutsceneInputProvider
        {
            public bool IsSkipHeld { get; set; }
            public bool WasSkipPressedThisFrame { get; set; }
            public bool IsFastForwardHeld { get; set; }
            public bool WasAdvancePressedThisFrame { get; set; }
        }

        private GameObject _host;
        private PlayableDirector _director;
        private readonly List<UnityEngine.Object> _createdAssets = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("CutsceneFlowTestHost");
            _director = _host.AddComponent<PlayableDirector>();
            _director.playOnAwake = false;
            _director.timeUpdateMode = DirectorUpdateMode.Manual;
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }

            for (int i = 0; i < _createdAssets.Count; i++)
            {
                if (_createdAssets[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdAssets[i]);
                }
            }
            _createdAssets.Clear();
        }

        [Test]
        public void SkipLock_BlocksSkipInsideWindow_AndAllowsCheckpointAndExecuteOnSkipAfterwards()
        {
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            _createdAssets.Add(timeline);

            SkipLockTrack lockTrack = timeline.CreateTrack<SkipLockTrack>(null, "Locks");
            TimelineClip lockClip = lockTrack.CreateClip<SkipLockClip>();
            lockClip.start = 0.0;
            lockClip.duration = 2.0;

            CutsceneEventTrack eventTrack = timeline.CreateTrack<CutsceneEventTrack>(null, "Events");
            TimelineClip e1 = eventTrack.CreateClip<CutsceneEventClip>();
            e1.start = 3.0;
            e1.duration = 0.5;
            var c1 = (CutsceneEventClip)e1.asset;
            c1.eventName = "MustRun";
            c1.skipPolicy = CutsceneSkipEventPolicy.ExecuteOnSkip;

            TimelineClip e2 = eventTrack.CreateClip<CutsceneEventClip>();
            e2.start = 3.5;
            e2.duration = 0.5;
            var c2 = (CutsceneEventClip)e2.asset;
            c2.eventName = "IgnoreMe";
            c2.skipPolicy = CutsceneSkipEventPolicy.IgnoreOnSkip;

            TimelineClip e3 = eventTrack.CreateClip<CutsceneEventClip>();
            e3.start = 7.0;
            e3.duration = 1.0;
            var c3 = (CutsceneEventClip)e3.asset;
            c3.eventName = "LateEvent";
            c3.skipPolicy = CutsceneSkipEventPolicy.ExecuteOnSkip;

            timeline.CreateMarkerTrack();
            MarkerTrack markers = timeline.markerTrack;
            markers.CreateMarker<SkipCheckpointMarker>(5.0);

            var asset = ScriptableObject.CreateInstance<CutsceneAsset>();
            _createdAssets.Add(asset);
            asset.CutsceneId = "SkipFlow";
            asset.Timeline = timeline;
            asset.SkipMode = CutsceneSkipMode.Instant;
            asset.SkipTarget = CutsceneSkipTarget.NextCheckpoint;

            var engine = new CutscenePlaybackEngine(_director);
            var firedEvents = new List<string>();
            engine.NamedEventEmitted += (_, name, __, bySkip) => firedEvents.Add($"{name}:{bySkip}");

            CutsceneHandle handle = engine.Play(asset);

            // At t=0.5s, inside SkipLock [0..2], skip must be blocked
            engine.Tick(0.5f, 0.5f);
            Assert.IsFalse(engine.TrySkip());

            // Advance past SkipLock to t=2.5s, skip should jump to checkpoint at 5.0s and fire MustRun only
            engine.Tick(2.0f, 2.0f);
            Assert.IsTrue(engine.TrySkip());
            Assert.AreEqual(5.0, _director.time, 0.01);
            Assert.IsFalse(handle.IsFinished);
            CollectionAssert.AreEqual(new[] { "MustRun:True" }, firedEvents);

            // Second skip from 5.0s jumps to end (8.0s), firing LateEvent and completing
            Assert.IsTrue(engine.TrySkip());
            Assert.IsTrue(handle.IsFinished);
            Assert.IsTrue(handle.WasSkipped);
            CollectionAssert.AreEqual(new[] { "MustRun:True", "LateEvent:True" }, firedEvents);
        }

        [Test]
        public void WaitForSignalMarker_PausesUntilSignalReceived_AndHoldToSkipWorks()
        {
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            _createdAssets.Add(timeline);

            ScreenOverlayTrack track = timeline.CreateTrack<ScreenOverlayTrack>(null, "Overlay");
            TimelineClip clip = track.CreateClip<ScreenOverlayClip>();
            clip.start = 0.0;
            clip.duration = 4.0;

            timeline.CreateMarkerTrack();
            MarkerTrack markers = timeline.markerTrack;
            WaitForSignalMarker wait = markers.CreateMarker<WaitForSignalMarker>(1.0);
            wait.SignalId = "DialogueDone";

            var asset = ScriptableObject.CreateInstance<CutsceneAsset>();
            _createdAssets.Add(asset);
            asset.CutsceneId = "WaitTest";
            asset.Timeline = timeline;
            asset.SkipMode = CutsceneSkipMode.HoldToSkip;
            asset.HoldToSkipDuration = 0.5f;

            var input = new MockInputProvider();
            var engine = new CutscenePlaybackEngine(_director) { InputProvider = input };
            CutsceneHandle handle = engine.Play(asset);

            engine.Tick(1.2f, 1.2f);
            Assert.AreEqual(CutscenePlaybackState.WaitingForSignal, engine.CurrentState);
            Assert.AreEqual("DialogueDone", engine.WaitingSignalId);

            // Wrong signal does not resume
            Assert.IsFalse(engine.NotifySignal("WrongSignal"));
            Assert.AreEqual(CutscenePlaybackState.WaitingForSignal, engine.CurrentState);

            // Matching signal resumes
            Assert.IsTrue(engine.NotifySignal("DialogueDone"));
            Assert.AreEqual(CutscenePlaybackState.Playing, engine.CurrentState);

            // Hold skip for 0.6s completes cutscene
            input.IsSkipHeld = true;
            engine.Tick(0.3f, 0.3f);
            Assert.IsFalse(handle.IsFinished);
            engine.Tick(0.3f, 0.3f);
            Assert.IsTrue(handle.IsFinished);
            Assert.IsTrue(handle.WasSkipped);
        }

        [Test]
        public void JumpToLabelMarker_RespectsMaxJumpCount_AndDryRunSimulatorMatches()
        {
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            _createdAssets.Add(timeline);

            ScreenOverlayTrack track = timeline.CreateTrack<ScreenOverlayTrack>(null, "Overlay");
            TimelineClip clip = track.CreateClip<ScreenOverlayClip>();
            clip.start = 0.0;
            clip.duration = 5.0;

            timeline.CreateMarkerTrack();
            MarkerTrack markers = timeline.markerTrack;
            CutsceneLabelMarker startLabel = markers.CreateMarker<CutsceneLabelMarker>(1.0);
            startLabel.Label = "LoopStart";

            JumpToLabelMarker jump = markers.CreateMarker<JumpToLabelMarker>(3.0);
            jump.TargetLabel = "LoopStart";
            jump.MaxJumpCount = 1;

            var asset = ScriptableObject.CreateInstance<CutsceneAsset>();
            _createdAssets.Add(asset);
            asset.CutsceneId = "JumpTest";
            asset.Timeline = timeline;

            var engine = new CutscenePlaybackEngine(_director);
            CutsceneHandle handle = engine.Play(asset);

            // Step to 3.1s -> jumps back to 1.0s (jump #1)
            engine.Tick(3.1f, 3.1f);
            Assert.AreEqual(1.0, _director.time, 0.01);

            // Step again past 3.0s -> maxJumpCount=1 already reached, continues to end
            engine.Tick(2.5f, 2.5f);
            Assert.AreEqual(3.5, _director.time, 0.01);

            engine.Tick(2.0f, 2.0f);
            Assert.IsTrue(handle.IsFinished);

            CutsceneSimulationReport report = CutsceneDryRunSimulator.Simulate(asset, simulateSkip: true, skipAtTime: 1.5);
            Assert.IsTrue(report.SkipAllowed);
            Assert.AreEqual(5.0, report.SkipLandingTime, 0.01);
            Assert.AreEqual(0, report.Warnings.Count);
        }
    }
}
