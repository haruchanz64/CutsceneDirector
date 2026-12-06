using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CutsceneDirector.Editor.UI
{
    /// <summary>
    /// Auto-opening Quick Start Guide shown once when the package is first added to a Unity project,
    /// and always accessible from <c>Tools/Cutscene Director/Quick Start Guide</c>.
    /// </summary>
    [InitializeOnLoad]
    public sealed class CutsceneQuickStartWindow : EditorWindow
    {
        private const string PackageId = "com.haruchanz64.cutscene-director";
        private static string ShownPrefKey => $"HaruChanZ64.QuickStartShown.{PackageId}.{Application.dataPath.GetHashCode()}";

        static CutsceneQuickStartWindow()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            if (!EditorPrefs.GetBool(ShownPrefKey, false))
            {
                EditorApplication.delayCall += () =>
                {
                    if (!EditorPrefs.GetBool(ShownPrefKey, false))
                    {
                        EditorPrefs.SetBool(ShownPrefKey, true);
                        OpenWindow();
                    }
                };
            }
        }

        [MenuItem("Tools/Cutscene Director/Quick Start Guide", false, 139)]
        public static void OpenWindow()
        {
            var window = GetWindow<CutsceneQuickStartWindow>(true, "Cutscene Director — Quick Start");
            window.minSize = new Vector2(460f, 360f);
            window.maxSize = new Vector2(640f, 540f);
            window.Show();
        }

        private void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.style.paddingTop = 14;
            root.style.paddingBottom = 14;
            root.style.paddingLeft = 16;
            root.style.paddingRight = 16;

            var title = new Label("Cutscene Director — Quick Start Guide");
            title.style.fontSize = 16;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 4;
            root.Add(title);

            var sub = new Label("Unity Timeline orchestration layer for cutscenes, dynamic actor bindings, skipping, and custom tracks.");
            sub.style.whiteSpace = WhiteSpace.Normal;
            sub.style.marginBottom = 12;
            sub.style.opacity = 0.8f;
            root.Add(sub);

            var scroll = new ScrollView { style = { flexGrow = 1 } };
            string[] steps =
            {
                "1. Add a Manager: Use GameObject > Cutscene Director > Create Cutscene Director Manager (includes uGUI Overlay, Subtitle, and Audio presenters).",
                "2. Tag Actors: Add CutsceneActor to scene characters/cameras and assign their ActorId.",
                "3. Create a CutsceneAsset: Assets > Create > CutsceneDirector > Cutscene Asset, assign a TimelineAsset, and click 'Sync Tracks from Timeline'.",
                "4. Author Custom Tracks: Add ScreenOverlayTrack, SubtitleTrack, CameraShotTrack, CutsceneEventTrack, CutsceneAudioTrack, SkipLockTrack, or Flow Markers in Timeline.",
                "5. Trigger Playback: Use CutsceneTrigger (OnStart / 3D / 2D / Manual), CutsceneRig, or CutsceneDirectorManager.ActiveInstance.Play(asset).",
                "6. Debug & Simulate: Open Tools > Cutscene Director > Cutscene Workbench for Catalog validation, EditMode Dry-Run Simulation, and Play Mode Live Debugging."
            };

            for (int i = 0; i < steps.Length; i++)
            {
                var lbl = new Label(steps[i]);
                lbl.style.whiteSpace = WhiteSpace.Normal;
                lbl.style.marginBottom = 8;
                scroll.Add(lbl);
            }

            root.Add(scroll);

            var actions = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 10 } };
            var openWorkbench = new Button(() =>
            {
                CutsceneDirectorWorkbenchWindow.OpenWindow();
                Close();
            })
            {
                text = "Open Cutscene Workbench",
                style = { flexGrow = 1, height = 28 }
            };

            var openReadme = new Button(() =>
            {
                TextAsset readme = AssetDatabase.LoadAssetAtPath<TextAsset>($"Packages/{PackageId}/README.md");
                if (readme != null)
                {
                    AssetDatabase.OpenAsset(readme);
                }
            })
            {
                text = "Open README",
                style = { width = 120, height = 28, marginLeft = 6 }
            };

            actions.Add(openWorkbench);
            actions.Add(openReadme);
            root.Add(actions);

            var dontShow = new Toggle("Don't show automatically again for this project")
            {
                value = EditorPrefs.GetBool(ShownPrefKey, true),
                style = { marginTop = 8 }
            };
            dontShow.RegisterValueChangedCallback(evt => EditorPrefs.SetBool(ShownPrefKey, evt.newValue));
            root.Add(dontShow);
        }
    }
}
