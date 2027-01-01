using System;
using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using UnityEngine;
using Random = System.Random;

namespace MedievalCombat.Raids
{
    /// <summary>
    /// Now and then bandits fall upon the town while the player walks about in it, on foot and on horses,
    /// through every gate at once. The bell rings; the guards leave what they are doing and hold the nearest
    /// gate, those with bows go up the gatehouses, and everybody else hides. The player may help: the town's
    /// people count him as one of theirs until it is over. When few of the bandits are left, those run. Then
    /// everybody goes back to his place, and later others take the places of the fallen.
    /// Beside the town's own component, in the scenes where one walks about; <see cref="RaidSettings"/> says
    /// when and how many.
    /// </summary>
    public sealed partial class TownRaids : MonoBehaviour
    {
        public enum State
        {
            Quiet,
            /// <summary>The bell has rung.</summary>
            Raided,
            /// <summary>The last of them run.</summary>
            Fleeing,
            /// <summary>The guards go back to their places.</summary>
            StandingDown,
        }

        [SerializeField] private RaidSettings settings;

        /// <summary>From sight to sight: raiders are put down no nearer to the player than this (m).</summary>
        private const float NotBefore = 40f;
        /// <summary>Those who run and are held up are gone after this long, wherever they are (s); so with guards on their way home.</summary>
        private const float GoneAfter = 100f, HomeAfter = 90f;
        /// <summary>A guard on foot goes for nobody further from his place than this (m); a mounted one; one who cannot get to a gate.</summary>
        private const float FootLeash = 16f, RidingLeash = 45f, LoneLeash = 14f;

        private sealed class Townsman
        {
            public TownVillagerBrain Brain;
            public MeleeCombatant Self;
            public DuelistBrain Fighter;
            public Vector3 Home;
            public Quaternion Facing;
            public Mount Mount;
            public bool Rode;
            public float FellAt = float.PositiveInfinity;
            public bool OnDuty;
        }

        private sealed class Band
        {
            public Entrance Entrance;
            public Vector3 From;
            public int Count;
            public bool Riding;
            public float Due;
        }

        private readonly List<Townsman> _people = new List<Townsman>();
        private readonly List<MeleeCombatant> _defenders = new List<MeleeCombatant>();
        private readonly List<Band> _bands = new List<Band>();
        private readonly List<(DuelistBrain brain, MeleeCombatant man, Vector3 from)> _raiders = new List<(DuelistBrain, MeleeCombatant, Vector3)>();
        private Random _rng = new Random();
        private RaidPlan _plan;
        private Transform _camp;
        private Host _host;
        private MeleeCombatant _player;
        private CombatAudio _audio;
        private NavGround _ground;
        private bool _preparing;
        private bool _now;

        public State Current { get; private set; } = State.Quiet;
        /// <summary>All who fight in the raid that goes on; null before the first.</summary>
        public Host Host => _host;
        public RaidSettings Settings { get => settings; set => settings = value; }
        /// <summary>How many came this time, and how many of them still stand.</summary>
        public int Raiders => _raiders.Count;
        public int RaidersStanding { get; private set; }
        /// <summary>Guards who held a gate, a tower or a wall this time, and how many of them still stand.</summary>
        public int Guards { get; private set; }
        public int GuardsStanding { get; private set; }
        /// <summary>Those guards themselves, the fallen too; some may be gone (null).</summary>
        public IReadOnlyList<MeleeCombatant> Defenders => _defenders;

        /// <summary>Raised once a raid, when it is decided: the town has held (true) or lies open to them.</summary>
        public event Action<bool> Decided;

        /// <summary>They come through these gates only, by their number in the plan; null: through all.</summary>
        public int[] Through { get; set; }

        /// <summary>The bell has rung this many strokes (for tests).</summary>
        public int Strokes { get; private set; }

        /// <summary>The same number, the same raids; otherwise no two are alike (for tests).</summary>
        public int Seed { set => _rng = new Random(value); }

