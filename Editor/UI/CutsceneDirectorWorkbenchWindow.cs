using System;
using System.Collections.Generic;
using CutsceneDirector.Editor.Validation;
using CutsceneDirector.Runtime.Components;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Data;
using CutsceneDirector.Runtime.Engine;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Timeline;
using UnityEngine.UIElements;

namespace CutsceneDirector.Editor.UI
{
    /// <summary>
    /// Three-tab UI Toolkit EditorWindow providing a Cutscene Catalog &amp; Validator,
    /// an EditMode Dry-Run &amp; Skip Simulator, and a Play Mode Live Runtime Debugger.
    /// </summary>
    public sealed class CutsceneDirectorWorkbenchWindow : EditorWindow
    {
        private enum WorkbenchTab
        {
            Catalog = 0,
            Simulator = 1,
            LiveDebugger = 2
        }

        private const string StyleSheetPath = "Packages/com.haruchanz64.cutscene-director/Editor/UI/CutsceneDirectorStyles.uss";

        private WorkbenchTab _activeTab = WorkbenchTab.Catalog;

        private Button _catalogTabBtn;
        private Button _simulatorTabBtn;
        private Button _debuggerTabBtn;

        private VisualElement _catalogView;
        private VisualElement _simulatorView;
        private VisualElement _debuggerView;

        // Catalog tab
        private ScrollView _catalogList;
        private Label _catalogSummaryLabel;

        // Simulator tab
        private ObjectField _simAssetField;
        private Toggle _simSkipToggle;
        private Slider _simSkipTimeSlider;
        private Label _simOutcomeLabel;
        private ScrollView _simStepsScroll;

        // Live Debugger tab
        private Label _liveStatusLabel;
        private Label _liveLocksLabel;
        private Slider _liveScrubSlider;
        private Slider _liveSpeedSlider;
        private TextField _liveSignalField;
        private VisualElement _liveQueueContainer;
        private VisualElement _liveBindingsContainer;
        private ScrollView _liveTraceScroll;
        private TextField _liveTraceFilter;
        private bool _updatingScrubSlider;
        private int _lastTraceCount = -1;

        [MenuItem("Tools/Cutscene Director/Cutscene Workbench", false, 138)]
        public static void OpenWindow()
        {
            var window = GetWindow<CutsceneDirectorWorkbenchWindow>();
            window.titleContent = new GUIContent("CutsceneDirector");
            window.minSize = new Vector2(540f, 420f);
            window.Show();
        }

        private void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.Clear();
            root.AddToClassList("cd-root");

            StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
            if (sheet != null)
            {
                root.styleSheets.Add(sheet);
            }

            BuildHeader(root);
            BuildTabBar(root);

            _catalogView = BuildCatalogTab();
            _simulatorView = BuildSimulatorTab();
            _debuggerView = BuildDebuggerTab();

            root.Add(_catalogView);
            root.Add(_simulatorView);
            root.Add(_debuggerView);

            SelectTab(_activeTab);
            RefreshCatalog();

            root.schedule.Execute(RefreshLiveDebugger).Every(150);
        }

        private void BuildHeader(VisualElement root)
        {
            var header = new VisualElement();
            header.AddToClassList("cd-header");

            var titleCol = new VisualElement();
            var title = new Label("CutsceneDirector Workbench");
            title.AddToClassList("cd-title");
            var sub = new Label("Unity Timeline orchestration, validation, skip simulation, and live debugging");
            sub.AddToClassList("cd-subtitle");
            titleCol.Add(title);
            titleCol.Add(sub);

            var refreshBtn = new Button(() =>
            {
                RefreshCatalog();
                RunSimulation();
                RefreshLiveDebugger();
            })
            {
                text = "Refresh"
            };

            header.Add(titleCol);
            header.Add(refreshBtn);
            root.Add(header);
        }

