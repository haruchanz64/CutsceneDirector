using System;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Engine;
using UnityEngine;

namespace CutsceneDirector.Runtime.Components
{
    /// <summary>
    /// Registers this GameObject under an <see cref="ActorId"/> in <see cref="CutsceneDirectorManager.SharedActorRegistry"/>
    /// so reusable <see cref="Data.CutsceneAsset"/> tracks can bind dynamically at runtime.
    /// </summary>
    public sealed class CutsceneActor : MonoBehaviour, ICutsceneActorTarget
    {
        [SerializeField] private string actorId = string.Empty;

        public string ActorId
        {
            get => string.IsNullOrWhiteSpace(actorId) ? gameObject.name : actorId.Trim();
            set
            {
                if (isActiveAndEnabled)
                {
                    CutsceneDirectorManager.SharedActorRegistry.Unregister(this);
                }

                actorId = value ?? string.Empty;

                if (isActiveAndEnabled)
                {
                    CutsceneDirectorManager.SharedActorRegistry.Register(this);
                }
            }
        }

        private void OnEnable()
        {
            CutsceneDirectorManager.SharedActorRegistry.Register(this);
        }

        private void OnDisable()
        {
            CutsceneDirectorManager.SharedActorRegistry.Unregister(this);
        }

        public UnityEngine.Object ResolveBinding(Type expectedType)
        {
            return CutsceneActorRegistry.CoerceObjectToType(gameObject, expectedType);
        }
    }
}
