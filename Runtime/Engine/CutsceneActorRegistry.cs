using System;
using System.Collections.Generic;
using CutsceneDirector.Runtime.Core;
using UnityEngine;

namespace CutsceneDirector.Runtime.Engine
{
    /// <summary>
    /// Runtime registry mapping string <c>ActorId</c> keys to active <see cref="ICutsceneActorTarget"/> instances.
    /// </summary>
    public sealed class CutsceneActorRegistry
    {
        private readonly Dictionary<string, ICutsceneActorTarget> _actors =
            new Dictionary<string, ICutsceneActorTarget>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, ICutsceneActorTarget> Actors => _actors;

        public void Register(ICutsceneActorTarget actor)
        {
            if (actor == null || string.IsNullOrWhiteSpace(actor.ActorId))
            {
                return;
            }

            _actors[actor.ActorId.Trim()] = actor;
        }

        public void Unregister(ICutsceneActorTarget actor)
        {
            if (actor == null || string.IsNullOrWhiteSpace(actor.ActorId))
            {
                return;
            }

            string key = actor.ActorId.Trim();
            if (_actors.TryGetValue(key, out ICutsceneActorTarget existing) && ReferenceEquals(existing, actor))
            {
                _actors.Remove(key);
            }
        }

        public void Clear()
        {
            _actors.Clear();
        }

        public bool Contains(string actorId)
        {
            return !string.IsNullOrWhiteSpace(actorId) && _actors.ContainsKey(actorId.Trim());
        }

        /// <summary>
        /// Resolves an <paramref name="actorId"/> to a <see cref="UnityEngine.Object"/> compatible with
        /// <paramref name="expectedType"/>, checking per-request <paramref name="overrides"/> first.
        /// </summary>
        public UnityEngine.Object Resolve(
            string actorId,
            Type expectedType,
            IReadOnlyDictionary<string, UnityEngine.Object> overrides = null)
        {
            if (string.IsNullOrWhiteSpace(actorId))
            {
                return null;
            }

            string key = actorId.Trim();
            if (overrides != null && overrides.TryGetValue(key, out UnityEngine.Object overrideObj) && overrideObj != null)
            {
                UnityEngine.Object coerced = CoerceObjectToType(overrideObj, expectedType);
                if (coerced != null)
                {
                    return coerced;
                }
            }

            if (_actors.TryGetValue(key, out ICutsceneActorTarget actor) && actor != null)
            {
                return actor.ResolveBinding(expectedType);
            }

            return null;
        }

        /// <summary>
        /// Converts a GameObject or Component into the requested Unity binding type when possible.
        /// </summary>
        public static UnityEngine.Object CoerceObjectToType(UnityEngine.Object source, Type expectedType)
        {
            if (source == null)
            {
                return null;
            }

            if (expectedType == null || expectedType.IsInstanceOfType(source))
            {
                return source;
            }

            GameObject go = source as GameObject;
            if (go == null && source is Component comp)
            {
                go = comp.gameObject;
            }

            if (go == null)
            {
                return null;
            }

            if (expectedType == typeof(GameObject))
            {
                return go;
            }

            if (typeof(Component).IsAssignableFrom(expectedType))
            {
                Component found = go.GetComponent(expectedType);
                if (found != null)
                {
                    return found;
                }

                return go.GetComponentInChildren(expectedType, true);
            }

            return null;
        }
    }
}
