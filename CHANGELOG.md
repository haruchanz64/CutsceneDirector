# Changelog

All notable changes to `com.haruchanz64.cutscene-director` will be documented in this file.

## [1.0.0] - 2026-12-06

### Added
- Core runtime orchestration engine (`CutscenePlaybackEngine`, `CutsceneActorRegistry`, `CutsceneSkipController`, `CutsceneDryRunSimulator`, `CutsceneHistoryStore`, `CutsceneTraceLog`).
- Dual-mode authoring via reusable `CutsceneAsset` (`ScriptableObject`) and scene-embedded `CutsceneRig` (`PlayableDirector` wrapper), plus `CutsceneDirectorManager`, `CutsceneActor`, and `CutsceneTrigger`.
- Custom Unity Timeline tracks and markers: `CutsceneFlowMarkers` (`SkipCheckpointMarker`, `CutsceneLabelMarker`, `WaitForSignalMarker`, `JumpToLabelMarker`, `SkipLockTrack`), `ScreenOverlayTrack`, `SubtitleTrack`, `CutsceneEventTrack`, `CameraShotTrack`, and `CutsceneAudioTrack`.
- Built-in uGUI presenters (`BuiltInCutsceneOverlay`, `BuiltInSubtitlePresenter`, `BuiltInCutsceneAudioPlayer`).
- Optional `versionDefines`-guarded bridge assemblies: `CutsceneDirector.InputSystem` and `CutsceneDirector.EventScript`.
- 3-tab UI Toolkit Workbench (`Tools/CutsceneDirector/Cutscene Workbench`), `CutsceneValidator`, custom inspectors, and `GameObject/CutsceneDirector/` creation menus.
- Programmatic QuickStart Demo generator (`Samples~/QuickStartDemo`) and comprehensive EditMode NUnit test suite.
