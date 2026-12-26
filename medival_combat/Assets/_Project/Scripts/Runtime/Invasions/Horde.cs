using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The riders: drawn up in bands of ten on the five roads, they all charge at once, each band for a place of
    /// its own in the city, and from there on to another. For every one who falls another comes up the same road.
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

        private sealed class Road
        {
            public int Gate, Quota, Standing, Bands;
            public float ShortSince = float.PositiveInfinity;
        }

        private sealed class Band
        {
            public Squad Squad;
            public Vector3 Goal;
            /// <summary>It goes for the player's post.</summary>
            public bool His;
            public float ThereSince = float.PositiveInfinity;
        }

        private readonly List<Road> _roads = new List<Road>();
        private readonly List<Band> _bands = new List<Band>();
        private readonly List<MeleeCombatant> _men = new List<MeleeCombatant>();
        private InvasionPlan _plan;
        private NavGround _ground;
        private Host _host;
        private Thrift _thrift;
        private Fallen _fallen;
        private MeleeCombatant _player;
        private System.Random _rng;
        private DuelistProfile _profile;
        private Vector3[] _goals;
        private bool _charges, _coming;
        private float _nextLook;
        private int _made;

        /// <summary>Everyone who has come so far; the fallen are taken out as they are cleared away.</summary>
        public IReadOnlyList<MeleeCombatant> Men => _men;
        /// <summary>Riders and those who have lost their horse, on their feet.</summary>
        public int Standing => _roads.Sum(r => r.Standing);
        /// <summary>How many have come up the roads after the first charge.</summary>
        public int CameLater { get; private set; }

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

        public IEnumerator DrawUp(InvasionPlan plan, NavGround ground, Host host, Thrift thrift, MeleeCombatant player)
        {
            (_plan, _ground, _host, _thrift, _player) = (plan, ground, host, thrift, player);
            _rng = plan.Seed != 0 ? new System.Random(plan.Seed) : new System.Random();
            _profile = DuelSettings.Profile(plan.Difficulty);
            _fallen = gameObject.AddComponent<Fallen>();
            _goals = Goals();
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

        /// <summary>Where there is something for them in the city: before the great buildings, on the plaza, and the sand.</summary>
        private static Vector3[] Goals()
        {
            var goals = new List<Vector3>();
            foreach (Post post in Posts.All)
            {
                if (!post.IsGate && post.Id != "wall")
                {
                    goals.Add(post.Before);
                }
            }

            goals.Add(Vector3.zero);
            goals.Add(L.Point(L.ExitTunnelDegrees[1] * Mathf.Deg2Rad, L.OuterD + 6f));
            goals.Add(L.Point(C.MainStreets[3].Theta, 56f));
            return goals.ToArray();
        }

        /// <summary>A band of this road, set out before that gate, so far from it and so much to the side (m).</summary>
        private IEnumerator Raise(Road road, int gate, float metres, float aside, int count, List<Vector3> taken, int perFrame)
        {
            (Vector3 at, Vector3 inward) = InvasionRoads.From(gate, metres);
            Vector3 front = at + Vector3.Cross(Vector3.up, inward) * aside;
            List<Vector3> places = BattleGround.Ranks(_ground, front, inward, L.Point(C.MainStreets[gate].Theta, C.WallD - 8f), count, true, taken);
            Squad squad = _host.Raise(Sides.Second);
            squad.Waits = at; // until all of it is there
            road.Standing += count;
            foreach (Vector3 place in places)
            {
                MeleeCombatant man = Germans.Rider(_plan.Soldiers, _plan.Weapons, _plan.Mounts, _rng)
                    .Stand(_plan.FighterPrefab, _plan.Soldiers, _plan.Weapons, transform, place + Vector3.up * 0.05f, Quaternion.LookRotation(inward), _plan.Mounts);
                man.Side = Sides.Second;
                var brain = man.GetComponent<DuelistBrain>();
                (brain.Host, brain.Seed, brain.Profile, brain.ThinkEvery) = (_host, _rng.Next(1, int.MaxValue), _profile, 0.1f);
                squad.Add(brain);
                man.Health.Died += (_, _) => OnFell(road, man);
                _men.Add(man);
                _thrift.Watch(new[] { man });
                if (++_made % perFrame == 0)
                {
                    yield return null;
                }
            }

            // Every other band on the player's road goes for his post.
            var band = new Band { Squad = squad };
            Send(band, road.Gate == _plan.Post.Gate && road.Bands++ % 2 == 0);
            _bands.Add(band);
            if (_charges)
            {
                SetOff(squad);
            }
        }

        private void OnFell(Road road, MeleeCombatant man)
        {
            road.Standing--;
            _fallen.Add(man);
        }

        // ------------------------------------------------------------------ the charge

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
            for (int i = _bands.Count - 1; i >= 0; i--)
            {
                Band band = _bands[i];
                if (band.Squad.Members.All(m => m == null || m.Self.IsDead))
                {
                    _host.Dismiss(band.Squad);
                    _bands.RemoveAt(i);
                }
                else
                {
                    Lead(band);
                }
            }

            _men.RemoveAll(m => m == null);
            ClearLooseHorses();
            if (!_coming)
            {
                StartCoroutine(MakeUp());
            }
        }

        /// <summary>To the player's post, or to any other place.</summary>
        private void Send(Band band, bool his)
        {
            (band.His, band.ThereSince) = (his, float.PositiveInfinity);
            band.Goal = his ? _plan.Post.Before : _goals[_rng.Next(_goals.Length)];
            band.Squad.GetsOff = his && _plan.Post.OnFoot;
        }

        /// <summary>On to where it wants to go, and once it has found nothing there to the next place.</summary>
        private void Lead(Band band)
        {
            if (band.Squad.GetsOff && band.Squad.Standing > 0 && !band.Squad.Riding)
            {
                band.Goal = _plan.Post.Place; // on foot they get right up to him
            }

            Vector3 off = band.Goal - band.Squad.Centre;
            off.y = 0f;
            float far = band.Squad.Standing > 0 ? off.magnitude : float.PositiveInfinity;
            if (far > There || band.Squad.Engaged)
            {
                band.ThereSince = float.PositiveInfinity;
            }
            else if (float.IsPositiveInfinity(band.ThereSince))
            {
                band.ThereSince = Time.time;
            }
            else if (Time.time > band.ThereSince + LooksAbout)
            {
                Send(band, !band.His && _rng.Next(2) == 0);
            }

            band.Squad.Waits = band.Goal;
            band.Squad.Gallops = far > Reins;
        }

        /// <summary>One band at a time comes up a road on which enough have fallen.</summary>
        private IEnumerator MakeUp()
        {
            _coming = true;
            foreach (Road road in _roads)
            {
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
                if ((InvasionRoads.From(gate, LastRow).at - _player.transform.position).sqrMagnitude > near * near)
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