        private void BuildTabBar(VisualElement root)
        {
            var bar = new VisualElement();
            bar.AddToClassList("cd-tab-bar");

            _catalogTabBtn = new Button(() => SelectTab(WorkbenchTab.Catalog)) { text = "Catalog & Validator" };
            _simulatorTabBtn = new Button(() => SelectTab(WorkbenchTab.Simulator)) { text = "Dry-Run Simulator" };
            _debuggerTabBtn = new Button(() => SelectTab(WorkbenchTab.LiveDebugger)) { text = "Live Debugger" };

            _catalogTabBtn.AddToClassList("cd-tab-btn");
            _simulatorTabBtn.AddToClassList("cd-tab-btn");
            _debuggerTabBtn.AddToClassList("cd-tab-btn");

            bar.Add(_catalogTabBtn);
            bar.Add(_simulatorTabBtn);
            bar.Add(_debuggerTabBtn);
            root.Add(bar);
        }

        private void SelectTab(WorkbenchTab tab)
        {
            _activeTab = tab;

            _catalogTabBtn.EnableInClassList("cd-tab-btn--active", tab == WorkbenchTab.Catalog);
            _simulatorTabBtn.EnableInClassList("cd-tab-btn--active", tab == WorkbenchTab.Simulator);
            _debuggerTabBtn.EnableInClassList("cd-tab-btn--active", tab == WorkbenchTab.LiveDebugger);

            _catalogView.style.display = tab == WorkbenchTab.Catalog ? DisplayStyle.Flex : DisplayStyle.None;
            _simulatorView.style.display = tab == WorkbenchTab.Simulator ? DisplayStyle.Flex : DisplayStyle.None;
            _debuggerView.style.display = tab == WorkbenchTab.LiveDebugger ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private VisualElement BuildCatalogTab()
        {
            var view = new VisualElement { style = { flexGrow = 1 } };

            var summaryCard = new VisualElement();
            summaryCard.AddToClassList("cd-card");
            _catalogSummaryLabel = new Label("Scanning project...");
            _catalogSummaryLabel.AddToClassList("cd-muted");
            summaryCard.Add(_catalogSummaryLabel);
            view.Add(summaryCard);

            _catalogList = new ScrollView();
            _catalogList.AddToClassList("cd-scroll");
            view.Add(_catalogList);
            return view;
        }

        private void RefreshCatalog()
        {
            if (_catalogList == null)
            {
                return;
            }

            _catalogList.Clear();

            string[] guids = AssetDatabase.FindAssets("t:CutsceneAsset");
            CutsceneRig[] sceneRigs = UnityEngine.Object.FindObjectsByType<CutsceneRig>(FindObjectsSortMode.None);

            int totalErrors = 0;
            int totalWarnings = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                CutsceneAsset asset = AssetDatabase.LoadAssetAtPath<CutsceneAsset>(path);
                if (asset == null)
                {
                    continue;
                }

                List<CutsceneValidationIssue> issues = CutsceneValidator.ValidateAsset(asset, checkProjectDuplicates: true);
                CountIssues(issues, out int errs, out int warns);
                totalErrors += errs;
                totalWarnings += warns;

                _catalogList.Add(BuildAssetCard(asset, path, issues, errs, warns));
            }

            for (int i = 0; i < sceneRigs.Length; i++)
            {
                CutsceneRig rig = sceneRigs[i];
                List<CutsceneValidationIssue> issues = CutsceneValidator.ValidateRig(rig);
                CountIssues(issues, out int errs, out int warns);
                totalErrors += errs;
                totalWarnings += warns;

                _catalogList.Add(BuildRigCard(rig, issues, errs, warns));
            }

            if (guids.Length == 0 && sceneRigs.Length == 0)
            {
                var empty = new Label("No CutsceneAssets or scene CutsceneRigs found. Create one via Assets > Create > CutsceneDirector > Cutscene Asset or GameObject > CutsceneDirector.");
                empty.AddToClassList("cd-muted");
                _catalogList.Add(empty);
            }

            _catalogSummaryLabel.text =
                $"Assets: {guids.Length}  |  Scene Rigs: {sceneRigs.Length}  |  Errors: {totalErrors}  |  Warnings: {totalWarnings}";
        }

