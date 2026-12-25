using MedievalCombat.Combat;
using Unity.Cinemachine;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// Keeps the shaking of a first-person camera within the head it looks out of. A small shake stays
    /// as it is; however hard the blow, or however many at once, the camera does not come out at the
    /// other side, where it would see its own body from behind.
    /// </summary>
    public sealed class EyeShake : CinemachineExtension
    {
        /// <summary>The furthest a shake takes the eyes (m): short of where the head comes into view.</summary>
        public const float Most = HeadlessView.AtHisEyes * 0.8f;

        /// <summary>Holds in the camera that looks out of these eyes, if there is one.</summary>
        public static void HoldIn(Transform eyes)
        {
            foreach (CinemachineCamera camera in FindObjectsByType<CinemachineCamera>())
            {
                if (eyes != null && camera.Follow == eyes && !camera.TryGetComponent(out EyeShake _))
                {
                    camera.gameObject.AddComponent<EyeShake>();
                }
            }
        }

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            float far = state.PositionCorrection.magnitude;
            if (stage == CinemachineCore.Stage.Finalize && far > 1e-4f)
            {
                state.PositionCorrection *= Most * (float)System.Math.Tanh(far / Most) / far;
            }
        }
    }
}
