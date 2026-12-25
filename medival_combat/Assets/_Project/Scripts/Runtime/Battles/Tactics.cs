using System.Collections.Generic;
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
    /// at a siege those do who follow the engines (<see cref="Siege.WantsClosed"/>). In the arena only on your order,
    /// and in the streets of a town, where there is no room, not at all.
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
        private Host _host;
        private Siege _siege;
        private Room _room;
        private float _nextLook;

        public Tactics Take(Host host, DuelField field, Siege siege)
        {
            (_host, _siege) = (host, siege);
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

        /// <summary>There is room here for this squad to close up, if it is told to.</summary>
        public bool Allows(Squad squad) => !squad.Riding && (_siege != null ? _siege.MayCloseUp(squad) : _room != Room.None);

        /// <summary>So many more shields it would need.</summary>
        public static int Missing(Squad squad) => Testudo.LeastShields - squad.Shields;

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

            bool ridersCome = look.Riders >= Charge;
            if (squad.Formed == Forming.Close || (_siege != null && _siege.WantsClosed(squad)))
            {
                squad.CloseUp(ridersCome ? look.RidersFrom : squad.Facing);
            }
            else if (squad.Shell != null)
            {
                // Of those who come on foot it breaks out and meets them, but not with riders about.
                bool footNear = !ridersCome && IsFootNear(squad, FootNear);
                if (footNear || Time.time > look.ThreatenedAt + Quiet)
                {
                    squad.OpenUp(rush: footNear);
                }
            }

            if (squad.Shell != null)
            {
                squad.Braces = ridersCome ? look.RidersFrom : (Vector3?)null;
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
                if (squad.Shell == null && squad.Formed == Forming.AsItSees && squad.Order != SquadOrder.Follow && look.Threat > (worst?.Threat ?? 0)
                    && look.ThreatenedAt == Time.time && !squad.Engaged && !IsFootNear(squad, FootAbout))
                {
                    worst = look;
                }
            }

            if (worst != null && closed < (able + 1) / 2)
            {
                worst.Squad.CloseUp(worst.Riders >= Charge ? worst.RidersFrom : worst.Squad.Facing);
            }
        }

        private static bool IsFootNear(Squad squad, float within)
        {
            Crowd.Near(squad.Centre, within, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (one.Side != squad.Side && !one.IsDead && one.Ride == null && Sides.AreEnemies(squad.Leader.Self, one))
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