        private VisualElement BuildAssetCard(
            CutsceneAsset asset,
            string assetPath,
            List<CutsceneValidationIssue> issues,
            int errs,
            int warns)
        {
            var card = new VisualElement();
            card.AddToClassList("cd-card");

            var top = new VisualElement();
            top.AddToClassList("cd-row");

            var title = new Label($"{asset.GetEffectiveCutsceneId()}  (Asset)");
            title.AddToClassList("cd-section-title");
            title.style.marginBottom = 0;
            top.Add(title);

            top.Add(CreateStatusBadge(errs, warns));
            top.Add(new VisualElement { style = { flexGrow = 1 } });

            var selectBtn = new Button(() => Selection.activeObject = asset) { text = "Select" };
            var syncBtn = new Button(() =>
            {
                CutsceneValidator.SyncBindingsFromTimeline(asset);
                RefreshCatalog();
            })
            {
                text = "Sync Tracks"
            };
            var simBtn = new Button(() =>
            {
                _simAssetField.value = asset;
                SelectTab(WorkbenchTab.Simulator);
                RunSimulation();
            })
            {
                text = "Simulate"
            };

            top.Add(selectBtn);
            top.Add(syncBtn);
            top.Add(simBtn);
            card.Add(top);

            double duration = asset.Timeline != null ? asset.Timeline.duration : 0.0;
            var meta = new Label($"Path: {assetPath}  |  Duration: {duration:0.00}s  |  Priority: {asset.Priority}  |  Skip: {asset.SkipMode} ({asset.SkipTarget})  |  Bindings: {asset.TrackBindings.Count}");
            meta.AddToClassList("cd-muted");
            card.Add(meta);

            AppendIssues(card, issues);
            return card;
        }

        private VisualElement BuildRigCard(
            CutsceneRig rig,
            List<CutsceneValidationIssue> issues,
            int errs,
            int warns)
        {
            var card = new VisualElement();
            card.AddToClassList("cd-card");

            var top = new VisualElement();
            top.AddToClassList("cd-row");

            var title = new Label($"{rig.CutsceneId}  (Scene Rig)");
            title.AddToClassList("cd-section-title");
            title.style.marginBottom = 0;
            top.Add(title);

            top.Add(CreateStatusBadge(errs, warns));
            top.Add(new VisualElement { style = { flexGrow = 1 } });

            var selectBtn = new Button(() => Selection.activeObject = rig.gameObject) { text = "Select" };
            top.Add(selectBtn);
            card.Add(top);

            double duration = rig.Timeline != null ? rig.Timeline.duration : 0.0;
            var meta = new Label($"GameObject: {rig.gameObject.name}  |  Duration: {duration:0.00}s  |  Skip: {rig.SkipMode} ({rig.SkipTarget})");
            meta.AddToClassList("cd-muted");
            card.Add(meta);

            AppendIssues(card, issues);
            return card;
        }

        private VisualElement BuildSimulatorTab()
        {
            var view = new VisualElement { style = { flexGrow = 1 } };

            var controls = new VisualElement();
            controls.AddToClassList("cd-card");

            _simAssetField = new ObjectField("Cutscene Asset") { objectType = typeof(CutsceneAsset) };
            _simAssetField.RegisterValueChangedCallback(evt =>
            {
                var asset = evt.newValue as CutsceneAsset;
                float maxDur = asset != null && asset.Timeline != null ? Mathf.Max(0.1f, (float)asset.Timeline.duration) : 10f;
                _simSkipTimeSlider.highValue = maxDur;
                RunSimulation();
            });

            _simSkipToggle = new Toggle("Simulate Skip Attempt") { value = true };
            _simSkipToggle.RegisterValueChangedCallback(_ => RunSimulation());

            _simSkipTimeSlider = new Slider("Skip At Time (s)", 0f, 10f) { value = 0.5f, showInputField = true };
            _simSkipTimeSlider.RegisterValueChangedCallback(_ => RunSimulation());

            var runBtn = new Button(RunSimulation) { text = "Run Dry-Run Simulation" };
            runBtn.style.marginTop = 4;

            controls.Add(_simAssetField);
            controls.Add(_simSkipToggle);
            controls.Add(_simSkipTimeSlider);
            controls.Add(runBtn);
            view.Add(controls);

            var outcomeCard = new VisualElement();
            outcomeCard.AddToClassList("cd-card");
            _simOutcomeLabel = new Label("Select a CutsceneAsset to simulate.");
            _simOutcomeLabel.AddToClassList("cd-section-title");
            outcomeCard.Add(_simOutcomeLabel);
            view.Add(outcomeCard);

            _simStepsScroll = new ScrollView();
            _simStepsScroll.AddToClassList("cd-scroll");
            view.Add(_simStepsScroll);
            return view;
        }

