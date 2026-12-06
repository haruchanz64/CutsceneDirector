using System;
using System.Collections.Generic;
using CutsceneDirector.Runtime.Components;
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
    public sealed class CutsceneEngineAndQueueTests
    {
        private sealed class RecordingGate : ICutsceneGate
        {
            public readonly List<CutsceneLockFlags> Applied = new List<CutsceneLockFlags>();
            public readonly List<CutsceneLockFlags> Released = new List<CutsceneLockFlags>();
            public CutsceneLockFlags Current;

            public void ApplyLocks(CutsceneLockFlags flags, CutsceneContext context)
            {
                Applied.Add(flags);
                Current |= flags;
            }

            public void ReleaseLocks(CutsceneLockFlags flags, CutsceneContext context)
            {
                Released.Add(flags);
                Current &= ~flags;
            }
        }

        private GameObject _host;
        private PlayableDirector _director;
        private readonly List<UnityEngine.Object> _createdAssets = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("CutsceneTestHost");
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

        private TimelineAsset CreateSimpleTimeline(double duration)
        {
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            _createdAssets.Add(timeline);
            var track = timeline.CreateTrack<ScreenOverlayTrack>(null, "Overlay");
            TimelineClip clip = track.CreateClip<ScreenOverlayClip>();
            clip.start = 0.0;
            clip.duration = duration;
            return timeline;
        }

        private CutsceneAsset CreateAsset(string id, double duration, int priority = 0, CutsceneInterruptionPolicy policy = CutsceneInterruptionPolicy.Queue)
        {
            var asset = ScriptableObject.CreateInstance<CutsceneAsset>();
            _createdAssets.Add(asset);
            asset.CutsceneId = id;
            asset.Timeline = CreateSimpleTimeline(duration);
            asset.Priority = priority;
            asset.InterruptionPolicy = policy;
            return asset;
        }

        [Test]
        public void PriorityQueue_PlaysHighestPriorityNext_ThenFifoForTies()
        {
            var engine = new CutscenePlaybackEngine(_director);
            var startedOrder = new List<string>();
            engine.CutsceneStarted += ctx => startedOrder.Add(ctx.CutsceneId);

            CutsceneAsset a = CreateAsset("A", 1.0, priority: 0);
            CutsceneAsset b = CreateAsset("B", 1.0, priority: 5);
            CutsceneAsset c = CreateAsset("C", 1.0, priority: 10);
            CutsceneAsset d = CreateAsset("D", 1.0, priority: 5);

            engine.Play(a);
            engine.Play(b);
            engine.Play(c);
            engine.Play(d);

            Assert.AreEqual(3, engine.PendingQueueCount);

            for (int i = 0; i < 4; i++)
            {
                engine.Tick(1.1f, 1.1f);
            }

            CollectionAssert.AreEqual(new[] { "A", "C", "B", "D" }, startedOrder);
            Assert.IsFalse(engine.IsPlaying);
        }

        [Test]
        public void InterruptionPolicies_InterruptIgnoreAndReplace_BehaveAsSpecified()
        {
            var engine = new CutscenePlaybackEngine(_director);

            CutsceneAsset first = CreateAsset("First", 2.0, priority: 5);
            CutsceneAsset ignored = CreateAsset("Ignored", 1.0, priority: 99, policy: CutsceneInterruptionPolicy.Ignore);
            CutsceneAsset interrupter = CreateAsset("Interrupter", 2.0, priority: 10, policy: CutsceneInterruptionPolicy.Interrupt);
            CutsceneAsset queued = CreateAsset("Queued", 1.0, priority: 1, policy: CutsceneInterruptionPolicy.Queue);
            CutsceneAsset replacer = CreateAsset("Replacer", 1.0, priority: 0, policy: CutsceneInterruptionPolicy.Replace);

            CutsceneHandle hFirst = engine.Play(first);
            CutsceneHandle hIgnored = engine.Play(ignored);
            Assert.AreEqual(CutscenePlaybackState.Cancelled, hIgnored.State);
            Assert.AreEqual("First", engine.ActiveContext.CutsceneId);

            CutsceneHandle hInterrupter = engine.Play(interrupter);
            Assert.AreEqual(CutscenePlaybackState.Cancelled, hFirst.State);
            Assert.AreEqual("Interrupter", engine.ActiveContext.CutsceneId);

            CutsceneHandle hQueued = engine.Play(queued);
            Assert.AreEqual(1, engine.PendingQueueCount);

            CutsceneHandle hReplacer = engine.Play(replacer);
            Assert.AreEqual(CutscenePlaybackState.Cancelled, hInterrupter.State);
            Assert.AreEqual(CutscenePlaybackState.Cancelled, hQueued.State);
            Assert.AreEqual(0, engine.PendingQueueCount);
            Assert.AreEqual("Replacer", engine.ActiveContext.CutsceneId);
            Assert.AreEqual(CutscenePlaybackState.Playing, hReplacer.State);
        }

        [Test]
        public void PlayOnceHistory_PreventsReplayUntilCleared()
        {
            var history = new InMemoryCutsceneHistoryStore();
            var engine = new CutscenePlaybackEngine(_director, historyStore: history);

            CutsceneAsset once = CreateAsset("IntroOnce", 0.5);
            once.PlayOnce = true;

            int starts = 0;
            engine.CutsceneStarted += _ => starts++;

            engine.Play(once);
            engine.Tick(0.6f, 0.6f);
            Assert.AreEqual(1, starts);
            Assert.IsTrue(history.HasPlayed("IntroOnce"));

            CutsceneHandle second = engine.Play(once);
            Assert.AreEqual(CutscenePlaybackState.Completed, second.State);
            Assert.AreEqual(1, starts);

            history.Clear("IntroOnce");
            engine.Play(once);
            Assert.AreEqual(2, starts);
        }

        [Test]
        public void LockGates_AcquireOnStart_AndReleaseOnCompleteOrCancel()
        {
            var engine = new CutscenePlaybackEngine(_director);
            var gate = new RecordingGate();
            engine.RegisterGate(gate);

            CutsceneAsset asset = CreateAsset("Locked", 1.0);
            asset.LockFlags = CutsceneLockFlags.PlayerInput | CutsceneLockFlags.HUD;

            engine.Play(asset);
            Assert.AreEqual(CutsceneLockFlags.PlayerInput | CutsceneLockFlags.HUD, engine.ActiveLocks);
            Assert.AreEqual(CutsceneLockFlags.PlayerInput | CutsceneLockFlags.HUD, gate.Current);

            engine.StopActive();
            Assert.AreEqual(CutsceneLockFlags.None, engine.ActiveLocks);
            Assert.AreEqual(CutsceneLockFlags.None, gate.Current);
        }

        [Test]
        public void DynamicActorRegistry_BindsCameraTrack_AndRespectsPerRequestOverride()
        {
            var registry = new CutsceneActorRegistry();
            var camGoA = new GameObject("CamA", typeof(Camera), typeof(CutsceneActor));
            var camGoB = new GameObject("CamB", typeof(Camera));
            _createdAssets.Add(camGoA);
            _createdAssets.Add(camGoB);

            CutsceneActor actorA = camGoA.GetComponent<CutsceneActor>();
            actorA.ActorId = "HeroCam";
            registry.Register(actorA);

            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            _createdAssets.Add(timeline);
            CameraShotTrack camTrack = timeline.CreateTrack<CameraShotTrack>(null, "MainCam");
            TimelineClip clip = camTrack.CreateClip<CameraShotClip>();
            clip.start = 0.0;
            clip.duration = 1.0;

            var asset = ScriptableObject.CreateInstance<CutsceneAsset>();
            _createdAssets.Add(asset);
            asset.CutsceneId = "BindTest";
            asset.Timeline = timeline;
            asset.TrackBindings.Add(new CutsceneTrackBindingEntry
            {
                trackName = "MainCam",
                trackIndex = 0,
                expectedTypeName = nameof(Camera),
                actorId = "HeroCam"
            });

            var engine = new CutscenePlaybackEngine(_director, actorRegistry: registry);
            engine.Play(asset);
            Assert.AreSame(camGoA.GetComponent<Camera>(), _director.GetGenericBinding(camTrack));

            engine.StopActive();
            var overrides = new Dictionary<string, UnityEngine.Object> { { "HeroCam", camGoB } };
            engine.Play(asset, overrides);
            Assert.AreSame(camGoB.GetComponent<Camera>(), _director.GetGenericBinding(camTrack));
        }
    }
}
