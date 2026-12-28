using System;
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
        /// <summary>One of six metres is swung up in this long (s), a longer one in as much longer.</summary>
        private const float RaiseSeconds = 3.4f, Usual = 6.2f;
        /// <summary>The men beside it (m): how far to the side, and how far from its foot.</summary>
        private const float Beside = 0.56f;
        private const float InFront = 1.05f, FromItsTop = 1.5f;
        /// <summary>Men would rather walk this much further than climb (m).</summary>
        private const float ClimbCost = 9f;

        private IScaledWall _wall;
        private Ladder.Plan _plan;
        private float _length;
        private float? _pace;
        private bool _leadsUp = true;
        private Transform _body;
        private float _raised;
        private float _carried = LiesAt;
        private float _lean;

        /// <summary>Its crossing has been laid.</summary>
        public bool Goes { get; set; }
        /// <summary>The ladder once it stands; null before.</summary>
        public Ladder Stands { get; private set; }
        /// <summary>It is on its way up: that is not stopped any more.</summary>
        public bool Rises => _raised > 0f && Stands == null;
        /// <summary>Ways lead up it as soon as it stands. Whoever is on it already goes on.</summary>
        public bool LeadsUp
        {
            get => _leadsUp;
            set
            {
                if (_leadsUp == value)
                {
                    return;
                }

                _leadsUp = value;
                Link(value);
            }
        }

        protected override float FullSpeed => _pace ?? base.FullSpeed;
        protected override Vector3 Heading => Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

        public override bool NeedsCrew => Goes && _raised <= 0f && Stands == null;

        public static AssaultLadder Build(Fortress fortress, FortressLayout.Side side, float along, float from)
        {
            AssaultLadder ladder = Make(fortress);
            ladder.Set(side, along, from, ladder.Holds());
            return ladder.LieDown();
        }

        /// <summary>One for any wall.</summary>
        /// <param name="way">The way it is carried: the place so far from the wall's outer face (m). Straight at the wall for the last of it, a little more than its own length.</param>
        /// <param name="pace">How fast four men carry it (m/s).</param>
        /// <param name="land">How high the ground lies on that way; null: it is level.</param>
        public static AssaultLadder Build(IScaledWall wall, Func<float, Vector3> way, Vector3 forward, float from, float pace, Func<Vector3, float> land = null)
        {
            AssaultLadder ladder = Make(wall);
            ladder._pace = pace;
            ladder.Set(way, land ?? (_ => 0f), forward, from, ladder.Holds());
            return ladder.LieDown();
        }

        private static AssaultLadder Make(IScaledWall wall)
        {
            Transform root = wall.MakeLadder(out Transform body);
            var ladder = root.gameObject.AddComponent<AssaultLadder>();
            Ladder.Plan plan = wall.LadderPlan;
            Vector3 foot = plan.On(0f), up = plan.On(1f) - foot;
            (ladder._wall, ladder._plan, ladder._body, ladder._lean) = (wall, plan, body, Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg);
            ladder._length = Vector3.Distance(foot, plan.On(plan.Top));
            return ladder;
        }

        private AssaultLadder LieDown()
        {
            StandOn(1f, Behind);
            Swing(0f);
            return this;
        }

        /// <summary>Where the two behind stand, from its foot (m).</summary>
        private float Behind => _length - FromItsTop;

        /// <summary>How far from its foot whoever has this place is (m).</summary>
        private float AlongIt(int place) => place / 2 == 0 ? InFront : Behind;

        private Handhold[] Holds()
        {
            var holds = new Handhold[4];
            for (int i = 0; i < holds.Length; i++)
            {
                bool left = i % 2 == 0;
                float x = left ? -Ladder.HalfWidth : Ladder.HalfWidth, d = AlongIt(i);
                // Side by side with it: the hand next to it leads.
                Vector3 ahead = new Vector3(x, d - 0.42f, 0f), behind = new Vector3(x, d - 0.12f, 0f);
                holds[i] = new Handhold { On = _body, Bar = Vector3.up, Left = left ? behind : ahead, Right = left ? ahead : behind, Radius = 0.045f };
            }

            return holds;
        }

        protected override Vector3 Stand(int place)
        {
            float x = place % 2 == 0 ? -Beside : Beside;
            // Those in front stay with the part they hold as it comes up.
            return new Vector3(x, 0f, -AlongIt(place) * Mathf.Cos(Angle(_raised) * Mathf.Deg2Rad));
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

            if (!Goes && _raised <= 0f)
            {
                return;
            }

            if (_raised <= 0f)
            {
                bool there = RollTo(_plan.Foot, dt, creaks: false);
                StandOn(1f, Behind);
                if (!there || Hands == 0)
                {
                    return;
                }

                Dismiss(2); // the two behind cannot reach it any more
            }

            _raised += dt / (RaiseSeconds * _length / Usual) * (Hands > 0 ? 1f : 0.7f);
            Vector3 foot = At(_plan.Foot, 0f);
            transform.SetPositionAndRotation(foot, Quaternion.LookRotation(Forward, Vector3.up));
            Swing(Mathf.Clamp01(_raised));
            if (_raised < 1f)
            {
                return;
            }

            SiegeSounds.Play(SoundId.WoodCrash, At(0f, _plan.Walk), 0.45f, 1.35f);
            DismissCrew();
            Destroy(GetComponent<Rigidbody>());
            Stands = _wall.RaiseLadder(At(0f, 0f), Quaternion.LookRotation(Forward, Vector3.up));
            Link(_leadsUp);
        }

        private void Link(bool leadsUp)
        {
            if (Stands == null)
            {
                return;
            }

            if (leadsUp)
            {
                NavGround.Current?.AddClimb(Stands.Foot, Stands.Mouth, ClimbCost);
            }
            else
            {
                NavGround.Current?.RemoveClimb(Stands.Foot, Stands.Mouth);
            }
        }
    }
}
