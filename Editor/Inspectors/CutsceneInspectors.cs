using System.Collections.Generic;
using CutsceneDirector.Editor.UI;
using CutsceneDirector.Editor.Validation;
using CutsceneDirector.Runtime.Components;
using CutsceneDirector.Runtime.Data;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CutsceneDirector.Editor.Inspectors
{
    [CustomEditor(typeof(CutsceneAsset))]
    public sealed class CutsceneAssetInspector : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();

            var defaultInspector = new VisualElement();
            InspectorElement.FillDefaultInspector(defaultInspector, serializedObject, this);
            root.Add(defaultInspector);

            var toolsRow = new VisualElement();
            toolsRow.style.flexDirection = FlexDirection.Row;
            toolsRow.style.marginTop = 8;
            toolsRow.style.marginBottom = 6;

            var asset = (CutsceneAsset)target;
            var validationBox = new VisualElement();
            validationBox.style.marginTop = 4;

            var syncBtn = new Button(() =>
            {
                int added = CutsceneValidator.SyncBindingsFromTimeline(asset);
                serializedObject.Update();
                RefreshValidation(asset, validationBox);
                Debug.Log($"[CutsceneDirector] Synced bindings for '{asset.GetEffectiveCutsceneId()}' (added {added}).");
            })
            {
                text = "Sync Tracks from Timeline"
            };
            syncBtn.style.flexGrow = 1;

            var workbenchBtn = new Button(CutsceneDirectorWorkbenchWindow.OpenWindow)
            {
                text = "Open Workbench"
            };
            workbenchBtn.style.flexGrow = 1;

            toolsRow.Add(syncBtn);
            toolsRow.Add(workbenchBtn);
            root.Add(toolsRow);
            root.Add(validationBox);

            RefreshValidation(asset, validationBox);
            return root;
        }

        private static void RefreshValidation(CutsceneAsset asset, VisualElement container)
        {
            container.Clear();
            List<CutsceneValidationIssue> issues = CutsceneValidator.ValidateAsset(asset, checkProjectDuplicates: true);
            if (issues.Count == 0)
            {
                container.Add(new HelpBox("Validation passed: no errors or warnings.", HelpBoxMessageType.Info));
                return;
            }

            for (int i = 0; i < issues.Count; i++)
            {
                HelpBoxMessageType msgType = issues[i].Severity == CutsceneValidationSeverity.Error
                    ? HelpBoxMessageType.Error
                    : (issues[i].Severity == CutsceneValidationSeverity.Warning
                        ? HelpBoxMessageType.Warning
                        : HelpBoxMessageType.Info);
                container.Add(new HelpBox(issues[i].Message, msgType));
            }
        }
    }

    [CustomEditor(typeof(CutsceneRig))]
    public sealed class CutsceneRigInspector : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            InspectorElement.FillDefaultInspector(root, serializedObject, this);

            var rig = (CutsceneRig)target;

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 8;

            var playBtn = new Button(() =>
            {
                if (Application.isPlaying)
                {
                    rig.Play();
                }
            })
            {
                text = "Play Rig (Play Mode)"
            };
            playBtn.SetEnabled(Application.isPlaying);
            playBtn.style.flexGrow = 1;

            var workbenchBtn = new Button(CutsceneDirectorWorkbenchWindow.OpenWindow)
            {
                text = "Open Workbench"
            };
            workbenchBtn.style.flexGrow = 1;

            row.Add(playBtn);
            row.Add(workbenchBtn);
            root.Add(row);

            List<CutsceneValidationIssue> issues = CutsceneValidator.ValidateRig(rig);
            for (int i = 0; i < issues.Count; i++)
            {
                HelpBoxMessageType msgType = issues[i].Severity == CutsceneValidationSeverity.Error
                    ? HelpBoxMessageType.Error
                    : (issues[i].Severity == CutsceneValidationSeverity.Warning
                        ? HelpBoxMessageType.Warning
                        : HelpBoxMessageType.Info);
                root.Add(new HelpBox(issues[i].Message, msgType));
            }

            return root;
        }
    }
}