        /// <summary>The next raid comes at once.</summary>
        [ContextMenu("Raid now")]
        public void RaidNow() => _now = true;

        private IEnumerator Start()
        {
            yield return null; // the town has been built, and its people have come out
            yield return null;
            _plan = RaidPlan.Of(gameObject);
            var controls = FindAnyObjectByType<PlayerCombatInput>();
            if (BattleMatch.Active != null || _plan == null || settings == null || !settings.IsReady || controls == null)
            {
                enabled = false;
                yield break;
            }

            _player = controls.GetComponent<MeleeCombatant>();
            Meet();
            _preparing = true;
            yield return NavGround.Prepare(_plan.Ground);
            _preparing = false;
            _ground = NavGround.Current;
            if (Jobs.Duty.Job == null || Jobs.Duty.Job.Kind == Jobs.JobKind.Defence) // every other job sees to it itself
            {
                AllegianceLight.OnAll(gameObject, _player, Jobs.Stock.Found.Soldiers.AllegianceLight);
            }

            if (Jobs.Duty.Job == null)
            {
                gameObject.AddComponent<CampDwellers>().Settle(this, _plan.Camp, _player);
            }

            float wait = Pause(settings.firstAfter);
            while (true)
            {
                for (float due = Time.time + wait; !_now && Time.time < due;)
                {
                    yield return new WaitForSeconds(1f);
                    ReplaceOne();
                }

                Meet();
                while (!IsCalm())
                {
                    yield return new WaitForSeconds(1f); // they have enough to do with him
                }

                _now = false;
                yield return Raid();
                wait = Pause(settings.nextAfter);
            }
        }

        /// <summary>To a sellsword no raid comes of itself: it is a job, and begins when he takes it.</summary>
        private float Pause(Vector2 range) => PlayerCareer.OnDuty ? float.PositiveInfinity : Range(range);

        private void OnDestroy()
        {
            if (_preparing || (_ground != null && NavGround.Current == _ground))
            {
                NavGround.Clear();
            }
        }

        // ------------------------------------------------------------------ the raid

        private IEnumerator Raid()
        {
            if (_ground == null || NavGround.Current != _ground)
            {
                yield break; // no way to find
            }

            if (Through != null)
            {
                _plan.Entrances = Array.ConvertAll(Through, i => _plan.Entrances[i]);
                Through = null;
            }

            Current = State.Raided;
            float began = Time.time;
            _raiders.Clear();
            RaidersStanding = 0;
            BreakCamp();

            _camp = new GameObject("Raid").transform;
            _camp.SetParent(transform, false);
            _host = _camp.gameObject.AddComponent<Host>();
            var fallen = _camp.gameObject.AddComponent<Fallen>();
            _player.Side = Sides.Townsfolk;
            StartCoroutine(RingTheBell());
            CallToArms();
            Hide();
            GatherBands(began);

            var taken = new List<Vector3>();
            foreach (Band band in _bands)
            {
                while (Time.time < band.Due)
                {
                    CountGuards();
                    yield return null;
                }

                yield return Come(band, taken, fallen);
            }

            float lost = float.PositiveInfinity;
            bool decided = false;
            while (CountRaiders() > 0)
            {
                CountGuards();
                lost = GuardsStanding == 0 ? Mathf.Min(lost, Time.time) : float.PositiveInfinity;
                bool held = RaidersStanding <= _raiders.Count * settings.runsAt || (GuardsStanding > 0 && Time.time > began + settings.longest);
                if (held || Time.time > lost + settings.plundersFor)
                {
                    decided = true;
                    Decided?.Invoke(held);
                    yield return Run();
                    break;
                }

                yield return new WaitForSeconds(0.5f);
            }

            if (!decided)
            {
                Decided?.Invoke(true); // they fell one after the other before anybody counted
            }

            CountGuards();
            yield return StandDown();
            _host.enabled = false; // nobody goes with him any more
            _player.Side = Sides.None;
            Current = State.Quiet;
        }

