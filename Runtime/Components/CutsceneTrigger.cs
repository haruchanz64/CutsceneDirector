using System;
using System.Collections.Generic;
using CutsceneDirector.Runtime.Core;
using CutsceneDirector.Runtime.Data;
using UnityEngine;

namespace CutsceneDirector.Runtime.Components
{
    public enum CutsceneTriggerMode
    {
        Manual = 0,
        OnStart = 1,
        OnTriggerEnter3D = 2,
        OnTriggerEnter2D = 3
    }

    [Serializable]
    public sealed class CutsceneActorOverrideEntry
    {
        public string actorId = string.Empty;
        public UnityEngine.Object target;
    }

    /// <summary>
    /// Scene trigger that plays a <see cref="CutsceneAsset"/> or <see cref="CutsceneRig"/> on Start,
    /// 3D/2D collider entry, or manual invocation.
    /// </summary>
    public sealed class CutsceneTrigger : MonoBehaviour
    {
        [Header("Target (Assign Asset or Rig)")]
        [SerializeField] private CutsceneAsset cutsceneAsset;
        [SerializeField] private CutsceneRig cutsceneRig;
        [SerializeField] private CutsceneDirectorManager explicitDirector;

        [Header("Trigger Settings")]
        [SerializeField] private CutsceneTriggerMode triggerMode = CutsceneTriggerMode.OnTriggerEnter3D;
        [SerializeField] private string requiredTag = "Player";
        [SerializeField] private bool triggerOncePerScene = true;

        [Header("Optional Per-Trigger Actor Overrides")]
        [SerializeField] private List<CutsceneActorOverrideEntry> actorOverrides = new List<CutsceneActorOverrideEntry>();

        private bool _hasTriggered;

        private void Start()
        {
            if (triggerMode == CutsceneTriggerMode.OnStart)
            {
                Trigger();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (triggerMode != CutsceneTriggerMode.OnTriggerEnter3D)
            {
                return;
            }

            if (MatchesTag(other.gameObject))
            {
                Trigger();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (triggerMode != CutsceneTriggerMode.OnTriggerEnter2D)
            {
                return;
            }

            if (MatchesTag(other.gameObject))
            {
                Trigger();
            }
        }

        public CutsceneHandle Trigger()
        {
            if (triggerOncePerScene && _hasTriggered)
            {
                return new CutsceneHandle(string.Empty, CutscenePlaybackState.Completed);
            }

            CutsceneDirectorManager manager = explicitDirector != null
                ? explicitDirector
                : CutsceneDirectorManager.ActiveInstance;

            if (manager == null)
            {
                Debug.LogWarning("[CutsceneTrigger] No active CutsceneDirectorManager in scene.", this);
                return new CutsceneHandle(string.Empty, CutscenePlaybackState.Cancelled);
            }

            Dictionary<string, UnityEngine.Object> overrides = BuildOverridesDictionary();
            _hasTriggered = true;

            if (cutsceneRig != null)
            {
                return cutsceneRig.Play(manager, overrides);
            }

            if (cutsceneAsset != null)
            {
                return manager.Play(cutsceneAsset, overrides);
            }

            Debug.LogWarning("[CutsceneTrigger] Neither CutsceneAsset nor CutsceneRig is assigned.", this);
            return new CutsceneHandle(string.Empty, CutscenePlaybackState.Cancelled);
        }

        public void ResetTrigger()
        {
            _hasTriggered = false;
        }

        private bool MatchesTag(GameObject go)
        {
            return string.IsNullOrEmpty(requiredTag) || go.CompareTag(requiredTag);
        }

        private Dictionary<string, UnityEngine.Object> BuildOverridesDictionary()
        {
            if (actorOverrides == null || actorOverrides.Count == 0)
            {
                return null;
            }

            var dict = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);
            for (int i = 0; i < actorOverrides.Count; i++)
            {
                CutsceneActorOverrideEntry entry = actorOverrides[i];
                if (entry != null && !string.IsNullOrWhiteSpace(entry.actorId) && entry.target != null)
                {
                    dict[entry.actorId.Trim()] = entry.target;
                }
            }

            return dict.Count > 0 ? dict : null;
        }
    }
}