        private void RunSimulation()
        {
            if (_simStepsScroll == null)
            {
                return;
            }

            _simStepsScroll.Clear();
            CutsceneAsset asset = _simAssetField != null ? _simAssetField.value as CutsceneAsset : null;
            if (asset == null)
            {
                _simOutcomeLabel.text = "Select a CutsceneAsset to run an EditMode dry-run simulation.";
                return;
            }

            CutsceneSimulationReport report = CutsceneDryRunSimulator.Simulate(
                asset,
                _simSkipToggle.value,
                _simSkipTimeSlider.value);

            _simOutcomeLabel.text = report.SkipAttempted
                ? $"{report.CutsceneId} ({report.Duration:0.00}s)  |  Skip @ {report.SkipAttemptTime:0.00}s -> {report.SkipOutcome}"
                : $"{report.CutsceneId} ({report.Duration:0.00}s)  |  Full Timeline Inspection ({report.Steps.Count} items)";

            for (int i = 0; i < report.Warnings.Count; i++)
            {
                _simStepsScroll.Add(new HelpBox(report.Warnings[i], HelpBoxMessageType.Warning));
            }

            for (int i = 0; i < report.Steps.Count; i++)
            {
                CutsceneSimulationStep step = report.Steps[i];
                var line = new Label($"[{step.Time:0.00}s]  [{step.Category}]  {step.Description}");
                line.AddToClassList("cd-log-line");
                _simStepsScroll.Add(line);
            }
        }

