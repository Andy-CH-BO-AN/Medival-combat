using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Invasions;
using MedievalCombat.Sieges;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>The fight: the enemy in his lines, how ours gather before him, the charge, and what each does after it.</summary>
    public sealed partial class CampaignRun
    {
        /// <summary>Ten of theirs.</summary>
        private sealed class Troop
        {
            public Squad Squad;
            public bool Rides, GoesForThem;
            public readonly List<DuelistBrain> Men = new List<DuelistBrain>();
        }

        /// <summary>At full gallop (m/s). Those who have gathered charge when so many are there, or so long after half of them or the first have come (s).</summary>
        private const float ChargePace = 12f, EnoughOfThem = 0.85f, WaitsForHalf = 20f, WaitsAtMost = 75f, AtHisPlace = 9f;
        /// <summary>However far they have come, after so long they charge from where they are; and without him they have so long to end it (s).</summary>
        private const float AdvancesAtMost = 180f, WithoutHim = 900f;
        /// <summary>The foot stand in their lines until ours are this near (m), or so long after the horn (s). Nobody of theirs lets anybody come nearer than the third before that (m).</summary>
        private const float FootLetsThemCome = 45f, FootWaits = 12f, NoticesAt = 40f;
        /// <summary>This near to where he rode he looks round for somebody (m), for so long (s).</summary>
        private const float IsAmongThem = 22f, LooksRound = 1f;
        /// <summary>Nearer to them than this he no longer shoves his own aside (m).</summary>
        private const float FightsFrom = 60f;
        /// <summary>It is looked who is where so often (s), and so many squads are seen to in a frame.</summary>
        private const float LooksEvery = 0.25f;
        private const int WingsAFrame = 4;

        private readonly List<Troop> _troops = new List<Troop>();
        private bool _isRoused;
        private float _advancedAt, _chargedAt, _looksAt, _halfThere, _firstThere, _fellAt = float.PositiveInfinity;
        private int _nextWing;

        // ------------------------------------------------------------------ the enemy

        private IEnumerator DrawUpTheEnemy()
        {
            var city = FindAnyObjectByType<Colosseum>();
            GermanDress dress = city != null ? Host.gameObject.AddComponent<GermanDress>().Take(city.Stuff) : null;
            Vector3 facing = -CampaignPlan.On, right = Vector3.Cross(Vector3.up, facing);
            bool hasChief = false;
            foreach (CampaignPlan.Post post in _plan.Enemies)
            {
                // As their squad will have them stand: five abreast.
                const int files = 5;
                const float onFoot = 1.7f, riding = 4f;
                float apart = post.Rides ? riding : onFoot;
                var troop = new Troop { Squad = Host.Raise(Sides.Raiders), Rides = post.Rides };
                _troops.Add(troop);
                Vector3 at = Ground.TryPlace(post.At, post.Rides, out Vector3 middle, 5f) ? middle : post.At;
                for (int i = 0; i < post.Men; i++)
                {
                    Vector3 wanted = at + right * ((i % files - (files - 1) * 0.5f) * apart) - facing * (i / files * apart);
                    Germans.Look look = !hasChief && post.Kind == CampaignPlan.Kind.HeavyHorse ? Germans.Chief : LookOf(post.Kind);
                    hasChief |= post.Kind == CampaignPlan.Kind.HeavyHorse;
                    DuelistBrain brain = Raise(troop.Squad, look.Man, Ground.TryPlace(wanted, post.Rides, out Vector3 place, 3f) ? place : at, facing, $"German_{Enemies.Count + 1:000}");
                    if (dress != null)
                    {
                        dress.Put(brain.Self, look);
                    }

                    _thrift.Watch(new[] { brain.Self });
                    troop.Men.Add(brain);
                    yield return null;
                }

                (troop.Squad.KnowsTheCharge, troop.Squad.ClosedAtMost) = (post.Kind == CampaignPlan.Kind.Spears, 10f);
                troop.Squad.Obey(SquadOrder.Hold, at, facing);
            }
        }

        private Germans.Look LookOf(CampaignPlan.Kind kind) => kind switch
        {
            CampaignPlan.Kind.Bows => Germans.Bowman(Rng),
            CampaignPlan.Kind.Horse => Germans.Rider(Rng),
            CampaignPlan.Kind.HeavyHorse => Germans.Heavy(Rng),
            CampaignPlan.Kind.HorseBows => Germans.HorseArcher(Rng),
            _ => Germans.OnFoot(Rng),
        };

        /// <summary>
        /// They stand in their lines until ours charge, or until somebody cannot wait and comes too near or kills one of them: then
        /// all of them come. At the horn their riders ride out to meet ours; the foot let them come close.
        /// </summary>
        private void WatchTheEnemy()
        {
            if (!IsRaised || Time.time < _looksAt)
            {
                return;
            }

            _looksAt = Time.time + LooksEvery;
            if (!_isRoused && (EnemiesStanding < Enemies.Count || (!Player.IsDead && _troops.Exists(troop => Apart(troop.Squad.Centre, PlaceOf(Player)) < NoticesAt))))
            {
                Rouse();
                if (Now is Stage.Advancing)
                {
                    Charge();
                }
            }

            if (!_isRoused)
            {
                return;
            }

            foreach (Troop troop in _troops)
            {
                if (!troop.GoesForThem && troop.Squad.Standing > 0
                    && (Time.time > _chargedAt + FootWaits || _wings.Exists(wing => wing.Squad.Standing > 0 && Apart(wing.Squad.Centre, troop.Squad.Centre) < FootLetsThemCome)))
                {
                    Release(troop);
                }
            }
        }

        private void Rouse()
        {
            if (_isRoused)
            {
                return;
            }

            _isRoused = true;
            _chargedAt = Time.time;
            _troops.FindAll(troop => troop.Rides).ForEach(Release);
            SiegeSounds.Play(SoundId.Horn, CampaignPlan.Gathering + CampaignPlan.On * 120f, 1f, CueTuning.HornOfTheirs, matters: true);
        }

        private static void Release(Troop troop)
        {
            troop.GoesForThem = troop.Squad.Gallops = true;
            troop.Squad.Release();
        }

        // ------------------------------------------------------------------ gathering, and the charge

        private void Advance()
        {
            int all = 0, there = 0;
            foreach (Man man in _men.Values)
            {
                if (!man.Rides)
                {
                    continue;
                }

                all++;
                there += man.Road == null && Apart(man.At, man.Plan.Gathers) < AtHisPlace ? 1 : 0;
                if (HasSomebody(man))
                {
                    Charge(); // they have been met on the way
                    return;
                }
            }

            _firstThere = there == 0 ? Time.time : _firstThere;
            _halfThere = there * 2 < all ? Time.time : _halfThere;
            if (there >= all * EnoughOfThem || Time.time > _halfThere + WaitsForHalf || Time.time > _firstThere + WaitsAtMost || Time.time > _advancedAt + AdvancesAtMost)
            {
                Charge();
            }
        }

        private void Charge()
        {
            Now = Stage.Charging;
            Rouse();
            foreach (Wing wing in _wings)
            {
                (wing.Squad.Gallops, wing.Squad.Formed, wing.Squad.EachForHimself) = (true, Forming.Loose, true); // to close up they would wait for each other
                wing.Squad.Release();
            }

            if (_orders != null && !Player.IsDead)
            {
                _orders.enabled = true;
            }

            SiegeSounds.Play(SoundId.Horn, InFront() + Vector3.up * 3f, 1f, CueTuning.HornOfOurs, matters: true);
            Tell("衝鋒！　　1 跟我走　2 守準心指的地方　3 讓他們自己打　4 楔形陣　Tab 換一群人", 14f);
            _wings.ForEach(See); // all of them at once
        }

        /// <summary>The middle of his front row that still stands: where the horn is blown.</summary>
        private Vector3 InFront() => _wings.Where(wing => wing.Squad.Standing > 0).OrderBy(wing => wing.Plan.Row).Select(wing => wing.Squad.Centre).DefaultIfEmpty(PlaceOf(Player)).First();

        private static bool HasSomebody(Man man) => man.Brain.Opponent != null && !man.Brain.Opponent.IsDead;

        private static bool LeadsItself(Wing wing) => wing.Squad.Standing > 0 && wing.Squad.Order == SquadOrder.None;

        private void Fight()
        {
            if (Player.IsDead && float.IsPositiveInfinity(_fellAt))
            {
                _fellAt = Time.time;
                if (_orders != null)
                {
                    _orders.Dismiss(); // they go on by themselves
                }
            }

            HaveAllSetOff(); // he was too quick for some of them
            for (int i = 0; i < Mathf.Min(WingsAFrame, _wings.Count); i++)
            {
                See(_wings[_nextWing++ % _wings.Count]);
            }

            if (IsRaised && _theirs == 0 && EnemiesStanding == 0)
            {
                TurnHome();
            }
            else if (Time.time > _fellAt + WithoutHim)
            {
                Lose(); // the last of them cannot be found
            }
        }

        /// <summary>
        /// Whoever of this squad has nobody to fight rides at the nearest of theirs, straight on beside the others, and waits for nobody.
        /// On foot, without his horse, he goes with his squad.
        /// </summary>
        private void See(Wing wing)
        {
            bool leads = LeadsItself(wing);
            Troop prey = null;
            foreach (Man man in wing.Men)
            {
                if (!man.Stands || man.Road != null)
                {
                    continue;
                }

                if (man.Brain.Errand != null)
                {
                    bool fights = HasSomebody(man);
                    if (leads && man.Rides && !fights && man.Brain.Errand.Facing == Vector3.zero && Apart(man.At, man.Brain.Errand.Place) > IsAmongThem)
                    {
                        continue; // he is on his way
                    }

                    // From his place in the ranks he charges at once; who has ridden into them looks about him first.
                    man.FreeUntil = man.Brain.Errand.Facing == Vector3.zero || fights ? Time.time + LooksRound : 0f;
                    man.Brain.Errand = null;
                }

                if (!leads || !man.Rides || HasSomebody(man) || Time.time < man.FreeUntil)
                {
                    continue;
                }

                prey ??= Nearest(wing.Squad.Centre);
                if (prey == null)
                {
                    return;
                }

                Vector3 to = PlaceOf(prey.Men.Where(one => one != null && IsStanding(one.Self)).OrderBy(one => Apart(PlaceOf(one.Self), man.At)).First().Self);
                man.Brain.Errand = new LongRide(new[] { to }, 0f, 0) { Pace = ChargePace, PushesOn = Apart(man.At, to) > FightsFrom, IsInTheOpen = true };
            }
        }

        /// <summary>The nearest of their squads that still stands.</summary>
        private Troop Nearest(Vector3 from)
        {
            Troop nearest = null;
            float least = float.PositiveInfinity;
            foreach (Troop troop in _troops)
            {
                float far = Apart(troop.Squad.Centre, from);
                if (far < least && troop.Men.Exists(one => one != null && IsStanding(one.Self)))
                {
                    (nearest, least) = (troop, far);
                }
            }

            return nearest;
        }

        /// <summary>Where to ride when there is nobody about him any more; null: he is in the middle of it.</summary>
        private Vector3? NearestEnemy()
        {
            const float about = 35f;
            Vector3 at = PlaceOf(Player);
            Troop nearest = Nearest(at);
            return nearest != null && Apart(nearest.Squad.Centre, at) > about ? nearest.Squad.Centre : (Vector3?)null;
        }
    }
}
