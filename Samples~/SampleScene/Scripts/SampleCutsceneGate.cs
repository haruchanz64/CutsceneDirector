using CutsceneDirector.Runtime.Core;
using UnityEngine;

namespace CutsceneDirector.Samples.QuickStartDemo
{
    /// <summary>
    /// Example <see cref="ICutsceneGate"/> demonstrating how to lock and cleanly restore
    /// player input, AI, HUD, or time-scale while a cutscene plays.
    /// </summary>
    public sealed class SampleCutsceneGate : MonoBehaviour, ICutsceneGate
    {
        [SerializeField] private bool logTransitions = true;

        public CutsceneLockFlags CurrentLocks { get; private set; } = CutsceneLockFlags.None;

        public void ApplyLocks(CutsceneLockFlags flags, CutsceneContext context)
        {
            CurrentLocks |= flags;
            if ((flags & CutsceneLockFlags.GameTime) != 0)
            {
                Time.timeScale = 0f;
            }

            if (logTransitions)
            {
                Debug.Log($"[SampleCutsceneGate] Applied locks {flags} for '{context?.CutsceneId}'. Active={CurrentLocks}", this);
            }
        }

        public void ReleaseLocks(CutsceneLockFlags flags, CutsceneContext context)
        {
            CurrentLocks &= ~flags;
            if ((flags & CutsceneLockFlags.GameTime) != 0)
            {
                Time.timeScale = 1f;
            }

            if (logTransitions)
            {
                Debug.Log($"[SampleCutsceneGate] Released locks {flags} for '{context?.CutsceneId}'. Active={CurrentLocks}", this);
            }
        }
    }
}