        private VisualElement BuildDebuggerTab()
        {
            var view = new VisualElement { style = { flexGrow = 1 } };

            var statusCard = new VisualElement();
            statusCard.AddToClassList("cd-card");
            _liveStatusLabel = new Label("Enter Play Mode with a CutsceneDirectorManager to inspect live cutscenes.");
            _liveStatusLabel.AddToClassList("cd-section-title");
            _liveLocksLabel = new Label("Active Locks: None");
            _liveLocksLabel.AddToClassList("cd-muted");

            var btnRow = new VisualElement();
            btnRow.AddToClassList("cd-row");
            btnRow.style.marginTop = 6;

            btnRow.Add(new Button(() => GetEngine()?.Pause()) { text = "Pause" });
            btnRow.Add(new Button(() => GetEngine()?.Resume()) { text = "Resume" });
            btnRow.Add(new Button(() => GetEngine()?.TrySkip()) { text = "Skip" });
            btnRow.Add(new Button(() => GetEngine()?.Advance()) { text = "Advance" });
            btnRow.Add(new Button(() => GetEngine()?.StopActive(clearQueue: false)) { text = "Stop Active" });
            btnRow.Add(new Button(() => GetEngine()?.StopActive(clearQueue: true)) { text = "Stop All" });

            _liveScrubSlider = new Slider("Scrub Time (s)", 0f, 10f) { showInputField = true };
            _liveScrubSlider.RegisterValueChangedCallback(evt =>
            {
                if (!_updatingScrubSlider)
                {
                    GetEngine()?.ScrubTo(evt.newValue);
                }
            });

            _liveSpeedSlider = new Slider("Playback Speed", 0.1f, 4f) { value = 1f, showInputField = true };
            _liveSpeedSlider.RegisterValueChangedCallback(evt =>
            {
                CutscenePlaybackEngine engine = GetEngine();
                if (engine != null)
                {
                    engine.PlaybackSpeed = evt.newValue;
                }
            });

            var signalRow = new VisualElement();
            signalRow.AddToClassList("cd-row");
            _liveSignalField = new TextField("Signal ID") { value = "Continue", style = { flexGrow = 1 } };
            var sendSignalBtn = new Button(() => GetEngine()?.NotifySignal(_liveSignalField.value)) { text = "Send Signal" };
            signalRow.Add(_liveSignalField);
            signalRow.Add(sendSignalBtn);

            statusCard.Add(_liveStatusLabel);
            statusCard.Add(_liveLocksLabel);
            statusCard.Add(btnRow);
            statusCard.Add(_liveScrubSlider);
            statusCard.Add(_liveSpeedSlider);
            statusCard.Add(signalRow);
            view.Add(statusCard);

            var infoRow = new VisualElement();
            infoRow.AddToClassList("cd-row");
            infoRow.style.alignItems = Align.Stretch;

            var queueCard = new VisualElement { style = { flexGrow = 1, marginRight = 4 } };
            queueCard.AddToClassList("cd-card");
            var qTitle = new Label("Pending Queue");
            qTitle.AddToClassList("cd-section-title");
            _liveQueueContainer = new VisualElement();
            queueCard.Add(qTitle);
            queueCard.Add(_liveQueueContainer);

            var bindCard = new VisualElement { style = { flexGrow = 1, marginLeft = 4 } };
            bindCard.AddToClassList("cd-card");
            var bTitle = new Label("Active Track Bindings");
            bTitle.AddToClassList("cd-section-title");
            _liveBindingsContainer = new VisualElement();
            bindCard.Add(bTitle);
            bindCard.Add(_liveBindingsContainer);

            infoRow.Add(queueCard);
            infoRow.Add(bindCard);
            view.Add(infoRow);

            var traceCard = new VisualElement { style = { flexGrow = 1 } };
            traceCard.AddToClassList("cd-card");
            var traceHeader = new VisualElement();
            traceHeader.AddToClassList("cd-row");
            var tTitle = new Label("Runtime Trace Log");
            tTitle.AddToClassList("cd-section-title");
            tTitle.style.marginBottom = 0;
            _liveTraceFilter = new TextField { style = { flexGrow = 1, marginLeft = 8, marginRight = 4 } };
            _liveTraceFilter.RegisterValueChangedCallback(_ => { _lastTraceCount = -1; RefreshLiveDebugger(); });
            var clearTraceBtn = new Button(() => { GetEngine()?.TraceLog.Clear(); _lastTraceCount = -1; RefreshLiveDebugger(); }) { text = "Clear" };
            traceHeader.Add(tTitle);
            traceHeader.Add(_liveTraceFilter);
            traceHeader.Add(clearTraceBtn);

            _liveTraceScroll = new ScrollView();
            _liveTraceScroll.AddToClassList("cd-scroll");
            traceCard.Add(traceHeader);
            traceCard.Add(_liveTraceScroll);
            view.Add(traceCard);

            return view;
        }

