using System;
using CutsceneDirector.Runtime.Components;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Data;
using EventScript.Core;

namespace CutsceneDirector.EventScriptBridge
{
    /// <summary>
    /// EventScript command that plays a <see cref="CutsceneAsset"/> through <see cref="CutsceneDirectorManager.ActiveInstance"/>
    /// and optionally awaits completion before advancing the event script.
    /// </summary>
    [Serializable]
    [EventCommand("Cutscene/Play Cutscene", "Plays a CutsceneAsset via CutsceneDirectorManager and optionally waits for completion.")]
    public sealed class PlayCutsceneEventCommand : EventCommandBase
    {
        public CutsceneAsset cutsceneAsset;
        public bool waitForCompletion = true;

        [NonSerialized] private CutsceneHandle _handle;

        public override string GetDisplaySummary()
        {
            string name = cutsceneAsset != null ? cutsceneAsset.GetEffectiveCutsceneId() : "<None>";
            return waitForCompletion ? $"Play Cutscene '{name}' (Wait)" : $"Play Cutscene '{name}' (Fire & Forget)";
        }

        public override CommandStatus OnStart(IEventExecutionContext ctx)
        {
            _handle = null;
            if (cutsceneAsset == null)
            {
                ctx?.Log("[PlayCutscene] Skipped: cutsceneAsset is null.");
                return CommandStatus.Completed;
            }

            CutsceneDirectorManager manager = CutsceneDirectorManager.ActiveInstance;
            if (manager == null)
            {
                ctx?.Log($"[PlayCutscene] No active CutsceneDirectorManager found for '{cutsceneAsset.GetEffectiveCutsceneId()}'.");
                return CommandStatus.Completed;
            }

            _handle = manager.Play(cutsceneAsset);
            if (!waitForCompletion || _handle == null || _handle.IsFinished)
            {
                return CommandStatus.Completed;
            }

            return CommandStatus.Running;
        }

        public override CommandStatus OnTick(IEventExecutionContext ctx, float deltaTime)
        {
            if (_handle == null || _handle.IsFinished)
            {
                return CommandStatus.Completed;
            }

            return CommandStatus.Running;
        }

        public override void OnCancel(IEventExecutionContext ctx)
        {
            if (waitForCompletion && _handle != null && !_handle.IsFinished)
            {
                CutsceneDirectorManager.ActiveInstance?.StopActive(clearQueue: false);
            }
            _handle = null;
        }
    }
}
