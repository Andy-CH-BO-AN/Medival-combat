using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Mounts;
using MedievalCombat.Sieges;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The riders: drawn up in bands of ten on the five roads, they all charge at once, each band for a place of
    /// its own in the city, and from there on to another. For every one who falls another comes up the same road.
    /// The men of each road have a chief with a banner: when he falls they ride back out for a while.
    /// </summary>
    public sealed class Horde : MonoBehaviour
    {
        private const int BandSize = 10, PerFrame = 6;
        /// <summary>The foremost bands stand so far from their gate (m), beyond the bridge in the west, two abreast and so far apart.</summary>
        private const float FirstRow = 134f, Rows = 13f, Beside = 10.5f, LastRow = 184f;
        /// <summary>So many have to be missing on a road, or for so long (s), before more come up it.</summary>
        private const int Enough = 6;
        private const float LongEnough = 12f;
        /// <summary>A band is where it wanted to be this near to it (m), and looks about there for so long (s).</summary>
        private const float There = 14f, LooksAbout = 8f;
        /// <summary>Nearer than this to its goal it no longer gallops (m).</summary>
        private const float Reins = 30f;
        /// <summary>Horses without a rider that may be about for the player to catch.</summary>
        private const int LooseHorses = 12;
        /// <summary>So long do they stay away when their chief has fallen, and it takes as long as this until another leads them (s).</summary>
        public const float StayAway = 30f;
        private const float NextChief = 150f;
        /// <summary>On foot they go only so far out of the gate (m), and are waited for so much longer (s).</summary>
        private const float OutsideOnFoot = 20f, WaitsForThem = 45f;
        /// <summary>One of them near the player shouts this often (s), at most so far off (m); the roar is taken up again after so long, each time louder.</summary>
        private const float ShoutsEvery = 5f, Heard = 45f, RoarAgain = 2.8f;
        private const int Roars = 3;

        private sealed class Road
        {
            public int Gate, Quota, Standing, Bands;
            public float ShortSince = float.PositiveInfinity;
            public MeleeCombatant Chief;
            public float ChiefFrom = float.NegativeInfinity;
            /// <summary>Until then its men are out of the city.</summary>
            public float AwayUntil = float.NegativeInfinity;
            public bool IsAway;
            /// <summary>Their chief fell before they had set out.</summary>
            public bool LostEarly;
        }

        private sealed class Band
        {
            public Squad Squad;
            public Goal Goal;
            public Road Road;
            public float ThereSince = float.PositiveInfinity;
        }

        /// <summary>A place they go for.</summary>
        private sealed class Goal
        {
            /// <summary>As far as they get in the saddle, and where they want to get to.</summary>
            public Vector3 Before, Place;
            /// <summary>No horse gets to it.</summary>
            public bool OnFoot;
            /// <summary>The senators who hide there; null: none.</summary>
            public Refuge Refuge;
            /// <summary>Whom they want there; the place is where he stands.</summary>
            public Squad Prey;
        }

        private readonly List<Road> _roads = new List<Road>();
        private readonly List<Band> _bands = new List<Band>();
        private readonly List<MeleeCombatant> _men = new List<MeleeCombatant>();
        private Levy _levy;
        private GermanDress _dress;
        private InvasionPlan _plan;
        private Goal _his;
        private readonly List<Goal> _hunts = new List<Goal>(), _roams = new List<Goal>(), _climbs = new List<Goal>();
        private bool _charges, _coming, _leaves;
        private float _nextLook, _nextShout;
        private int _made;

        /// <summary>Everyone who has come so far; the fallen are taken out as they are cleared away.</summary>
        public IReadOnlyList<MeleeCombatant> Men => _men;
        /// <summary>Riders and those who have lost their horse, on their feet.</summary>
        public int Standing => _roads.Sum(r => r.Standing);
        /// <summary>How many have come up the roads after the first charge.</summary>
        public int CameLater { get; private set; }

        /// <summary>The chiefs who are about, one to a road.</summary>
        public IEnumerable<MeleeCombatant> Chiefs => _roads.Where(r => r.Chief != null && !r.Chief.IsDead).Select(r => r.Chief);

        /// <summary>Where they stand out on the roads.</summary>
        public IEnumerable<Vector3> Roads
        {
            get
            {
                foreach (Road road in _roads)
                {
                    yield return InvasionRoads.From(road.Gate, FirstRow).at;
                }
            }
        }

        // ------------------------------------------------------------------ drawn up

        /// <param name="refuges">Where those hide whom they have come for.</param>
        public IEnumerator DrawUp(Levy levy, IReadOnlyList<Refuge> refuges, GermanDress dress)
        {
            InvasionPlan plan = levy.Plan;
            (_levy, _plan, _dress) = (levy, plan, dress);
            Choose(refuges);
            int gates = C.MainStreets.Length, others = plan.Riders / (gates + 1);
            var taken = new List<Vector3>();
            for (int gate = 0; gate < gates; gate++)
            {
                var road = new Road { Gate = gate, Quota = gate == plan.Post.Gate ? plan.Riders - others * (gates - 1) : others };
                _roads.Add(road);
                int bands = Mathf.CeilToInt(road.Quota / (float)BandSize);
                for (int b = 0, i = 0; b < bands; b++)
                {
                    int count = road.Quota * (b + 1) / bands - i;
                    i += count;
                    bool alone = b == bands - 1 && b % 2 == 0;
                    yield return Raise(road, gate, FirstRow + b / 2 * Rows, alone ? 0f : b % 2 == 0 ? -Beside : Beside, count, taken, PerFrame);
                }
            }
        }

        /// <summary>Where there is something for them in the city: the player's post, where the senators hide, and else the squares and the sand.</summary>
        private void Choose(IReadOnlyList<Refuge> refuges)
        {
            Post post = _plan.Post;
            _his = new Goal { Before = post.Before, Place = post.Place, OnFoot = post.OnFoot };
            foreach (Refuge refuge in refuges)
            {
                _hunts.Add(new Goal { Before = refuge.Before, Place = refuge.Place, OnFoot = true, Refuge = refuge });
            }

            foreach (Vector3 open in new[] { Vector3.zero, new Vector3(0f, 0f, 84f), L.Point(L.ExitTunnelDegrees[1] * Mathf.Deg2Rad, L.OuterD + 6f), L.Point(C.MainStreets[3].Theta, 56f) })
            {
                _roams.Add(new Goal { Before = open, Place = open });
            }
        }

        /// <summary>A band of this road, set out before that gate, so far from it and so much to the side (m).</summary>
        private IEnumerator Raise(Road road, int gate, float metres, float aside, int count, List<Vector3> taken, int perFrame)
        {
            (Vector3 at, Vector3 inward) = InvasionRoads.From(gate, metres);
            Vector3 front = at + Vector3.Cross(Vector3.up, inward) * aside;
            List<Vector3> places = BattleGround.Ranks(_levy.Ground, front, inward, L.Point(C.MainStreets[gate].Theta, C.WallD - 8f), count, true, taken);
            Squad squad = _levy.Host.Raise(Sides.Second);
            squad.WayTo = _ => null; // each fights whom he meets, but they go where they are sent
            squad.Waits = at; // until all of it is there
            road.Standing += count;
            foreach (Vector3 place in places)
            {
                bool leads = road.Chief == null && Time.time >= road.ChiefFrom;
                Germans.Look look = leads ? Germans.Chief : Germans.Rider(_levy.Random);
                MeleeCombatant man = look.Man.Pick(_plan.Soldiers, _plan.Weapons, _plan.Mounts)
                    .Stand(_plan.FighterPrefab, _plan.Soldiers, _plan.Weapons, transform, place + Vector3.up * 0.05f, Quaternion.LookRotation(inward), _plan.Mounts);
                _dress.Put(man, look);
                if (leads)
                {
                    road.Chief = man;
                    Banner.Give(man, _dress);
                    man.Health.Died += (_, _) => LoseChief(road);
                }

                _levy.Enlist(man, squad);
                man.Health.Died += (_, _) => road.Standing--;
                _men.Add(man);
                if (++_made % perFrame == 0)
                {
                    yield return null;
                }
            }

            // Every other band on the player's road goes for his post.
            var band = new Band { Squad = squad, Road = road };
            Send(band, road.Gate == _plan.Post.Gate && road.Bands++ % 2 == 0 ? _his : Next());
            _bands.Add(band);
            if (_charges)
            {
                SetOff(squad);
            }

            if (_leaves || road.IsAway)
            {
                SendAway(band); // the last of them were just coming up when it was over, or their chief fell
            }
        }

        // ------------------------------------------------------------------ the charge

        /// <summary>How many of them are on their feet so near to a place (m), and no more than so much above or below it.</summary>
        public int Near(Vector3 place, float within, float above = float.PositiveInfinity)
        {
            int near = 0;
            foreach (MeleeCombatant man in _men)
            {
                near += man != null && !man.IsDead && (man.transform.position - place).sqrMagnitude < within * within && Mathf.Abs(man.transform.position.y - place.y) < above ? 1 : 0;
            }

            return near;
        }

        /// <summary>He has hurt one of them, or come so near that they do not wait for the end of the horn.</summary>
        public bool IsRousedBy(MeleeCombatant man)
        {
            const float near = 45f;
            foreach (MeleeCombatant rider in _men)
            {
                if (rider != null && (rider.IsDead || rider.Health.HasLastHit || (rider.transform.position - man.transform.position).sqrMagnitude < near * near))
                {
                    return true;
                }
            }

            return false;
        }

        public void Charge()
        {
            _charges = true;
            foreach (Band band in _bands)
            {
                Lead(band);
                SetOff(band.Squad);
            }

            StartCoroutine(Roar());
            foreach (Road road in _roads)
            {
                if (road.LostEarly)
                {
                    RideOut(road);
                }
            }
        }

        /// <summary>The roar they were feared for, again and again, and louder each time.</summary>
        private IEnumerator Roar()
        {
            for (int i = 0; i < Roars; i++)
            {
                // Hundreds of throats carry across the city, a sound in the game some forty metres: it is heard near him, from where they come.
                Vector3 him = _levy.Player.transform.position, from = InvasionRoads.From(_plan.Post.Gate, FirstRow).at - him;
                from.y = 0f;
                SiegeSounds.Play(SoundId.MobRoar, him + Vector3.up * 2f + from.normalized * (10f - 3f * i), 1f, CueTuning.WarRoar, matters: true);
                yield return new WaitForSeconds(RoarAgain);
            }
        }

        /// <summary>Now and then one of those who are near is heard.</summary>
        private void Shout()
        {
            _nextShout = Time.time + ShoutsEvery * (0.6f + 0.8f * (float)_levy.Random.NextDouble());
            Vector3 him = _levy.Player.transform.position;
            List<MeleeCombatant> near = _men.FindAll(m => m != null && !m.IsDead && (m.transform.position - him).sqrMagnitude < Heard * Heard);
            if (near.Count > 0)
            {
                SiegeSounds.Play(SoundId.Shout, near[_levy.Random.Next(near.Count)].transform.position + Vector3.up * 2f, 0.9f, CueTuning.WarShout * (0.93f + 0.14f * (float)_levy.Random.NextDouble()));
            }
        }

        // ------------------------------------------------------------------ the chiefs

        /// <summary>Their horn, low and twice: everybody of that road rides back out, and comes again after a while.</summary>
        private void LoseChief(Road road)
        {
            (road.Chief, road.ChiefFrom) = (null, Time.time + NextChief);
            if (!_charges)
            {
                road.LostEarly = true; // as soon as the others set out
            }
            else if (!_leaves)
            {
                RideOut(road);
            }
        }

        private void RideOut(Road road)
        {
            (road.IsAway, road.AwayUntil) = (true, Time.time + StayAway);
            StartCoroutine(BlowTheirHorn(InvasionRoads.From(road.Gate, FirstRow).at));
            foreach (Band band in _bands)
            {
                if (band.Road == road)
                {
                    SendAway(band);
                }
            }
        }

        private static IEnumerator BlowTheirHorn(Vector3 from)
        {
            for (int i = 0; i < 2; i++)
            {
                SiegeSounds.Play(SoundId.Horn, from, 1f, CueTuning.HornOfTheirs * 0.9f, matters: true);
                yield return new WaitForSeconds(CueTuning.HornAgain);
            }
        }

        private static bool IsOutside(Band band)
        {
            C.Locate(band.Squad.Centre.x, band.Squad.Centre.z, out _, out float d);
            return band.Squad.Standing == 0 || d > C.WallD + 4f;
        }

        private void BringBack(Road road)
        {
            road.IsAway = false;
            foreach (Band band in _bands)
            {
                if (band.Road == road)
                {
                    band.Squad.Ignores = null;
                    Send(band, Next());
                }
            }
        }

        private static void SetOff(Squad squad)
        {
            foreach (DuelistBrain man in squad.Members)
            {
                if (man != null && !man.Self.IsDead)
                {
                    man.enabled = true;
                }
            }
        }

        private void Update()
        {
            if (!_charges || Time.time < _nextLook)
            {
                return;
            }

            _nextLook = Time.time + 1f;
            foreach (Road road in _roads)
            {
                if (road.IsAway && !_leaves && Time.time >= road.AwayUntil && (Time.time >= road.AwayUntil + WaitsForThem || _bands.TrueForAll(b => b.Road != road || IsOutside(b))))
                {
                    BringBack(road);
                }
            }

            if (!_leaves && Time.time >= _nextShout)
            {
                Shout();
            }

            for (int i = _bands.Count - 1; i >= 0; i--)
            {
                Band band = _bands[i];
                if (band.Squad.Members.All(m => m == null || m.Self.IsDead))
                {
                    _levy.Host.Dismiss(band.Squad);
                    _bands.RemoveAt(i);
                }
                else
                {
                    Lead(band);
                }
            }

            _men.RemoveAll(m => m == null);
            ClearLooseHorses();
            if (!_coming && !_leaves)
            {
                StartCoroutine(MakeUp());
            }
        }

        /// <summary>Mostly where senators are left, the more the likelier; sometimes to the player, or just about.</summary>
        private Goal Next()
        {
            Goal climb = _climbs.Find(c => c.Prey.Standing > 0);
            if (climb != null && _levy.Random.NextDouble() < 0.2)
            {
                return climb;
            }

            int left = _hunts.Sum(h => h.Refuge.Left);
            double dice = _levy.Random.NextDouble();
            if (left == 0 || dice > 0.65)
            {
                return dice > 0.85 ? _his : _roams[_levy.Random.Next(_roams.Count)];
            }

            int one = _levy.Random.Next(left);
            foreach (Goal hunt in _hunts)
            {
                one -= hunt.Refuge.Left;
                if (one < 0)
                {
                    return hunt;
                }
            }

            return _his;
        }

        /// <summary>The way up to these is free now: some of them get off here and go for them.</summary>
        public void GoUpTo(Squad prey, Vector3 before) => _climbs.Add(new Goal { Before = before, Place = before, OnFoot = true, Prey = prey });

        /// <summary>The way up to them is held again: whoever was after them goes elsewhere.</summary>
        public void LeaveBe(Squad prey)
        {
            _climbs.RemoveAll(c => c.Prey == prey);
            foreach (Band band in _bands)
            {
                if (band.Goal.Prey == prey)
                {
                    Send(band, Next());
                }
            }
        }

        private static void Send(Band band, Goal goal)
        {
            (band.Goal, band.ThereSince) = (goal, float.PositiveInfinity);
            band.Squad.GetsOff = goal.OnFoot ? goal.Before : (Vector3?)null;
        }

        /// <summary>On to where it wants to go, and once it has found nothing there to the next place.</summary>
        private void Lead(Band band)
        {
            if (band.Goal.Prey?.Leader != null)
            {
                band.Goal.Place = band.Goal.Prey.Leader.transform.position;
            }

            bool rides = band.Squad.Riding || band.Squad.Standing == 0; // on foot they go all the way
            Vector3 goal = rides ? band.Goal.Before : band.Goal.Place, off = goal - band.Squad.Centre;
            bool upThere = Mathf.Abs(off.y) < 2f;
            off.y = 0f;
            float far = band.Squad.Standing > 0 ? off.magnitude : float.PositiveInfinity;
            if (far > There || !upThere || band.Squad.Engaged || _leaves || band.Road.IsAway)
            {
                band.ThereSince = float.PositiveInfinity;
            }
            else if (float.IsPositiveInfinity(band.ThereSince))
            {
                band.ThereSince = Time.time;
            }
            else if (Time.time > band.ThereSince + LooksAbout)
            {
                Send(band, Next());
            }

            if (band.Road.IsAway && !rides)
            {
                band.Squad.OpenUp(rush: true); // they run
            }

            band.Squad.Waits = goal;
            band.Squad.Gallops = far > Reins;
        }

        /// <summary>They have what they came for: they ride off again by the nearest road, and leave everybody alone who lets them.</summary>
        public void Leave()
        {
            _leaves = true;
            foreach (Band band in _bands)
            {
                SendAway(band);
            }
        }

        private void SendAway(Band band)
        {
            // Off for good by the nearest road; without their chief back up their own.
            Vector3 from = band.Squad.Standing > 0 ? band.Squad.Centre : _levy.Player.transform.position, away = from;
            float least = float.PositiveInfinity;
            foreach (Road road in _leaves ? _roads : new List<Road> { band.Road })
            {
                Vector3 end = InvasionRoads.From(road.Gate, _leaves ? LastRow : band.Squad.Riding || band.Squad.Standing == 0 ? FirstRow : OutsideOnFoot).at;
                if ((end - from).sqrMagnitude < least)
                {
                    (least, away) = ((end - from).sqrMagnitude, end);
                }
            }

            Send(band, new Goal { Before = away, Place = away });
            band.Squad.Ignores = _ => true;
            Lead(band);
        }

        /// <summary>One band at a time comes up a road on which enough have fallen.</summary>
        private IEnumerator MakeUp()
        {
            _coming = true;
            foreach (Road road in _roads)
            {
                if (_leaves)
                {
                    break;
                }

                if (road.IsAway)
                {
                    continue;
                }

                int missing = road.Quota - road.Standing;
                road.ShortSince = missing <= 0 ? float.PositiveInfinity : Mathf.Min(road.ShortSince, Time.time);
                if (missing < Enough && Time.time < road.ShortSince + LongEnough)
                {
                    continue;
                }

                int count = Mathf.Min(missing, BandSize);
                road.ShortSince = float.PositiveInfinity;
                var taken = _men.Where(m => m != null && !m.IsDead).Select(m => m.transform.position).ToList();
                CameLater += count;
                yield return Raise(road, OutOfSight(road.Gate), LastRow, 0f, count, taken, 1);
            }

            _coming = false;
        }

        /// <summary>This road, or the next where the player stands out on it: nobody comes out of thin air before him.</summary>
        private int OutOfSight(int gate)
        {
            const float near = 90f;
            for (int i = 0; i < _roads.Count; i++, gate = (gate + 1) % _roads.Count)
            {
                if ((InvasionRoads.From(gate, LastRow).at - _levy.Player.transform.position).sqrMagnitude > near * near)
                {
                    break;
                }
            }

            return gate;
        }

        /// <summary>One of too many horses without a rider goes, where nobody sees it.</summary>
        private void ClearLooseHorses()
        {
            Camera view = Camera.main;
            if (view == null)
            {
                return;
            }

            int loose = 0;
            Mount farthest = null;
            float most = 40f * 40f;
            foreach (Mount mount in Mount.All)
            {
                if (mount.Rider != null || mount.IsDead)
                {
                    continue;
                }

                loose++;
                Vector3 off = mount.transform.position - view.transform.position;
                if (off.sqrMagnitude > most && (Vector3.Dot(off, view.transform.forward) < 0f || off.sqrMagnitude > 90f * 90f))
                {
                    (most, farthest) = (off.sqrMagnitude, mount);
                }
            }

            if (loose > LooseHorses && farthest != null)
            {
                Destroy(farthest.gameObject);
            }
        }
    }
}
