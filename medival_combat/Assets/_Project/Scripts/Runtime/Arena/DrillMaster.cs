using System;
using System.Collections;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using MedievalCombat.Mounts;
using UnityEngine;
using L = MedievalCombat.Arena.TrainingLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// One who teaches a drill by doing it: he waits at his place, watches who comes, and on
    /// <see cref="Show"/> hacks at the post, shoots at the straw or rides past it with his lance down.
    /// He holds back while the player stands in the way. What he says comes from <see cref="TrainingLessons"/>.
    /// He is not there to be fought: whoever cuts him down finds another of the same soon after.
    /// </summary>
    public sealed class DrillMaster : Spot
    {
        public enum Craft
        {
            Sword,
            Bow,
            Horse,
        }

        /// <summary>How fast he turns (degrees per second), and from how far he looks at the player (m).</summary>
        private const float TurnSpeed = 260f, Heeds = 14f;
        /// <summary>Further than this from his place, on foot and in the saddle, he goes back to it (m).</summary>
        private const float Slack = 0.9f, SlackMounted = 3.5f;
        /// <summary>He is there again this long after he fell, and his wounds are gone this long after the last (s).</summary>
        private const float BackAfter = 4f, HealsAfter = 7f;
        /// <summary>Nobody walks or rides longer than this to get anywhere (s): something holds him.</summary>
        private const float WalkSeconds = 12f, RideSeconds = 45f;
        /// <summary>At the first straw man he looks from here on, and he shoots at a target no nearer along the path than this (m).</summary>
        private const float LanceLooks = 16f, ShootsAhead = 3f;
        private static readonly Vector3 Chest = Vector3.up * 1.2f;

        private FighterPick _pick;
        private int _lance, _bow;
        private Vector3 _home;
        private float _yaw;
        private TrainingLessons _lessons;
        private MeleeCombatant _man;
        private Mount _horse;
        private FirstPersonMotor _motor;
        private HitReactions _reactions;
        private Coroutine _doing;
        private float _backAt = float.PositiveInfinity;
        private float _healAt = float.PositiveInfinity;
        private float _complainAgain;

        public Craft Teaches { get; private set; }
        public Vector3 Place => _man != null ? _man.transform.position : _home;
        private MeleeCombatant Student => _lessons.Player;

        public override Vector3 Point => Place + Vector3.up * 1.3f;
        public override float Size => 0.45f;
        public override float Reach => 9f;
        public override float NameHeight => 0.85f;
        public override string Title => _man != null ? _man.name : string.Empty;
        public override string Trait => Teaches switch
        {
            Craft.Sword => "教刀劍",
            Craft.Bow => "教弓箭",
            _ => "教騎槍・騎射",
        };
        public override string MineVerb => _man != null && !Fallen ? _lessons.VerbOf(this) : null;

        public override void UseMine() => _lessons.Ask(this);

        /// <param name="bow">For the horseman: the catalog's number of the bow he takes for shooting from the saddle.</param>
        public void Take(TrainingLessons lessons, Craft craft, FighterPick pick, int bow, Vector3 home, float yaw)
        {
            _lessons = lessons;
            Teaches = craft;
            _pick = pick;
            _lance = pick.Weapon;
            _bow = bow;
            _home = home;
            _yaw = yaw;
            StandUp();
        }

        /// <summary>From now on his place is here: he walks there.</summary>
        public void MoveTo(Vector3 home, float yaw)
        {
            _home = home;
            _yaw = yaw;
        }

        /// <summary>Shows how it is done; the horseman with the bow instead of the lance when asked.</summary>
        public void Show(bool withBow = false)
        {
            if (_man == null || Fallen)
            {
                return;
            }

            Stop();
            _doing = StartCoroutine(Do(Teaches switch
            {
                Craft.Sword => ShowSword(),
                Craft.Bow => ShowBow(),
                _ => ShowCharge(withBow),
            }));
        }

        /// <summary>He, or another just like him, stands at his place.</summary>
        private void StandUp()
        {
            if (_man != null)
            {
                FighterPick.Remove(_man);
            }

            if (_horse != null && _horse.Rider == null) // unless the player has taken it
            {
                Destroy(_horse.gameObject);
            }

            _man = _lessons.Stand(_pick, _home, Quaternion.Euler(0f, _yaw, 0f), transform);
            _horse = _man.Ride;
            _motor = _man.GetComponent<FirstPersonMotor>();
            _reactions = _man.GetComponent<HitReactions>();
            _man.SwayScale = 0f; // he has done this before
            _man.Health.Damaged += OnHurt;
            _backAt = _healAt = float.PositiveInfinity;
        }

        private bool Fallen => _man.IsDead || (Teaches == Craft.Horse && _man.Ride == null);

        private bool CanAct => !Fallen && !_man.IsStunned && (_reactions == null || !_reactions.IsDown);

        private void OnHurt(Health health, HitInfo hit)
        {
            _healAt = Time.time + HealsAfter;
            if (hit.Attacker != Student.gameObject || health.IsDead || Time.time < _complainAgain)
            {
                return;
            }

            _complainAgain = Time.time + 8f;
            _lessons.Say(Title, "打草人，別打我。");
        }

        private void Update()
        {
            if (_man == null || GamePause.IsPaused)
            {
                return;
            }

            if (Fallen)
            {
                Stop();
                if (float.IsPositiveInfinity(_backAt))
                {
                    _backAt = Time.time + BackAfter;
                }
                else if (Time.time >= _backAt)
                {
                    StandUp();
                }

                return;
            }

            if (Time.time >= _healAt && CanAct)
            {
                _healAt = float.PositiveInfinity;
                _man.Health.Revive();
            }

            if (_doing != null || !CanAct)
            {
                return;
            }

            bool mounted = _man.Ride != null;
            if (Apart(_home) > (mounted ? SlackMounted : Slack))
            {
                _doing = StartCoroutine(Do(mounted ? RideAlong(new[] { _home }, -1, false) : WalkTo(_home)));
                return;
            }

            Rest();
        }

        /// <summary>At his place, with an eye on whoever comes near.</summary>
        private void Rest()
        {
            _motor.SetMoveInput(Vector2.zero, false);
            Vector3 facing = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            if (_man.Ride != null)
            {
                float off = Vector3.SignedAngle(_man.Ride.transform.forward, facing, Vector3.up);
                _man.Ride.Motor.Steer(0f, Mathf.Abs(off) < 4f ? 0f : Mathf.Clamp(off / 40f, -1f, 1f), false);
            }

            bool heeds = !Student.IsDead && Apart(Student.transform.position) < Heeds;
            LookAt(heeds ? Eyes(Student) : _man.ViewAnchor.position + facing * 5f);
        }

        // ------------------------------------------------------------------ what he shows

        private IEnumerator Do(IEnumerator what)
        {
            // What he was in the middle of comes to its end first.
            for (float t = 0f; t < 2f && (t <= 0f || _man.CurrentPhase != MeleeCombatant.Phase.Idle); t += Time.deltaTime)
            {
                yield return null;
            }

            yield return what;
            _doing = null;
            LetBe();
        }

        private void Stop()
        {
            if (_doing != null)
            {
                StopAllCoroutines();
                _doing = null;
            }

            LetBe();
        }

        private void LetBe()
        {
            _motor.SetMoveInput(Vector2.zero, false);
            _man.CancelDraw();
            _man.LowerLance();
            _man.EndBlock();
            if (_man.Ride != null)
            {
                _man.Ride.Motor.Steer(0f, 0f, false);
            }
        }

        private IEnumerator ShowSword()
        {
            // A raised shield to greet him with.
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                LookAt(Eyes(Student));
                if (t > 0.3f && t < 0.9f)
                {
                    _man.TryStartBlock();
                }
                else
                {
                    _man.EndBlock();
                }

                yield return null;
            }

            yield return WalkTo(_home);
            Vector3 post = L.MeleePostAt(0) + Chest;
            foreach (SwingDirection way in new[] { SwingDirection.Left, SwingDirection.Right, SwingDirection.Down })
            {
                yield return Until(post, 5f, () => !InTheWay(post, 2.1f));
                if (InTheWay(post, 2.1f) || !_man.TryStartAttack(way))
                {
                    yield break; // he is crowded: another time
                }

                yield return Until(post, 3f, () => !_man.IsAttacking);
                yield return Until(post, 0.45f, () => false);
            }
        }

        private IEnumerator ShowBow()
        {
            yield return WalkTo(_home);
            // The near straw man before him; then past it, at the round butt in the middle of the next row.
            foreach (Vector3 target in new[] { L.TargetsAt(10)[2], L.TargetsAt(20)[1] })
            {
                Vector3 mark = target + Chest;
                yield return Until(mark, 0.6f, () => false);
                if (!_man.TryStartDraw())
                {
                    yield break;
                }

                yield return Until(OverDrop(mark), 5f, () => _man.HeldAtFullDraw > 0.45f && !InTheWay(mark, 0.6f));
                if (InTheWay(mark, 0.6f))
                {
                    yield break;
                }

                _man.ReleaseShot();
                yield return Until(mark, 1.1f, () => false);
            }
        }

        private IEnumerator ShowCharge(bool withBow)
        {
            _pick.Weapon = withBow ? _bow : _lance;
            _lessons.Arm(_man, _pick);
            yield return null;
            yield return RideAlong(L.ChargeWay, L.ChargeLeg, withBow);
        }

        // ------------------------------------------------------------------ getting there

        private IEnumerator WalkTo(Vector3 place)
        {
            for (float t = 0f; t < WalkSeconds && Apart(place) > 0.35f; t += Time.deltaTime)
            {
                Vector3 to = place - _man.transform.position;
                to.y = 0f;
                float off = LookAt(_man.ViewAnchor.position + to.normalized * 4f);
                _motor.SetMoveInput(off < 40f && CanAct ? Vector2.up * Mathf.Clamp(to.magnitude * 1.2f, 0.35f, 1f) : Vector2.zero, false);
                yield return null;
            }

            _motor.SetMoveInput(Vector2.zero, false);
            if (Apart(place) > 1.5f)
            {
                _motor.Teleport(place, _yaw);
            }
        }

        /// <summary>Rides from point to point. On one leg he does what he came to show: at a gallop with the lance, at a canter with the bow.</summary>
        private IEnumerator RideAlong(Vector3[] way, int showsOn, bool withBow)
        {
            int leg = 0;
            float waited = 0f;
            for (float t = 0f; t < RideSeconds && leg < way.Length && _man.Ride != null; t += Time.deltaTime)
            {
                Mount mount = _man.Ride;
                bool last = leg == way.Length - 1;
                Vector3 to = way[leg] - mount.transform.position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance < (last ? 1.2f : 4.5f))
                {
                    leg++;
                    continue;
                }

                float off = Vector3.SignedAngle(mount.transform.forward, to, Vector3.up);
                bool shows = leg == showsOn, held = InTheWay(mount.transform.position + mount.transform.forward * 11f, 2.2f);
                float drive = held ? -1f : Mathf.Abs(off) > 60f ? 0.35f : last && distance < 9f ? 0.4f : 1f;
                if ((held && mount.Motor.Speed < 0.1f) || (last && distance < 2.2f))
                {
                    drive = mount.Motor.Speed > 1.5f ? -1f : held ? 0f : 0.25f;
                }

                float before = waited;
                waited = held ? waited + Time.deltaTime : waited;
                if (before < 1.5f && waited >= 1.5f)
                {
                    _lessons.Say(Title, "退開點，讓馬過去。");
                }

                mount.Motor.Steer(drive, Mathf.Clamp(off / 20f, -1f, 1f), shows && !withBow && Mathf.Abs(off) < 15f);
                Vector3 ahead = _man.ViewAnchor.position + mount.transform.forward * 8f;
                if (!shows || held)
                {
                    _man.LowerLance();
                    _man.CancelDraw();
                    LookAt(ahead);
                }
                else if (withBow)
                {
                    ShootPassing(mount, ahead);
                }
                else
                {
                    LanceNext(mount, ahead);
                }

                yield return null;
            }

            if (_man.Ride != null)
            {
                Mount mount = _man.Ride;
                for (float t = 0f; t < 2f && mount.Motor.Speed > 0.2f; t += Time.deltaTime)
                {
                    mount.Motor.Steer(-1f, 0f, false);
                    yield return null;
                }

                mount.Motor.Steer(0f, 0f, false);
                if (Apart(_home) > SlackMounted * 2f)
                {
                    mount.Motor.Place(_home, _yaw); // something held him up all that time
                }
            }
        }

        private void LanceNext(Mount mount, Vector3 ahead)
        {
            for (int i = 0; i < L.QuintainCount; i++)
            {
                Vector3 man = L.QuintainAt(i) + Chest;
                float further = Vector3.Dot(man - mount.transform.position, mount.transform.forward);
                if (further < 0.6f || further > LanceLooks)
                {
                    continue;
                }

                LookAt(man);
                if (_man.CanCouch)
                {
                    _man.TryCouchLance();
                }

                return;
            }

            LookAt(ahead);
        }

        private void ShootPassing(Mount mount, Vector3 ahead)
        {
            for (int metres = (int)L.TargetFirst; metres <= (int)L.TargetLast; metres += (int)L.TargetStep)
            {
                Vector3 mark = L.TargetsAt(metres)[L.TargetAcross.Length - 1] + Chest;
                if (mark.z < mount.transform.position.z + ShootsAhead)
                {
                    continue;
                }

                float off = LookAt(OverDrop(mark));
                if (!_man.IsDrawing)
                {
                    _man.TryStartDraw();
                }
                else if (_man.HeldAtFullDraw > 0.15f && off < 2f && !InTheWay(mark, 1.2f))
                {
                    _man.ReleaseShot();
                }

                return;
            }

            LookAt(ahead);
        }

        // ------------------------------------------------------------------ looking

        /// <summary>Keeps his eyes on a point until something is so, or no longer than this.</summary>
        private IEnumerator Until(Vector3 point, float seconds, Func<bool> so)
        {
            for (float t = 0f; t < seconds && (LookAt(point) > 3f || !so()); t += Time.deltaTime)
            {
                yield return null;
            }
        }

        /// <summary>Turns towards a point. Returns how far off it he still is (degrees).</summary>
        private float LookAt(Vector3 point)
        {
            Vector3 eye = _man.ViewAnchor.position, to = point - eye;
            float flat = new Vector2(to.x, to.z).magnitude;
            if (flat < 0.05f || !CanAct)
            {
                return 180f;
            }

            Transform body = _man.transform;
            float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(body.forward, Vector3.up), new Vector3(to.x, 0f, to.z), Vector3.up);
            if (_man.Ride != null)
            {
                // Round by the mount's head, never over its tail.
                float twist = _man.Ride.Rider.Twist;
                float wanted = Vector3.SignedAngle(_man.Ride.transform.forward, new Vector3(to.x, 0f, to.z), Vector3.up);
                yaw = Mathf.Clamp(wanted, -Rider.LookLimit, Rider.LookLimit) - twist;
            }

            float up = _motor.Pitch - Mathf.Atan2(-to.y, flat) * Mathf.Rad2Deg; // AddLook: up is positive
            float most = TurnSpeed * Time.deltaTime;
            _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -most, most), Mathf.Clamp(up, -most, most)));
            return Mathf.Max(0f, Mathf.Max(Mathf.Abs(yaw), Mathf.Abs(up)) - most);
        }

        /// <summary>As much above a mark as the arrow falls on its way there.</summary>
        private Vector3 OverDrop(Vector3 mark) =>
            mark + Vector3.up * Arrow.Drop(_man.Weapon.ArrowSpeedRange.y, Vector3.Distance(_man.ViewAnchor.position, mark));

        private static Vector3 Eyes(MeleeCombatant who) => who.ViewAnchor != null ? who.ViewAnchor.position : who.transform.position + Vector3.up * 1.6f;

        private float Apart(Vector3 place)
        {
            Vector3 to = place - _man.transform.position;
            return new Vector2(to.x, to.z).magnitude;
        }

        /// <summary>The player stands nearer than <paramref name="room"/> (m) to the line from him to there.</summary>
        private bool InTheWay(Vector3 there, float room)
        {
            if (Student.IsDead)
            {
                return false;
            }

            var from = new Vector2(_man.transform.position.x, _man.transform.position.z);
            var line = new Vector2(there.x, there.z) - from;
            Vector2 at = new Vector2(Student.transform.position.x, Student.transform.position.z) - from;
            float along = Mathf.Clamp(Vector2.Dot(at, line) / Mathf.Max(0.01f, line.sqrMagnitude), 0f, 1f);
            return (at - line * along).magnitude < room + (Student.Ride != null ? 0.8f : 0f);
        }
    }
}