        private void RefreshLiveDebugger()
        {
            if (_activeTab != WorkbenchTab.LiveDebugger || _liveStatusLabel == null)
            {
                return;
            }

            CutscenePlaybackEngine engine = GetEngine();
            if (engine == null)
            {
                _liveStatusLabel.text = Application.isPlaying
                    ? "No active CutsceneDirectorManager found in scene."
                    : "Enter Play Mode with a CutsceneDirectorManager to inspect live cutscenes.";
                _liveLocksLabel.text = "Active Locks: None";
                return;
            }

            CutsceneContext ctx = engine.ActiveContext;
            if (ctx != null)
            {
                string waitText = engine.CurrentState == CutscenePlaybackState.WaitingForSignal
                    ? $"  |  Waiting: '{engine.WaitingSignalId}'"
                    : string.Empty;
                _liveStatusLabel.text =
                    $"Active: {ctx.CutsceneId}  |  State: {engine.CurrentState}  |  Time: {ctx.CurrentTime:0.00}s / {ctx.Duration:0.00}s{waitText}";

                _updatingScrubSlider = true;
                _liveScrubSlider.highValue = Mathf.Max(0.1f, (float)ctx.Duration);
                _liveScrubSlider.SetValueWithoutNotify((float)ctx.CurrentTime);
                _updatingScrubSlider = false;
            }
            else
            {
                _liveStatusLabel.text = $"State: Idle  |  Registered Actors: {engine.ActorRegistry.Actors.Count}";
            }

            _liveLocksLabel.text = $"Active Locks: {engine.ActiveLocks}  |  Queued: {engine.PendingQueueCount}";

            _liveQueueContainer.Clear();
            IReadOnlyList<string> queued = engine.GetQueuedCutsceneIds();
            if (queued.Count == 0)
            {
                var none = new Label("(empty)");
                none.AddToClassList("cd-muted");
                _liveQueueContainer.Add(none);
            }
            else
            {
                for (int i = 0; i < queued.Count; i++)
                {
                    _liveQueueContainer.Add(new Label($"{i + 1}. {queued[i]}"));
                }
            }

            _liveBindingsContainer.Clear();
            if (engine.ActiveTrackBindings.Count == 0)
            {
                var none = new Label("(no active bindings)");
                none.AddToClassList("cd-muted");
                _liveBindingsContainer.Add(none);
            }
            else
            {
                foreach (KeyValuePair<TrackAsset, UnityEngine.Object> pair in engine.ActiveTrackBindings)
                {
                    string trackName = pair.Key != null ? pair.Key.name : "<Track>";
                    string objName = pair.Value != null ? $"{pair.Value.name} ({pair.Value.GetType().Name})" : "<Null>";
                    _liveBindingsContainer.Add(new Label($"{trackName} -> {objName}"));
                }
            }

            if (_lastTraceCount != engine.TraceLog.Count)
            {
                _lastTraceCount = engine.TraceLog.Count;
                _liveTraceScroll.Clear();
                string filter = _liveTraceFilter != null ? _liveTraceFilter.value : string.Empty;
                IReadOnlyList<CutsceneTraceEntry> entries = engine.TraceLog.Entries;
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    string lineText = entries[i].ToString();
                    if (!string.IsNullOrEmpty(filter) &&
                        lineText.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    var line = new Label(lineText);
                    line.AddToClassList("cd-log-line");
                    _liveTraceScroll.Add(line);
                }
            }
        }

        private static CutscenePlaybackEngine GetEngine()
        {
            if (!Application.isPlaying || CutsceneDirectorManager.ActiveInstance == null)
            {
                return null;
            }
            return CutsceneDirectorManager.ActiveInstance.Engine;
        }

        private static void CountIssues(List<CutsceneValidationIssue> issues, out int errors, out int warnings)
        {
            errors = 0;
            warnings = 0;
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Severity == CutsceneValidationSeverity.Error) errors++;
                else if (issues[i].Severity == CutsceneValidationSeverity.Warning) warnings++;
            }
        }

        private static Label CreateStatusBadge(int errors, int warnings)
        {
            if (errors > 0)
            {
                var lbl = new Label($"{errors} ERR");
                lbl.AddToClassList("cd-badge");
                lbl.AddToClassList("cd-badge--error");
                return lbl;
            }

            if (warnings > 0)
            {
                var lbl = new Label($"{warnings} WARN");
                lbl.AddToClassList("cd-badge");
                lbl.AddToClassList("cd-badge--warn");
                return lbl;
            }

            var ok = new Label("OK");
            ok.AddToClassList("cd-badge");
            ok.AddToClassList("cd-badge--ok");
            return ok;
        }

        private static void AppendIssues(VisualElement card, List<CutsceneValidationIssue> issues)
        {
            for (int i = 0; i < issues.Count; i++)
            {
                HelpBoxMessageType msgType = issues[i].Severity == CutsceneValidationSeverity.Error
                    ? HelpBoxMessageType.Error
                    : (issues[i].Severity == CutsceneValidationSeverity.Warning
                        ? HelpBoxMessageType.Warning
                        : HelpBoxMessageType.Info);
                card.Add(new HelpBox(issues[i].Message, msgType));
            }
        }
    }
}
