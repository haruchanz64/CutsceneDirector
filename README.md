# CutsceneDirector (`com.haruchanz64.cutscene-director`)

A Unity 6 **Unity Timeline orchestration layer** wrapping `PlayableDirector` and `TimelineAsset` with production cutscene management: priority queuing, dynamic actor binding, skip checkpoints & non-skippable locks, gameplay lock gates, custom tracks/markers, built-in uGUI presenters, optional `InputSystem` and `EventScript` bridges, and a 3-tab UI Toolkit Workbench.

---

## Features

- **Dual-Mode Authoring**
  - **Reusable `CutsceneAsset`** (`ScriptableObject`) wrapping a `TimelineAsset` with dynamic `ActorId` track bindings.
  - **Scene-Embedded `CutsceneRig`** wrapping an existing scene `PlayableDirector` with direct scene bindings.
- **Runtime Orchestration (`CutscenePlaybackEngine`)**
  - Priority queue with `Queue`, `Interrupt`, `Ignore`, and `Replace` interruption policies.
  - Instant and hold-to-skip with `EndOfCutscene` or `NextCheckpoint` targeting, `SkipLockTrack` enforcement, chronological `ExecuteOnSkip` action evaluation, and final-state snapping.
  - Dynamic actor binding via `CutsceneActor` + `CutsceneActorRegistry` + per-request overrides.
  - Reference-counted gameplay locks (`CutsceneLockFlags`) via pluggable `ICutsceneGate` hooks.
  - Interactive `WaitForSignalMarker` pauses, `CutsceneLabelMarker` anchors, and loop-guarded `JumpToLabelMarker` branching.
  - Pluggable play-once history (`InMemoryCutsceneHistoryStore`, `PlayerPrefsCutsceneHistoryStore`, or custom `ICutsceneHistoryStore`).
- **Custom Unity Timeline Tracks & Markers**
  - **Flow:** `SkipCheckpointMarker`, `CutsceneLabelMarker`, `WaitForSignalMarker`, `JumpToLabelMarker`, `SkipLockTrack` / `SkipLockClip`.
  - **Screen Overlay:** `ScreenOverlayTrack` (fade color/curve + cinematic letterbox bars via `ICutsceneOverlayPresenter`).
  - **Subtitles:** `SubtitleTrack` (speaker, text, localization key, optional wait-for-advance via `ISubtitlePresenter`).
  - **Skip-Aware Events:** `CutsceneEventTrack` (named events + `[SerializeReference] ICutsceneAction` with `ExecuteOnSkip` / `IgnoreOnSkip`).
  - **Camera Shots:** `CameraShotTrack` (smooth position/rotation/FOV blending across shots with automatic camera restore on stop).
  - **Audio Cues:** `CutsceneAudioTrack` (SFX one-shots and BGM fade-in/out via `ICutsceneAudioPresenter` with skip policies).
- **Optional Zero-Coupling Bridges (`versionDefines`)**
  - `CutsceneDirector.InputSystem`: `InputSystemCutsceneInputAdapter` (enabled automatically when `com.unity.inputsystem` is installed).
  - `CutsceneDirector.EventScript`: `PlayCutsceneEventCommand` & `TriggerEventScriptCutsceneAction` (enabled automatically when `com.haruchanz64.event-scripting` is installed).
- **UI Toolkit Workbench (`Tools > Cutscene Director > Cutscene Workbench`)**
  - **Catalog & Validator** (project assets + scene rigs, missing bindings, broken jump labels, duplicate IDs).
  - **Dry-Run Simulator** (simulate skip locks, checkpoints, and `ExecuteOnSkip` actions in EditMode).
  - **Live Debugger** (Play Mode playback controls, scrub/speed sliders, signal trigger, active queue, track bindings, and filterable trace log).

---

## Quick Start

1. Create a manager in your scene via **GameObject > Cutscene Director > Create Cutscene Director Manager** (includes built-in uGUI Overlay, Subtitle, and Audio presenters).
2. Add `CutsceneActor` components to runtime actors/cameras and assign their `ActorId`.
3. Create a `CutsceneAsset` via **Assets > Create > CutsceneDirector > Cutscene Asset**, assign a `TimelineAsset`, and click **Sync Tracks from Timeline** in the Inspector.
4. Trigger it from a `CutsceneTrigger` component or in C#:
   ```csharp
   CutsceneHandle handle = CutsceneDirectorManager.ActiveInstance.Play(myCutsceneAsset);
   handle.Completed += h => Debug.Log($"Finished {h.CutsceneId} (skipped={h.WasSkipped})");
   ```
5. Open **Tools > Cutscene Director > Cutscene Workbench** to validate, dry-run simulate, or live-debug your cutscenes.

---

## License

MIT License — see [LICENSE.md](LICENSE.md).
