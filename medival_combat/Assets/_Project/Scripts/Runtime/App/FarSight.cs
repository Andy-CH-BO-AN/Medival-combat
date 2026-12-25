using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MedievalCombat.App
{
    /// <summary>
    /// The player looks far along his arrow: the view has closed in on what he aims at (<c>BowView</c>), and that has
    /// to be as clear as if he stood so many times nearer to it. Plants and trees see to it themselves, because a
    /// LODGroup goes by the size on the screen. Whatever chooses by distance asks here how far away something seems.
    ///
    /// While he looks the picture is also drawn at its full size instead of being enlarged from a smaller one, unless
    /// the frames take too long already. Everything is as before once he looks up again.
    /// </summary>
    public static class FarSight
    {
        /// <summary>So many times nearer everything seems when the view has closed in, compared with the usual view.</summary>
        public const float Magnifies = 2.5f;
        /// <summary>What lies this far beyond the corners of the picture is made ready too: he will turn (degrees).</summary>
        private const float Margin = 6f;
        /// <summary>With frames as long as this (s) the picture keeps its usual size.</summary>
        private const float SlowFrame = 1f / 45f;

        private static float _half; // of the picture from its middle to a corner, with the margin (degrees)
        private static float _cos;
        private static float _frame; // how long one takes, about (s)
        private static bool _mayDrawFull;
        private static UniversalRenderPipelineAsset _drawnFull;
        private static float _usualScale;

        /// <summary>How many times nearer what lies ahead seems; 1: as usual.</summary>
        public static float Times { get; private set; } = 1f;
        public static bool IsOpen => Times > 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => (Times, _frame, _drawnFull) = (1f, 0f, null);

        /// <summary>The view begins to close in: what will be in it is wanted finely from now on.</summary>
        /// <param name="usualFieldOfView">From top to bottom (degrees).</param>
        /// <param name="aspect">Width of the picture by its height.</param>
        public static void Open(float usualFieldOfView, float aspect)
        {
            if (!IsOpen)
            {
                _mayDrawFull = _frame < SlowFrame;
            }

            Times = Magnifies;
            float up = Mathf.Tan(usualFieldOfView * 0.5f * Mathf.Deg2Rad) / Magnifies;
            _half = Mathf.Atan(up * Mathf.Sqrt(1f + aspect * aspect)) * Mathf.Rad2Deg + Margin;
            _cos = Mathf.Cos(_half * Mathf.Deg2Rad);
        }

        /// <summary>He has looked up again.</summary>
        public static void Close()
        {
            Times = 1f;
            DrawFull(false);
        }

        /// <summary>One more frame of the usual view took this long (s).</summary>
        public static void Count(float seconds) => _frame = Mathf.Lerp(_frame, Mathf.Min(seconds, 0.1f), 0.05f); // a hitch is not a slow game

        /// <summary>
        /// Draws the picture at its full size, or as usual. The change costs one frame its smoothness, so it belongs in
        /// the middle of the closing in, where nobody can tell.
        /// </summary>
        public static void DrawFull(bool full)
        {
            if (full == (_drawnFull != null))
            {
                return;
            }

            if (!full)
            {
                _drawnFull.renderScale = _usualScale;
                _drawnFull = null;
                return;
            }

            UniversalRenderPipelineAsset pipeline = UniversalRenderPipeline.asset;
            if (_mayDrawFull && IsOpen && pipeline != null && pipeline.renderScale < 1f)
            {
                (_drawnFull, _usualScale) = (pipeline, pipeline.renderScale);
                pipeline.renderScale = 1f;
            }
        }

        /// <summary>How far away something seems.</summary>
        /// <param name="distance">How far it is (m).</param>
        /// <param name="ahead">How much of that lies along his gaze (m).</param>
        public static float Seems(float distance, float ahead) => IsOpen && ahead > distance * _cos ? distance / Times : distance;

        /// <param name="off">From his eyes to it.</param>
        /// <param name="gaze">Which way he looks (length 1).</param>
        public static float Seems(Vector3 off, Vector3 gaze) => Seems(off.magnitude, Vector3.Dot(off, gaze));

        /// <summary>The same for something big, of which any part may be in the picture: how far its nearest part seems.</summary>
        public static float Seems(in Bounds bounds, Vector3 eye, Vector3 gaze)
        {
            float distance = Mathf.Sqrt(bounds.SqrDistance(eye));
            if (!IsOpen || distance <= 0f)
            {
                return distance;
            }

            Vector3 off = bounds.center - eye;
            float reach = bounds.extents.magnitude, far = off.magnitude;
            bool ahead = far <= reach || Vector3.Angle(off, gaze) < _half + Mathf.Asin(reach / far) * Mathf.Rad2Deg;
            return ahead ? distance / Times : distance;
        }
    }
}
