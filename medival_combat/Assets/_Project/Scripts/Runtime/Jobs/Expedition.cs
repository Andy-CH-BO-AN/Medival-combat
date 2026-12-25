using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using MedievalCombat.Raids;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A job in the country outside a town: the player goes there with him who gave it and a few more, who
    /// follow him until there is a fight and then see to it themselves. A player who falls watches them.
    /// </summary>
    public abstract class Expedition : MonoBehaviour
    {
        private const float WatchAfter = 2.5f, FollowEvery = 0.3f, Behind = 3f, RidingBehind = 6f, CalmAfter = 8f;
        /// <summary>The fallen player's men have this long to end it without him (s).</summary>
        private const float WithoutHim = 180f;

        private readonly List<MeleeCombatant> _party = new List<MeleeCombatant>();
        private readonly List<(MeleeCombatant man, DuelistBrain brain)> _bandits = new List<(MeleeCombatant, DuelistBrain)>();
        private RaidSettings _who;
        private Spectator _spectator;
        private SettlementScreen _screen;
        private Host _host;
        private Squad _squad;
        private Transform _camp;
        private Fallen _fallen;
        private Vector3 _heading;
        private float _fellAt, _nextFollow, _struckAt = float.NegativeInfinity;
        private bool _ready;
        private GUIStyle _line;

        protected readonly System.Random Rng = new System.Random();
        protected MeleeCombatant Player { get; private set; }
        protected NavGround Ground { get; private set; }
        protected CampSite Site => SiteOf(Duty.Job);
        protected IReadOnlyList<(MeleeCombatant man, DuelistBrain brain)> Bandits => _bandits;
        protected int BanditsStanding => _bandits.Count(one => !one.man.IsDead);
        protected int PartyStanding => _party.Count(man => !man.IsDead);

        private static CampSite SiteOf(Job job) => job.Field == DuelField.VikingTown ? CampSite.Viking : CampSite.Medieval;

        /// <summary>How high the land is there, also before there is any.</summary>
        private static Vector3 Land(Job job, Vector2 p) => new Vector3(p.x,
            job.Field == DuelField.VikingTown ? TownLayout.Height(p.x, p.y) : MedievalTownLayout.TerrainHeight(p.x, p.y), p.y);

        /// <summary>Where the player begins such a job, and the way he looks; null: where everybody comes into the scene.</summary>
        public static (Vector3 at, float yaw)? StartOf(Job job)
        {
            Vector2 at, towards;
            switch (job.Kind)
            {
                case JobKind.Patrol:
                    (at, towards) = (job.Stops[0], job.Stops[1]);
                    break;
                case JobKind.Camp:
                    CampSite camp = SiteOf(job);
                    (at, towards) = (camp.Ways[0][1], camp.Centre);
                    break;
                default:
                    return null;
            }

            return (Land(job, at) + Vector3.up * 0.1f, Mathf.Atan2(towards.x - at.x, towards.y - at.y) * Mathf.Rad2Deg);
        }

        private IEnumerator Start()
        {
            Player = FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            if (Player.TryGetComponent(out PlayerVitals vitals))
            {
                vitals.AutoRespawn = false;
            }

            Player.Side = Sides.Townsfolk;
            Player.Health.Died += (_, _) => _fellAt = Time.time;
            _screen = gameObject.AddComponent<SettlementScreen>();
            _spectator = gameObject.AddComponent<Spectator>();
            gameObject.AddComponent<Tally>().Keep(Duty.Score, Player, man => man.Side == Sides.Raiders);

            var raids = FindAnyObjectByType<TownRaids>(); // no raid comes while he is on duty, but it knows the ground
            _who = raids.Settings;
            for (int i = 0; i < 3; i++)
            {
                yield return null; // the town is built
            }

            foreach (TownPatrol round in FindObjectsByType<TownPatrol>())
            {
                if (round.TryGetComponent(out MeleeCombatant rider) && rider.Ride != null)
                {
                    FighterPick.Remove(rider); // those who ride round outside would find the bandits before him
                }
            }

            while (NavGround.Current == null)
            {
                yield return null;
            }

            Ground = NavGround.Current;
            _camp = new GameObject("Expedition").transform;
            _host = _camp.gameObject.AddComponent<Host>();
            _fallen = _camp.gameObject.AddComponent<Fallen>();
            _heading = Flat(Player.transform.forward).normalized;
            yield return Gather();
            yield return Prepare();
            _ready = true;
        }

        /// <summary>Those who go with him, behind him.</summary>
        private IEnumerator Gather()
        {
            Job job = Duty.Job;
            Giver.Person giver = System.Array.Find(TownBook.People, one => one.Id == job.Giver);
            var men = new List<(Foe foe, string name)> { (giver.Body, giver.Name) };
            men.AddRange(job.Party.Select((foe, i) => (foe, $"Guard_{i + 1}")));
            Vector3 at = Player.transform.position;
            var taken = new List<Vector3> { at };
            List<Vector3> places = BattleGround.Ranks(Ground, at - _heading * Behind, _heading, at, men.Count, false, taken);
            _squad = _host.Raise(Sides.Townsfolk);
            Stock stock = Stock.Found;
            for (int i = 0; i < men.Count; i++)
            {
                FighterPick pick = men[i].foe.Pick(stock.Soldiers, stock.Weapons, stock.Mounts);
                MeleeCombatant man = Man(men[i].name, places[i], _heading, Sides.Townsfolk, stock.Soldiers.Prefabs[pick.Look], stock.Weapons.Get(pick.Weapon), stock.Weapons.Shield(pick.Shield));
                _squad.Add(Brain(man));
                _party.Add(man);
                yield return null;
            }
        }

        /// <summary>Puts the bandits where they belong.</summary>
        protected abstract IEnumerator Prepare();

        /// <summary>What there is to see to while it goes on; <see cref="End"/> ends it.</summary>
        protected abstract void Look();

        /// <summary>The line above, and the place to go to if there is one.</summary>
        protected abstract string Says(out Vector3? goal);

        // ------------------------------------------------------------------ men

        private MeleeCombatant Man(string name, Vector3 place, Vector3 facing, int side, GameObject look, WeaponDefinition weapon, ShieldDefinition shield)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_camp, false);
            go.transform.SetPositionAndRotation(place + Vector3.up * 0.05f, Quaternion.LookRotation(facing));
            MeleeCombatant man = TownFighter.Body(go, look, weapon, shield);
            man.Side = side;
            man.Health.Died += (_, _) => _fallen.Add(man);
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.01f, go.GetComponent<SoldierBody>().Model.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
            return man;
        }

        private DuelistBrain Brain(MeleeCombatant man)
        {
            var brain = man.gameObject.AddComponent<DuelistBrain>();
            brain.Host = _host;
            brain.Seed = Rng.Next(1, int.MaxValue);
            brain.Profile = DuelSettings.Profile(DuelSettings.Difficulty);
            brain.ThinkEvery = 0.1f;
            return brain;
        }

        protected Squad Band() => _host.Raise(Sides.Raiders);

        /// <summary>One of them at his post, as raiders look and arm themselves, or as this one does.</summary>
        protected MeleeCombatant Bandit(Squad band, Station station, bool bow = false, Foe foe = null)
        {
            GameObject look;
            WeaponDefinition weapon;
            ShieldDefinition shield = null;
            if (foe != null)
            {
                Stock stock = Stock.Found;
                FighterPick pick = foe.Pick(stock.Soldiers, stock.Weapons, stock.Mounts);
                (look, weapon, shield) = (stock.Soldiers.Prefabs[pick.Look], stock.Weapons.Get(pick.Weapon), stock.Weapons.Shield(pick.Shield));
            }
            else
            {
                look = _who.looks[Rng.Next(_who.looks.Length)];
                RaidSettings.Arms arms = _who.arms[Rng.Next(_who.arms.Length)];
                (weapon, shield) = bow && _who.bows.Length > 0 ? (_who.bows[Rng.Next(_who.bows.Length)], null) : (arms.weapon, arms.shield);
            }

            MeleeCombatant man = Man($"Bandit_{_bandits.Count + 1:00}", station.Place, station.Facing, Sides.Raiders, look, weapon, shield);
            DuelistBrain brain = Brain(man);
            band.Add(brain);
            brain.Hold(station);
            man.Health.Damaged += (_, _) => _struckAt = Time.time;
            _bandits.Add((man, brain));
            return man;
        }

        /// <summary>Somebody has been hurt, or goes for one of them: there is a fight.</summary>
        protected bool IsFight => Time.time < _struckAt + CalmAfter || _bandits.Any(one => !one.man.IsDead && one.brain.Opponent != null);

        /// <summary>From now on they go for whoever comes, wherever he is within this of their posts (m).</summary>
        protected void Rouse(float leash)
        {
            foreach ((MeleeCombatant _, DuelistBrain brain) in _bandits)
            {
                if (brain.Station != null)
                {
                    brain.Station.Leash = Mathf.Max(brain.Station.Leash, leash);
                }
            }
        }

        protected Vector3 OnGround(Vector2 p, float within = 6f) => Ground.TryPlace(Land(Duty.Job, p), false, out Vector3 place, within) ? place : Land(Duty.Job, p);

        protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>His men go after him while it is quiet, and fight as they see fit when it is not.</summary>
        private void Lead(bool fight)
        {
            _squad.HoldsFire = !fight && !Player.IsDead; // an archer sees them long before the others get there
            if (Player.IsDead || fight)
            {
                if (_squad.Order != SquadOrder.None)
                {
                    _squad.Release();
                }

                return;
            }

            if (Time.time < _nextFollow)
            {
                return;
            }

            _nextFollow = Time.time + FollowEvery;
            Vector3 way = Flat(Player.transform.position - _squad.Post);
            if (_squad.Order == SquadOrder.Follow && way.sqrMagnitude > 25f)
            {
                _heading = way.normalized; // the way he goes, not where he looks
            }

            Vector3 behind = Player.transform.position - _heading * (Player.Ride != null ? RidingBehind : Behind);
            if (Ground.TryPlace(behind, false, out Vector3 place))
            {
                _squad.Obey(SquadOrder.Follow, place, _heading);
            }
        }

        // ------------------------------------------------------------------ every frame

        private void Update()
        {
            if (!_ready || _screen.Settlement != null)
            {
                return;
            }

            Lead(BanditsStanding > 0 && IsFight);
            Look();
            if (_screen.Settlement != null || !Player.IsDead)
            {
                return;
            }

            if (PartyStanding == 0 || Time.time > _fellAt + WithoutHim)
            {
                End(false, "任務失敗", PartyStanding == 0 ? "你們都倒下了" : "沒有你，剩下的人撤了回去");
            }
            else if (!_spectator.enabled && Time.time >= _fellAt + WatchAfter)
            {
                _spectator.Watch(() => _party, Player.transform.position, () => _screen.IsShown);
            }
        }

        protected void End(bool won, string title, string says) => _screen.Show(Settlement.Of(won, !Player.IsDead, title, says));

        private void OnGUI()
        {
            if (!_ready || _screen.Settlement != null || GamePause.IsPaused || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            _line ??= new GUIStyle(MenuStyle.Row) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
            MenuStyle.Word(new Rect(0f, 40f, MenuStyle.Width, 36f), Says(out Vector3? goal), _line, 0.85f);
            if (_spectator.enabled)
            {
                MenuStyle.Word(new Rect(0f, MenuStyle.Height - 80f, MenuStyle.Width, 36f), "你倒下了，正在看同伴作戰　　A、D 換人", _line, 0.7f);
            }
            else if (goal != null)
            {
                Mark(goal.Value);
            }
        }

        /// <summary>Where to go, over the place itself; at the edge of the picture when it is not in it.</summary>
        private void Mark(Vector3 goal)
        {
            Camera eyes = Camera.main;
            if (eyes == null)
            {
                return;
            }

            Vector3 seen = eyes.WorldToScreenPoint(goal + Vector3.up * 2.6f);
            Vector2 at = MenuStyle.FromScreen(seen);
            if (seen.z < 0f)
            {
                at = new Vector2(at.x < MenuStyle.Width * 0.5f ? MenuStyle.Width : 0f, MenuStyle.Height * 0.5f); // behind him: turn this way
            }

            at.x = Mathf.Clamp(at.x, 90f, MenuStyle.Width - 90f);
            at.y = Mathf.Clamp(at.y, 110f, MenuStyle.Height - 140f);
            float far = Flat(goal - Player.transform.position).magnitude;
            MenuStyle.Word(new Rect(at.x - 100f, at.y - 34f, 200f, 32f), "◆", _line, MenuStyle.Gold);
            MenuStyle.Word(new Rect(at.x - 100f, at.y - 6f, 200f, 32f), $"{far:0} m", _line, 0.85f);
        }
    }
}