        /// <summary>Takes away what lay about since the last time, but no horse that somebody has found himself.</summary>
        private void BreakCamp()
        {
            if (_camp == null)
            {
                return;
            }

            foreach (Mount mount in _camp.GetComponentsInChildren<Mount>())
            {
                if (mount.Rider != null && !mount.IsDead)
                {
                    mount.transform.SetParent(transform, true);
                }
            }

            Destroy(_camp.gameObject);
        }

        private IEnumerator RingTheBell()
        {
            for (int i = 0; i < settings.strokes; i++)
            {
                if (_audio == null)
                {
                    _audio = FindAnyObjectByType<CombatAudio>();
                }

                Strokes++;
                if (_audio != null)
                {
                    // Pulled in haste: no two strokes alike.
                    _audio.Play(SoundId.AlarmBell, _plan.Bell, Range(new Vector2(0.8f, 1f)), 1f, matters: true);
                }

                yield return new WaitForSeconds(settings.strokeEvery * Range(new Vector2(0.9f, 1.12f)));
            }
        }

        /// <summary>Divides them among the ways in: a band of riders where riders get through, and the rest on foot in bands of about ten.</summary>
        private void GatherBands(float now)
        {
            _bands.Clear();
            int all = Mathf.RoundToInt(settings.raidersPerGuard * Guards), before = 0;
            for (int i = 0; i < _plan.Entrances.Length; i++)
            {
                Entrance entrance = _plan.Entrances[i];
                int here = all * (i + 1) / _plan.Entrances.Length - before;
                before += here;
                Vector3 inside = entrance.Gate - entrance.Outward * 6f;
                bool rideable = settings.horse != null && settings.ridingArms.Length > 0
                    && _ground.IsReachable(entrance.From[0], inside, true);
                int riding = rideable ? Mathf.RoundToInt(here * settings.ridingShare) : 0;
                AddBands(entrance, riding, true, now);
                AddBands(entrance, here - riding, false, now);
            }

            _bands.Sort((a, b) => a.Due.CompareTo(b.Due));
        }

        private void AddBands(Entrance entrance, int men, bool riding, float now)
        {
            int bands = Mathf.CeilToInt(men / 12f);
            for (int b = 0, i = 0; b < bands; b++)
            {
                int upTo = men * (b + 1) / bands;
                _bands.Add(new Band
                {
                    Entrance = entrance, From = From(entrance, b + _rng.Next(2)), Count = upTo - i, Riding = riding, Due = now + Range(settings.bandAfterBell),
                });
                i = upTo;
            }
        }

        /// <summary>One of the places they come from there, not under the player's nose.</summary>
        private Vector3 From(Entrance entrance, int first)
        {
            Vector3 best = entrance.From[0];
            float far = float.NegativeInfinity;
            for (int i = 0; i < entrance.From.Length; i++)
            {
                Vector3 place = entrance.From[(first + i) % entrance.From.Length];
                float distance = Vector3.Distance(place, _player.transform.position);
                if (distance > NotBefore)
                {
                    return place;
                }

                if (distance > far)
                {
                    (far, best) = (distance, place);
                }
            }

            return best;
        }

        /// <summary>They come out of the country, one a frame: putting a whole man there takes a moment.</summary>
        private IEnumerator Come(Band band, List<Vector3> taken, Fallen fallen)
        {
            Vector3 facing = Flat(band.Entrance.Gate - band.From).normalized;
            List<Vector3> places = BattleGround.Ranks(_ground, band.From, facing, band.Entrance.Gate - band.Entrance.Outward * 6f, band.Count, band.Riding, taken);
            Squad squad = _host.Raise(Sides.Raiders);
            foreach (Vector3 place in places)
            {
                DuelistBrain brain = Put(place, Quaternion.LookRotation(facing), band.Riding, fallen);
                squad.Add(brain);
                _raiders.Add((brain, brain.GetComponent<MeleeCombatant>(), band.From));
                RaidersStanding++;
                yield return null;
            }
        }

