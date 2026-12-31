using Unity.Mathematics;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The shield kept in front of the body that carries it. Its poses are places in front of a man
    /// who stands upright and looks ahead; running he leans into them and his thighs come up behind
    /// it. So it is held out from the body as it is this frame, tipped and raised to go over the
    /// thighs, as far as the arm reaches. The blades meet it where it is held.
    /// </summary>
    public sealed partial class SoldierBody
    {
        /// <summary>Kept between the shield's back and the body (m).</summary>
        private const float ShieldRoom = 0.04f;
        /// <summary>
        /// Its edge comes no further to the right than this (m, from the eyes): there the weapon hand is.
        /// A broad one is carried further to the left.
        /// </summary>
        private const float ShieldRightEdge = 0.17f;
        /// <summary>Its foot swung out from the legs (degrees), and the shield raised (m): what he chooses from.</summary>
        private static readonly float[] ShieldTips = { 0f, 8f, 16f, 24f };
        private static readonly float[] ShieldLifts = { 0f, 0.06f, 0.12f, 0.18f };
        /// <summary>What a degree of tipping and a metre of raising count for against a metre of holding it further out.</summary>
        private const float TipCost = 0.002f, LiftCost = 0.4f;
        /// <summary>What is further than this above or below it stays so, however it is tipped and raised (m).</summary>
        private const float Beyond = 0.4f;
        /// <summary>The same to either side: held at a slant, it moves over a little as it goes out (m).</summary>
        private const float Beside = 0.08f;
        /// <summary>What a metre out of the arm's reach counts for.</summary>
        private const float OutOfReachCost = 4f;
        /// <summary>How far he carries it over to the side to reach it (m).</summary>
        private const float MostAside = 0.12f;
        /// <summary>A change must be worth this much (m), or he would waver between two ways of holding it.</summary>
        private const float ShieldChangeCost = 0.01f;
        /// <summary>
        /// How fast it gives way to the body: goes out, tips (degrees) and rises (per second). It comes back
        /// slowly: a runner's thighs come up twice in every stride, and it must not pump along with them.
        /// </summary>
        private const float ShieldOutSpeed = 2.5f, ShieldAsideSpeed = 1f, ShieldTipSpeed = 120f, ShieldLiftSpeed = 0.8f;
        private const float ShieldBackSpeed = 0.15f, ShieldUntipSpeed = 20f, ShieldLowerSpeed = 0.15f;

        /// <summary>He thinks about how to tip and raise it this often (s); it is kept clear of him every frame.</summary>
        private const float ChooseEvery = 0.045f;
        /// <summary>From lying on the ground, or from having no shield, to holding it so (s).</summary>
        private const float TakeUpTime = 0.2f;

        private BodySurface _surface;
        private ShieldDefinition _backOf;
        private ShieldBack _back;
        private Vector3[] _spots = new Vector3[0]; // seen from the shield's grip, untipped
        private int _spotCount;
        private float _shieldTaken;   // 0..1, back on his feet; the values below are last frame's
        private float _shieldPosedAt = float.NegativeInfinity, _shieldChosenAt;
        private int _shieldTip, _shieldLift;
        private float _shieldTipped, _shieldLifted;
        private float _shieldAside;   // carried towards the shoulder, for the arm to reach it
        private float _shieldFront;   // how far in front of the eyes the grip must be to clear the body
        private bool _shieldLeft;     // he held it without looking to his body

        /// <summary>
        /// Nobody sees him and he is some way off (he moves on only every few frames): he holds it where he means to, whether
        /// a thigh goes through it or not. To look at every spot of the body behind it takes longer than all the rest he does
        /// with his weapons. As with the hands (<see cref="LeavesHands"/>), not when the camera is just turning to him.
        /// </summary>
        private bool LeavesShield => !firstPerson && _combatant.Beat.Every > 1 && !Glance.FallsOn(transform.position);

        /// <summary>Called by the fighter once this frame's animation has posed the body, before the arms reach.</summary>
        /// <param name="pose">Where the fighter would hold it (view space).</param>
        private Pose HoldShieldClear(Pose pose)
        {
            Pose plain = _combatant.BodyClearance.InLeftReach(pose);
            if (LeavesShield)
            {
                _shieldLeft = true;
                return plain;
            }

            // Seen again he has it clear of him at once, and does not first take it up.
            bool atOnce = _shieldLeft;
            _shieldLeft = false;
            if (atOnce)
            {
                _shieldTaken = 1f;
            }
            else if (Time.time > _shieldPosedAt + _elapsed * 1.5f)
            {
                _shieldTaken = 0f; // he was down, or had both hands on another weapon
            }

            _shieldPosedAt = Time.time;
            bool onHisFeet = !_mannequin.IsLimp && !_mannequin.IsGettingUp;
            ShieldBack back = onHisFeet && _left != null && _surface != null && _surface.Count > 0 ? BackOf(_combatant.Shield) : null;
            if (back == null)
            {
                _shieldTaken = 0f;
                return plain;
            }

            if (_high > 0f)
            {
                pose = SwingMath.Blend(pose, HighPose(back), SwingMath.SmoothStep01(_high));
            }

            // Looking down he bends his head, not the arm that holds the shield: swung down with the
            // eyes it would go into his belly. Raised to what comes from above, it follows them.
            Transform view = _combatant.ViewAnchor;
            Vector3 eyes = view.position;
            Quaternion facing = view.forward.y < 0f ? transform.rotation : view.rotation;
            Vector3 grip = eyes + facing * pose.position;
            grip += transform.right * Mathf.Min(0f, ShieldRightEdge - back.Right - pose.position.x);
            Quaternion rotation = facing * pose.rotation;
            Vector3 ahead = transform.forward, up = transform.up;

            Quaternion waist = WaistTurned(out Vector3 pivot);
            Vector3 shoulder = pivot + waist * (_left.Shoulder - pivot);
            float reach = _left.Length + reachAllowance;
            GatherSpots(back, grip, Quaternion.Inverse(rotation), waist, pivot);

            // Held no higher than when it is raised to block: his eyes stay over the rim.
            float mostLift = Mathf.Max(0f, shieldRaisedPosition.y - pose.position.y) * (1f - _high);
            float at = Vector3.Dot(grip - eyes, ahead);
            if (_shieldTaken <= 0f || atOnce)
            {
                (_shieldTip, _shieldLift, _shieldTipped, _shieldLifted, _shieldAside, _shieldFront) = (0, 0, 0f, 0f, 0f, at);
                _shieldChosenAt = Time.time - ChooseEvery * Mathf.Repeat(transform.position.x, 1f); // not a whole army in one frame
            }

            float outNow = Mathf.Max(0f, _shieldFront - at);
            Vector3 aheadInShield = Quaternion.Inverse(rotation) * ahead;
            Vector3 upInShield = Quaternion.Inverse(rotation) * up;
            if (atOnce || Time.time >= _shieldChosenAt + ChooseEvery)
            {
                _shieldChosenAt = Time.time;
                ChooseShieldHold(back, grip, shoulder, reach, mostLift, outNow, aheadInShield, upInShield);
            }

            float dt = atOnce ? 10f : _elapsed;
            _shieldTipped = GiveWay(_shieldTipped, ShieldTips[_shieldTip], ShieldTipSpeed * dt, ShieldUntipSpeed * dt);
            _shieldLifted = GiveWay(_shieldLifted, ShieldLifts[_shieldLift], ShieldLiftSpeed * dt, ShieldLowerSpeed * dt);
            float lifted = Mathf.Min(_shieldLifted, mostLift);
            float front = at + OutToClear(back, _shieldTipped, lifted, outNow, aheadInShield, upInShield);
            front = Mathf.Min(front, Vector3.Dot(shoulder - eyes, ahead) + reach);
            // Drawn back to strike with it, it comes as fast as it goes.
            bool drawnBack = _combatant.CurrentAttack == AttackKind.Bash && _combatant.CurrentPhase == MeleeCombatant.Phase.Windup;
            _shieldFront = GiveWay(_shieldFront, front, ShieldOutSpeed * dt, (drawnBack ? ShieldOutSpeed : ShieldBackSpeed) * dt);

            grip += up * lifted + ahead * Mathf.Max(0f, _shieldFront - at);
            grip = shoulder + WithinReach(grip - shoulder, reach, ahead, dt);
            rotation *= Quaternion.AngleAxis(-_shieldTipped, Vector3.right);
            var held = new Pose(view.InverseTransformPoint(grip), Quaternion.Inverse(view.rotation) * rotation);
            _shieldTaken = Mathf.MoveTowards(_shieldTaken, 1f, dt / TakeUpTime);
            return SwingMath.Blend(plain, held, SwingMath.SmoothStep01(_shieldTaken));
        }

        /// <summary>The back of the shield he carries, looked up when he takes another.</summary>
        private ShieldBack BackOf(ShieldDefinition shield)
        {
            if (_backOf != shield || _back == null)
            {
                _backOf = shield;
                _back = ShieldBack.Of(_combatant.ShieldModel);
            }

            return _back;
        }

        /// <summary>How far to tip and raise it: whatever keeps it closest to where he would hold it.</summary>
        private unsafe void ChooseShieldHold(ShieldBack back, Vector3 grip, Vector3 shoulder, float reach, float mostLift, float outNow,
            Vector3 aheadInShield, Vector3 upInShield)
        {
            fixed (float* squares = back.Squares, tips = ShieldTips, lifts = ShieldLifts)
            fixed (Vector3* spots = _spots)
            {
                PoseMath.Shield sums = SumsOf(back, squares, spots, outNow, aheadInShield, upInShield);
                var choice = new PoseMath.ShieldChoice
                {
                    Grip = grip, Shoulder = shoulder, Ahead = transform.forward, Up = transform.up, Reach = reach, MostLift = mostLift,
                    Tip = _shieldTip, Lift = _shieldLift, Tips = tips, Lifts = lifts, TipCount = ShieldTips.Length, LiftCount = ShieldLifts.Length,
                    TipCost = TipCost, LiftCost = LiftCost, ChangeCost = ShieldChangeCost, OutOfReachCost = OutOfReachCost,
                };
                PoseMath.ChooseShieldHold(sums, choice, out _shieldTip, out _shieldLift);
            }
        }

        private unsafe PoseMath.Shield SumsOf(ShieldBack back, float* squares, Vector3* spots, float now, Vector3 aheadInShield, Vector3 upInShield)
        {
            PoseMath.Shield sums = back.Sums;
            sums.Back = squares;
            sums.Spots = (float3*)spots;
            sums.SpotCount = _spotCount;
            sums.AheadInShield = aheadInShield;
            sums.UpInShield = upInShield;
            sums.Now = now;
            sums.Room = ShieldRoom;
            return sums;
        }

        /// <summary>
        /// With the shoulder turned away the arm reaches less far across the chest: the shield is then
        /// carried further over to that side, before it is drawn back towards the body.
        /// </summary>
        private Vector3 WithinReach(Vector3 arm, float reach, Vector3 ahead, float dt)
        {
            float forward = Vector3.Dot(arm, ahead);
            Vector3 aside = arm - ahead * forward;
            float over = aside.magnitude - Mathf.Sqrt(Mathf.Max(0f, reach * reach - forward * forward));
            _shieldAside = GiveWay(_shieldAside, Mathf.Clamp(over, 0f, MostAside), ShieldAsideSpeed * dt, ShieldBackSpeed * dt);
            return Vector3.ClampMagnitude(ahead * forward + Vector3.MoveTowards(aside, Vector3.zero, _shieldAside), reach);
        }

        private static float GiveWay(float now, float wanted, float most, float mostBack) =>
            Mathf.MoveTowards(now, wanted, wanted > now ? most : mostBack);

        /// <summary>
        /// How the body is turned from the waist after the animation: struck, or reaching with his
        /// weapon. The reach is last frame's; it changes slowly.
        /// </summary>
        private Quaternion WaistTurned(out Vector3 pivot)
        {
            Transform spine = Bone(HumanBodyBones.Spine);
            pivot = spine != null ? spine.position : _hips.position;
            return Quaternion.AngleAxis(_torsoYaw, transform.up) * Quaternion.AngleAxis(_torsoPitch, transform.right)
                * Quaternion.AngleAxis(_mannequin.CurrentLeanDegrees, _mannequin.LeanAxis) * Quaternion.AngleAxis(firstPerson ? 0f : Stoop, transform.right);
        }

        /// <summary>The body's spots as the shield has them, those that can come behind it.</summary>
        private unsafe void GatherSpots(ShieldBack back, Vector3 grip, Quaternion toShield, Quaternion waist, Vector3 pivot)
        {
            if (_spots.Length < _surface.Count)
            {
                _spots = new Vector3[_surface.Count];
            }

            // Until the leg is down again, also when the kick was cut short.
            bool kicking = _kickWeight > 0f || (_combatant.IsAttacking && _combatant.CurrentAttack == AttackKind.Kick);
            Matrix4x4 seen = Matrix4x4.TRS(toShield * -grip, toShield, Vector3.one);
            Matrix4x4 seenTurned = seen * Matrix4x4.TRS(pivot - waist * pivot, waist, Vector3.one);
            var bounds = new float4(back.Left - Beside, back.Right + Beside, back.Bottom - Beyond, back.Top + Beyond);
            _spotCount = 0;
            fixed (Vector3* into = _spots)
            {
                foreach (BodySurface.Piece piece in _surface.Pieces)
                {
                    if (kicking && piece.Part == BodySurface.Part.RightLeg)
                    {
                        continue; // the leg goes out past the shield, not the shield before the leg
                    }

                    float4x4 bone = (piece.Part == BodySurface.Part.Upper ? seenTurned : seen) * piece.Bone.localToWorldMatrix;
                    fixed (Vector3* spots = piece.Spots)
                    {
                        _spotCount = PoseMath.Gather((float3*)spots, piece.Spots.Length, bone, bounds, (float3*)into, _spotCount);
                    }
                }
            }
        }

        /// <summary>
        /// How far the shield must be held out (m) so that no spot of the body is in it, when it is
        /// tipped and raised by this much; negative with room to spare. Which spots are behind it is
        /// judged from where it is <paramref name="now"/>.
        /// </summary>
        private unsafe float OutToClear(ShieldBack back, float tip, float lift, float now, Vector3 aheadInShield, Vector3 upInShield)
        {
            fixed (float* squares = back.Squares)
            fixed (Vector3* spots = _spots)
            {
                return PoseMath.OutToClear(SumsOf(back, squares, spots, now, aheadInShield, upInShield), tip, lift, float.PositiveInfinity);
            }
        }
    }
}
