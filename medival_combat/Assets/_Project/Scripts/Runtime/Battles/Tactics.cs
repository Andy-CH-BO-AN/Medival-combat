using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using MedievalCombat.Sieges;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// When the squads of either side close up under their shields, and when they open up again. In the open they
    /// do so by themselves, under arrows or before a charge, but never more than half of those who could at once;
    /// at a siege those do who follow the engines (<see cref="Siege.WantsClosed"/>). In the arena only on your order
    /// (but for those who know a charge when they see one, <see cref="Squad.KnowsTheCharge"/>), and in the streets of a town, where there is no room, not at all. The same goes for riders and their wedge:
    /// they look for archers and men in loose order, and leave a front of spears or shields alone if they can.
    /// </summary>
    [DefaultExecutionOrder(-24)] // after the orders and the siege, before the squads move on
    public sealed class Tactics : MonoBehaviour
    {
        /// <summary>How often they look round (s): an arrow is in the air longer than this.</summary>
        private const float LooksEvery = 0.2f;
        /// <summary>An arrow that goes by no further than this from the middle of a squad is meant for it (m).</summary>
        private const float ShotAt = 5f;
        /// <summary>So many riders who come at them, no further away than this (m), are a charge; nearer than that they need not even gallop.</summary>
        private const int Charge = 3;
        private const float ChargeFrom = 50f, ChargeNear = 22f, ChargeSpeed = 3f;
        /// <summary>Enemies on foot this near they charge themselves (m); they do not close up with any so much further away.</summary>
        private const float FootNear = 12f, FootAbout = 18f;
        /// <summary>So long after the last arrow or rider they open up again (s).</summary>
        private const float Quiet = 5f;

        /// <summary>Riders form a wedge when they have so much way before them (m), where there is less room or when they come back for another charge the second; and none of the enemies this near (m).</summary>
        private const float RunUp = 35f, ShortRunUp = 18f, TooNear = 18f;
        /// <summary>What a charge at these is worth to them, counted as so many metres nearer or further.</summary>
        private const float Archers = -40f, Spears = 45f, Shields = 60f, OtherRiders = 25f;

        private enum Room
        {
            None,
            OnOrder,
            Open,
        }

        private sealed class Look
        {
            public Squad Squad;
            public float ThreatenedAt = float.NegativeInfinity;
            public int Arrows, Riders;
            public Vector3 RidersFrom;
            public int Threat => Arrows + Riders * 2;
        }

        private static readonly List<MeleeCombatant> Around = new List<MeleeCombatant>();

        private readonly List<Look> _looks = new List<Look>();
        private MeleeCombatant _player;
        private Host _host;
        private Siege _siege;
        private Room _room;
        private System.Func<Squad, bool> _where;
        private float _nextLook;

        public Tactics Take(Host host, DuelField field, Siege siege, MeleeCombatant player)
        {
            (_host, _siege, _player) = (host, siege, player);
            _room = field switch
            {
                DuelField.Grassland => Room.Open,
                DuelField.Colosseum => Room.OnOrder,
                _ => Room.None,
            };
            foreach (Squad squad in host.Squads)
            {
                _looks.Add(new Look { Squad = squad });
            }

            return this;
        }

        /// <summary>For the squads there are now, which close up only when they are told to, and where <paramref name="where"/> lets them.</summary>
        public Tactics Take(Host host, MeleeCombatant player, System.Func<Squad, bool> where)
        {
            _where = where;
            return Take(host, DuelField.Colosseum, null, player);
        }

        /// <summary>There is room here for this squad to close up, if it is told to.</summary>
        public bool Allows(Squad squad) => _siege != null ? _siege.MayCloseUp(squad) : _room != Room.None && (_where == null || _where(squad));

        /// <summary>So many more shields it would need, or riders.</summary>
        public static int Missing(Squad squad) => squad.Riding ? Wedge.LeastRiders - squad.Riders : Testudo.LeastShields - squad.Shields;

        private void Update()
        {
            if (Time.time < _nextLook)
            {
                return;
            }

            _nextLook = Time.time + LooksEvery;
            foreach (Look look in _looks)
            {
                if (look.Squad.Standing > 0 && !look.Squad.Riding)
                {
                    LookRound(look);
                    Decide(look);
                }

                if (look.Squad.Standing > 0 && (look.Squad.Riding || look.Squad.Wedge != null) && _siege == null)
                {
                    Ride(look.Squad);
                }
            }

            if (_room == Room.OnOrder)
            {
                foreach (Look look in _looks)
                {
                    if (look.Squad.KnowsTheCharge && look.Squad.Standing > 0 && Missing(look.Squad) <= 0 && IsMetByShields(look) && Allows(look.Squad))
                    {
                        look.Squad.CloseUp(look.Riders >= Charge ? look.RidersFrom : look.Squad.Facing);
                    }
                }
            }

            if (_siege == null && _room == Room.Open)
            {
                CloseUpWhoNeedsIt(Sides.First);
                CloseUpWhoNeedsIt(Sides.Second);
            }
        }

        private void LookRound(Look look)
        {
            Squad squad = look.Squad;
            look.Arrows = 0;
            foreach (Arrow arrow in Arrow.InFlight)
            {
                Vector3 to = Flat(squad.Centre - arrow.transform.position), way = Flat(arrow.Velocity).normalized;
                if (arrow.Shooter != null && arrow.Shooter.Side != squad.Side && Vector3.Dot(to, way) > 0f && (to - way * Vector3.Dot(to, way)).sqrMagnitude < ShotAt * ShotAt)
                {
                    look.Arrows++;
                }
            }

            look.Riders = 0;
            Vector3 from = Vector3.zero;
            foreach (Squad other in _host.Squads)
            {
                if (other.Side == squad.Side || other.Standing < Charge || Flat(other.Centre - squad.Centre).sqrMagnitude > 2f * ChargeFrom * ChargeFrom)
                {
                    continue;
                }

                foreach (DuelistBrain man in other.Members)
                {
                    if (man == null || man.Self.IsDead || man.Self.Ride == null)
                    {
                        continue;
                    }

                    Vector3 to = Flat(squad.Centre - man.transform.position);
                    float far = to.magnitude;
                    if (far < ChargeNear || (far < ChargeFrom && Vector3.Dot(man.Self.Ride.Velocity, to) > ChargeSpeed * far))
                    {
                        look.Riders++;
                        from -= to / Mathf.Max(1f, far);
                    }
                }
            }

            look.RidersFrom = from;
            if (look.Arrows > 0 || look.Riders >= Charge)
            {
                look.ThreatenedAt = Time.time;
            }
        }

        private void Decide(Look look)
        {
            Squad squad = look.Squad;
            if (!Allows(squad) || squad.Formed == Forming.Loose)
            {
                squad.OpenUp(rush: squad.Shell != null && squad.Formed != Forming.Loose);
                return;
            }

            bool ridersCome = look.Riders >= Charge, turns = ridersCome && squad.Abreast == 0; // one that fills a passage looks the way it was told
            if (squad.Formed == Forming.Close || (_siege != null && _siege.WantsClosed(squad)))
            {
                squad.CloseUp(turns ? look.RidersFrom : squad.Facing);
            }
            else if (squad.Shell != null)
            {
                // Of those who come on foot it breaks out and meets them, but not with riders about.
                bool footNear = !ridersCome && IsFootNear(squad, FootNear);
                bool longEnough = squad.ClosedFor > squad.ClosedAtMost;
                if (footNear || longEnough || Time.time > look.ThreatenedAt + Quiet)
                {
                    squad.OpenUp(rush: footNear || longEnough);
                }
            }

            if (squad.Shell != null)
            {
                squad.Braces = turns ? look.RidersFrom : (Vector3?)null;
            }
        }

        /// <summary>Those who are worst off first, until half of all who have shields enough are closed up.</summary>
        private void CloseUpWhoNeedsIt(int side)
        {
            int able = 0, closed = 0;
            Look worst = null;
            foreach (Look look in _looks)
            {
                Squad squad = look.Squad;
                if (squad.Side != side || squad.Standing == 0 || squad.Riding || (squad.Shell == null && Missing(squad) > 0))
                {
                    continue;
                }

                able++;
                closed += squad.Shell != null ? 1 : 0;
                if (squad.Order != SquadOrder.Follow && look.Threat > (worst?.Threat ?? 0) && IsMetByShields(look))
                {
                    worst = look;
                }
            }

            if (worst != null && closed < (able + 1) / 2)
            {
                worst.Squad.CloseUp(worst.Riders >= Charge ? worst.RidersFrom : worst.Squad.Facing);
            }
        }

        /// <summary>Arrows or riders are upon them just now, and nobody on foot who would get in between them.</summary>
        private static bool IsMetByShields(Look look) =>
            look.Squad.Shell == null && look.Squad.Formed == Forming.AsItSees && look.ThreatenedAt == Time.time && !look.Squad.Engaged && !IsFootNear(look.Squad, FootAbout);

        // ------------------------------------------------------------------ riders

        private void Ride(Squad squad)
        {
            bool told = squad.Formed == Forming.Close;
            bool led = told && squad.Order == SquadOrder.Follow && _player.Ride != null && _player.Side == squad.Side && !_player.IsDead
                && !_host.Squads.Any(s => s != squad && s.Wedge != null && s.Wedge.Lead == _player); // one wedge has one tip
            bool charges = squad.Order == SquadOrder.None && (told ? _room != Room.None : _room == Room.Open && squad.Formed == Forming.AsItSees);
            Wedge wedge = squad.Wedge;
            if (wedge != null && (wedge.IsOver || (wedge.Lead != null ? !led : !charges)))
            {
                squad.EndWedge();
                if (_room != Room.Open && squad.Formed == Forming.Close && charges)
                {
                    squad.Formed = Forming.AsItSees; // where there is so little room one charge is all there is
                }

                return;
            }

            if (led && wedge == null)
            {
                squad.RideBehind(_player);
            }
            else if (charges && (wedge == null ? !IsAnybodyNear(squad, TooNear, afoot: false) : wedge.NeedsTarget))
            {
                Squad target = WorthACharge(squad);
                if (target != null)
                {
                    squad.ChargeInWedge(target, once: _room != Room.Open);
                }
                else
                {
                    squad.EndWedge();
                }
            }
        }

        /// <summary>The enemies they had best charge: with a straight way there that is long enough. Null: none.</summary>
        private Squad WorthACharge(Squad riders)
        {
            Squad best = null;
            float least = float.PositiveInfinity;
            foreach (Squad other in _host.Squads)
            {
                if (other.Side == riders.Side || other.Standing == 0)
                {
                    continue;
                }

                Vector3 to = Flat(other.Centre - riders.Centre);
                float far = to.magnitude, cost = far + WorthOf(other, -to);
                foreach (Squad friend in _host.Squads)
                {
                    cost += friend != riders && friend.Side == riders.Side && friend.Wedge != null && friend.Wedge.Target == other ? 30f : 0f;
                }

                if (far < (_room == Room.Open && riders.Wedge == null ? RunUp : ShortRunUp) || cost >= least
                    || (NavGround.Current != null && !NavGround.Current.IsStraight(riders.Centre, other.Centre, true, out Vector3 until) && Flat(until - other.Centre).sqrMagnitude > 36f))
                {
                    continue;
                }

                (least, best) = (cost, other);
            }

            return best;
        }

        private static float WorthOf(Squad enemy, Vector3 from)
        {
            if (enemy.Riding)
            {
                return OtherRiders;
            }

            int bows = 0, spears = 0;
            foreach (DuelistBrain man in enemy.Members)
            {
                bool stands = man != null && !man.Self.IsDead;
                bows += stands && man.Self.HasBow ? 1 : 0;
                spears += stands && man.Self.Weapon.ThrustPreference >= 0.5f ? 1 : 0;
            }

            bool facesThem = Vector3.Angle(enemy.Facing, from) < 70f;
            return (bows * 2 > enemy.Standing ? Archers : 0f) + (facesThem && spears * 2 > enemy.Standing ? Spears : 0f) + (facesThem && enemy.Shell != null ? Shields : 0f);
        }

        private static bool IsFootNear(Squad squad, float within) => IsAnybodyNear(squad, within, afoot: true);

        private static bool IsAnybodyNear(Squad squad, float within, bool afoot)
        {
            Crowd.Near(squad.Centre, within, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (one.Side != squad.Side && !one.IsDead && !(afoot && one.Ride != null) && Sides.AreEnemies(squad.Leader.Self, one))
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
