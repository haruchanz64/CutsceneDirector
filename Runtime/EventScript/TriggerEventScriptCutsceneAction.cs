using System;
using CutsceneDirector.Runtime.Core;
using EventScript.Components;
using EventScript.Data;

namespace CutsceneDirector.EventScriptBridge
{
    /// <summary>
    /// Serializable <see cref="ICutsceneAction"/> that triggers a <see cref="CommonEventAsset"/> or registered
    /// event ID on <see cref="CommonEventDirector.ActiveInstance"/> from a <c>CutsceneEventClip</c>.
    /// </summary>
    [Serializable]
    public sealed class TriggerEventScriptCutsceneAction : ICutsceneAction
    {
        public CommonEventAsset commonEvent;
        public string eventIdFallback = string.Empty;
        public string optionalSignalToEmit = string.Empty;

        public void Execute(CutsceneContext context, bool triggeredBySkip)
        {
            CommonEventDirector director = CommonEventDirector.ActiveInstance;
            if (director == null)
            {
                return;
            }

            if (commonEvent != null)
            {
                director.TriggerEvent(commonEvent);
            }
            else if (!string.IsNullOrWhiteSpace(eventIdFallback))
            {
                director.TriggerEventById(eventIdFallback.Trim());
            }

            if (!string.IsNullOrWhiteSpace(optionalSignalToEmit))
            {
                director.EmitSignal(optionalSignalToEmit.Trim());
            }
        }
    }
}
