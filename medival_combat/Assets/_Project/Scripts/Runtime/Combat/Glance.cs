using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// What the camera turns to in this very frame. <c>Renderer.isVisible</c> only tells who was in the last picture: whoever
    /// is spared while nobody sees him would be in one picture the way nobody was meant to see him. To be asked in LateUpdate,
    /// when the player has turned his head.
    /// </summary>
    public static class Glance
    {
        /// <summary>How far beyond the edge of the picture somebody counts as in it (m, and m for each m he is away): an arm or a spear is there before him.</summary>
        private const float Beside = 2f, BesideAfar = 0.15f;

        private struct View
        {
            public Vector3 Eye, Ahead, Right, Up;
            public float Wide, High; // of the picture, 1 m ahead, from its middle to the edge (m)

            public readonly bool Holds(Vector3 at, float beside, float besideAfar)
            {
                Vector3 off = at - Eye;
                float far = Vector3.Dot(off, Ahead);
                float more = beside + Mathf.Max(0f, far) * besideAfar;
                return far > -beside && Mathf.Abs(Vector3.Dot(off, Right)) < far * Wide + more && Mathf.Abs(Vector3.Dot(off, Up)) < far * High + more;
            }
        }

        private static View s_now, s_before;
        private static bool s_isKnown, s_wasKnown;
        private static int s_frame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => (s_isKnown, s_wasKnown, s_frame) = (false, false, -1);

        /// <summary>
        /// He comes into the picture now, or is about to. Not one who was well in it before: if he was not drawn then,
        /// something stands in front of him.
        /// </summary>
        public static bool FallsOn(Vector3 at)
        {
            Look();
            return s_isKnown && s_now.Holds(at, Beside, BesideAfar) && !(s_wasKnown && s_before.Holds(at, 0f, 0f));
        }

        private static void Look()
        {
            if (s_frame == Time.frameCount)
            {
                return;
            }

            (s_before, s_wasKnown) = (s_now, s_isKnown && s_frame == Time.frameCount - 1);
            s_frame = Time.frameCount;
            Camera view = Camera.main;
            s_isKnown = view != null;
            if (s_isKnown)
            {
                Transform eye = view.transform;
                float high = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
                s_now = new View { Eye = eye.position, Ahead = eye.forward, Right = eye.right, Up = eye.up, High = high, Wide = high * view.aspect };
            }
        }
    }
}
