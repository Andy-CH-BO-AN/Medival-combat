using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using UnityEngine;

namespace MedievalCombat.Sieges
{
    /// <summary>
    /// A ladder that four men carry to the foot of the wall, its lower end first. There the two in front hold it
    /// down while it is swung up over them until it falls against the breastwork, between two merlons. From then
    /// on anybody can climb it, one behind the other.
    /// </summary>
    public sealed class AssaultLadder : SiegeEngine
    {
        /// <summary>Carried it is this high, and lying on the ground (m); it is lifted and put down so fast (m/s).</summary>
        private const float CarriedAt = 1f, LiesAt = 0.08f, LiftSpeed = 0.9f;
        /// <summary>Swinging it up takes this long (s).</summary>
        private const float RaiseSeconds = 3.4f;
        /// <summary>The men beside it (m): how far to the side, and how far from its foot.</summary>
        private const float Beside = 0.56f;
        private static readonly float[] AlongIt = { 1.05f, 4.7f };
        /// <summary>Men would rather walk this much further than climb (m).</summary>
        private const float ClimbCost = 9f;

        private Fortress _fortress;
        private Transform _body;
        private float _raised;
        private float _carried = LiesAt;
        private float _lean;

        /// <summary>Its crossing has been laid.</summary>
        public bool Goes { get; set; }
        /// <summary>The ladder once it stands; null before.</summary>
        public Ladder Stands { get; private set; }

        public override bool NeedsCrew => Goes && _raised <= 0f && Stands == null;

        public static AssaultLadder Build(Fortress fortress, FortressLayout.Side side, float along, float from)
        {
            Transform root = fortress.BuildAssaultLadder(out Transform body);
            var ladder = root.gameObject.AddComponent<AssaultLadder>();
            Ladder.Plan plan = Fortress.WallLadder;
            Vector3 up = plan.On(1f) - plan.On(0f);
            (ladder._fortress, ladder._body, ladder._lean) = (fortress, body, Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg);
            var holds = new Handhold[4];
            for (int i = 0; i < holds.Length; i++)
            {
                bool left = i % 2 == 0;
                float x = left ? -Ladder.HalfWidth : Ladder.HalfWidth, d = AlongIt[i / 2];
                // Side by side with it: the hand next to it leads.
                Vector3 ahead = new Vector3(x, d - 0.42f, 0f), behind = new Vector3(x, d - 0.12f, 0f);
                holds[i] = new Handhold { On = body, Bar = Vector3.up, Left = left ? behind : ahead, Right = left ? ahead : behind, Radius = 0.045f };
            }

            ladder.Set(side, along, from, holds);
            ladder.StandOn(1f, 5f);
            ladder.Swing(0f);
            return ladder;
        }

        protected override Vector3 Stand(int place)
        {
            float x = place % 2 == 0 ? -Beside : Beside;
            // Those in front stay with the part they hold as it comes up.
            return new Vector3(x, 0f, -AlongIt[place / 2] * Mathf.Cos(Angle(_raised) * Mathf.Deg2Rad));
        }

        /// <summary>From lying flat behind its foot (0) to leaning on the wall, a little past upright (degrees).</summary>
        private float Angle(float raised) => Mathf.Lerp(0f, 90f + _lean, SwingMath.SmoothStep01(raised));

        private void Swing(float raised)
        {
            _body.localPosition = Vector3.up * Mathf.Lerp(_carried, 0f, SwingMath.SmoothStep01(Mathf.Clamp01(raised * 4f)));
            _body.localRotation = Quaternion.Euler(Angle(raised) - 90f, 0f, 0f);
        }

        protected override void Work(float dt)
        {
            if (Stands != null)
            {
                return;
            }

            if (_raised <= 0f)
            {
                _carried = Mathf.MoveTowards(_carried, Hands > 0 ? CarriedAt : LiesAt, LiftSpeed * dt);
                Swing(0f);
            }

            if (!Goes)
            {
                return;
            }

            if (_raised <= 0f)
            {
                bool there = RollTo(Fortress.LadderFoot, dt, creaks: false);
                StandOn(1f, 5f);
                if (!there || Hands == 0)
                {
                    return;
                }

                Dismiss(2); // the two behind cannot reach it any more
            }

            _raised += dt / RaiseSeconds * (Hands > 0 ? 1f : 0.7f);
            Vector3 foot = At(Fortress.LadderFoot, 0f);
            transform.SetPositionAndRotation(foot, Quaternion.LookRotation(Forward, Vector3.up));
            Swing(Mathf.Clamp01(_raised));
            if (_raised < 1f)
            {
                return;
            }

            SiegeSounds.Play(SoundId.WoodCrash, At(0f, FortressLayout.WallTop), 0.45f, 1.35f);
            DismissCrew();
            Destroy(GetComponent<Rigidbody>());
            Stands = _fortress.RaiseWallLadder(At(0f, 0f), Quaternion.LookRotation(Forward, Vector3.up));
            NavGround.Current?.AddClimb(Stands.Foot, Stands.Mouth, ClimbCost);
        }
    }
}
