using System;
using CutsceneDirector.Runtime.Core;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CutsceneDirector.Runtime.Timeline
{
    /// <summary>
    /// Timeline track that blends a bound Unity <see cref="Camera"/> across shot transforms and FOV values,
    /// restoring the original camera state cleanly when the cutscene ends.
    /// </summary>
    [TrackColor(0.55f, 0.35f, 0.88f)]
    [TrackClipType(typeof(CameraShotClip))]
    [TrackBindingType(typeof(Camera))]
    public sealed class CameraShotTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            return ScriptPlayable<CameraShotMixerBehaviour>.Create(graph, inputCount);
        }
    }

    /// <summary>
    /// Clip specifying a shot target (via scene <see cref="ExposedReference{T}"/> or dynamic <c>targetActorId</c>) and FOV.
    /// </summary>
    [Serializable]
    public sealed class CameraShotClip : PlayableAsset, ITimelineClipAsset
    {
        public ExposedReference<Transform> targetTransform;
        [Tooltip("Optional ActorId resolved via CutsceneActorRegistry when Target Transform is unassigned.")]
        public string targetActorId = string.Empty;
        [Range(5f, 160f)] public float fieldOfView = 50f;
        public bool overrideFieldOfView = true;

        public ClipCaps clipCaps => ClipCaps.Blending;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<CameraShotBehaviour>.Create(graph);
            CameraShotBehaviour behaviour = playable.GetBehaviour();
            behaviour.target = targetTransform.Resolve(graph.GetResolver());
            behaviour.targetActorId = targetActorId;
            behaviour.fieldOfView = fieldOfView;
            behaviour.overrideFieldOfView = overrideFieldOfView;
            return playable;
        }
    }

    public sealed class CameraShotBehaviour : PlayableBehaviour
    {
        public Transform target;
        public string targetActorId;
        public float fieldOfView = 50f;
        public bool overrideFieldOfView = true;
    }

    public sealed class CameraShotMixerBehaviour : PlayableBehaviour
    {
        private Camera _boundCamera;
        private bool _hasCapturedOriginal;
        private Vector3 _originalPosition;
        private Quaternion _originalRotation;
        private float _originalFov;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            Camera cam = playerData as Camera;
            if (cam == null)
            {
                return;
            }

            if (!_hasCapturedOriginal || _boundCamera != cam)
            {
                RestoreCamera();
                _boundCamera = cam;
                _originalPosition = cam.transform.position;
                _originalRotation = cam.transform.rotation;
                _originalFov = cam.fieldOfView;
                _hasCapturedOriginal = true;
            }

            CutsceneContext context = CutsceneGraphContextRegistry.Resolve(playable);
            int inputCount = playable.GetInputCount();

            Vector3 blendedPos = Vector3.zero;
            Vector4 blendedRot = Vector4.zero;
            float blendedFov = 0f;
            float totalWeight = 0f;
            float fovWeight = 0f;
            Quaternion referenceRot = Quaternion.identity;
            bool hasRefRot = false;

            for (int i = 0; i < inputCount; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight <= 0f)
                {
                    continue;
                }

                var inputPlayable = (ScriptPlayable<CameraShotBehaviour>)playable.GetInput(i);
                CameraShotBehaviour input = inputPlayable.GetBehaviour();

                Transform shotTarget = input.target;
                if (shotTarget == null && !string.IsNullOrEmpty(input.targetActorId) && context?.Services != null)
                {
                    shotTarget = context.Services.ResolveActorBinding(input.targetActorId, typeof(Transform)) as Transform;
                }

                Vector3 pos = shotTarget != null ? shotTarget.position : _originalPosition;
                Quaternion rot = shotTarget != null ? shotTarget.rotation : _originalRotation;

                if (!hasRefRot)
                {
                    referenceRot = rot;
                    hasRefRot = true;
                }
                else if (Quaternion.Dot(referenceRot, rot) < 0f)
                {
                    rot = new Quaternion(-rot.x, -rot.y, -rot.z, -rot.w);
                }

                blendedPos += pos * weight;
                blendedRot += new Vector4(rot.x, rot.y, rot.z, rot.w) * weight;
                totalWeight += weight;

                if (input.overrideFieldOfView)
                {
                    blendedFov += input.fieldOfView * weight;
                    fovWeight += weight;
                }
            }

            if (totalWeight > 0f)
            {
                float remaining = Mathf.Clamp01(1f - totalWeight);
                Vector3 finalPos = blendedPos + _originalPosition * remaining;
                Quaternion finalRot;
                if (remaining > 0f)
                {
                    Quaternion orig = _originalRotation;
                    if (Quaternion.Dot(referenceRot, orig) < 0f)
                    {
                        orig = new Quaternion(-orig.x, -orig.y, -orig.z, -orig.w);
                    }
                    blendedRot += new Vector4(orig.x, orig.y, orig.z, orig.w) * remaining;
                }

                finalRot = new Quaternion(blendedRot.x, blendedRot.y, blendedRot.z, blendedRot.w).normalized;
                cam.transform.SetPositionAndRotation(finalPos, finalRot);

                if (fovWeight > 0f)
                {
                    float fovRemaining = Mathf.Clamp01(1f - fovWeight);
                    cam.fieldOfView = blendedFov + _originalFov * fovRemaining;
                }
            }
        }

        public override void OnGraphStop(Playable playable)
        {
            RestoreCamera();
        }

        private void RestoreCamera()
        {
            if (_hasCapturedOriginal && _boundCamera != null)
            {
                _boundCamera.transform.SetPositionAndRotation(_originalPosition, _originalRotation);
                _boundCamera.fieldOfView = _originalFov;
            }

            _hasCapturedOriginal = false;
            _boundCamera = null;
        }
    }
}
