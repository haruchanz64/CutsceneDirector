using CutsceneDirector.Runtime.Components;
using CutsceneDirector.Runtime.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;

namespace CutsceneDirector.Editor.Menus
{
    /// <summary>
    /// Scene GameObject creation menus under <c>GameObject/CutsceneDirector/</c>.
    /// </summary>
    public static class CutsceneSceneMenus
    {
        [MenuItem("GameObject/Cutscene Director/Create Cutscene Director Manager", false, 10)]
        public static void CreateDirectorManager(MenuCommand command)
        {
            var root = new GameObject("CutsceneDirectorManager", typeof(PlayableDirector), typeof(CutsceneDirectorManager));
            GameObjectUtility.SetParentAndAlign(root, command.context as GameObject);

            var overlay = new GameObject("CutsceneOverlay", typeof(BuiltInCutsceneOverlay));
            overlay.transform.SetParent(root.transform, false);

            var subtitle = new GameObject("CutsceneSubtitles", typeof(BuiltInSubtitlePresenter));
            subtitle.transform.SetParent(root.transform, false);

            var audio = new GameObject("CutsceneAudio", typeof(BuiltInCutsceneAudioPlayer));
            audio.transform.SetParent(root.transform, false);

            Undo.RegisterCreatedObjectUndo(root, "Create Cutscene Director Manager");
            Selection.activeGameObject = root;
        }

        [MenuItem("GameObject/Cutscene Director/Create Cutscene Rig", false, 11)]
        public static void CreateCutsceneRig(MenuCommand command)
        {
            var go = new GameObject("CutsceneRig", typeof(PlayableDirector), typeof(CutsceneRig));
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create Cutscene Rig");
            Selection.activeGameObject = go;
        }

        [MenuItem("GameObject/Cutscene Director/Create Cutscene Trigger (3D)", false, 12)]
        public static void CreateTrigger3D(MenuCommand command)
        {
            var go = new GameObject("CutsceneTrigger3D", typeof(BoxCollider), typeof(CutsceneTrigger));
            go.GetComponent<BoxCollider>().isTrigger = true;
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create Cutscene Trigger (3D)");
            Selection.activeGameObject = go;
        }

        [MenuItem("GameObject/Cutscene Director/Create Cutscene Trigger (2D)", false, 13)]
        public static void CreateTrigger2D(MenuCommand command)
        {
            var go = new GameObject("CutsceneTrigger2D", typeof(BoxCollider2D), typeof(CutsceneTrigger));
            go.GetComponent<BoxCollider2D>().isTrigger = true;
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create Cutscene Trigger (2D)");
            Selection.activeGameObject = go;
        }

        [MenuItem("GameObject/Cutscene Director/Create Cutscene Actor", false, 14)]
        public static void CreateCutsceneActor(MenuCommand command)
        {
            var go = new GameObject("CutsceneActor", typeof(CutsceneActor));
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create Cutscene Actor");
            Selection.activeGameObject = go;
        }
    }
}