        private DuelistBrain Put(Vector3 place, Quaternion facing, bool riding, Fallen fallen)
        {
            GameObject look = settings.looks[_rng.Next(settings.looks.Length)];
            bool bow = !riding && settings.bows.Length > 0 && _rng.NextDouble() < settings.bowShare;
            RaidSettings.Arms arms = bow ? new RaidSettings.Arms { weapon = settings.bows[_rng.Next(settings.bows.Length)] }
                : riding ? settings.ridingArms[_rng.Next(settings.ridingArms.Length)]
                : settings.arms[_rng.Next(settings.arms.Length)];
            var go = new GameObject($"Raider_{_raiders.Count + 1:00}");
            go.transform.SetParent(_camp, false);
            go.transform.SetPositionAndRotation(place + Vector3.up * 0.05f, facing);
            MeleeCombatant man = TownFighter.Body(go, look, arms.weapon, arms.shield);
            man.Side = Sides.Raiders;
            man.Health.Died += (_, _) => fallen.Add(man);
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.01f, go.GetComponent<SoldierBody>().Model.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
            if (riding)
            {
                TownFighter.Mount(man, settings.horse, _camp, place, facing);
            }

            return Fighter(go, raider: true);
        }

        /// <summary>The brain he fights a battle with.</summary>
        private DuelistBrain Fighter(GameObject man, bool raider)
        {
            if (!man.TryGetComponent(out DuelistBrain brain))
            {
                brain = man.AddComponent<DuelistBrain>();
            }

            brain.Host = _host;
            brain.Seed = _rng.Next(1, int.MaxValue);
            brain.Profile = DuelSettings.Profile(raider ? Jobs.Duty.Difficulty : DuelSettings.Difficulty);
            brain.ThinkEvery = 0.1f;
            return brain;
        }

        /// <summary>Those who are left run back to where they came from, and are gone once nobody sees them.</summary>
        private IEnumerator Run()
        {
            Current = State.Fleeing;
            foreach ((DuelistBrain brain, MeleeCombatant man, Vector3 from) in _raiders)
            {
                if (man != null && !man.IsDead)
                {
                    brain.Hold(new Station { Place = from, Facing = Flat(from - _plan.Middle).normalized, Leash = 0f });
                }
            }

            float until = Time.time + GoneAfter;
            while (CountRaiders() > 0)
            {
                foreach ((DuelistBrain brain, MeleeCombatant man, Vector3 from) in _raiders)
                {
                    if (man != null && !man.IsDead && (Time.time > until || (Flat(from - man.transform.position).sqrMagnitude < 144f && OutOfSight(man.transform.position))))
                    {
                        App.FighterPick.Remove(man);
                    }
                }

                yield return new WaitForSeconds(0.5f);
            }
        }

        private int CountRaiders()
        {
            RaidersStanding = 0;
            foreach ((DuelistBrain _, MeleeCombatant man, Vector3 _) in _raiders)
            {
                RaidersStanding += man != null && man.gameObject.activeSelf && !man.IsDead ? 1 : 0;
            }

            return RaidersStanding;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The player does not see this place: far off, or not before his eyes.</summary>
        private bool OutOfSight(Vector3 place)
        {
            float distance = Vector3.Distance(place, _player.transform.position);
            Camera eyes = Camera.main;
            if (distance > 95f * FarSight.Times || eyes == null)
            {
                return true;
            }

            Vector3 seen = eyes.WorldToViewportPoint(place + Vector3.up);
            (seen.x, seen.y) = (0.5f + (seen.x - 0.5f) / FarSight.Times, 0.5f + (seen.y - 0.5f) / FarSight.Times); // the view will open again
            return distance > 18f && (seen.z < 0f || seen.x < -0.15f || seen.x > 1.15f || seen.y < -0.3f || seen.y > 1.3f);
        }

        private float Range(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)_rng.NextDouble());

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
