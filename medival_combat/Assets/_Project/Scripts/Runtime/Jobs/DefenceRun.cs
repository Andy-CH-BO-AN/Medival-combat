using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Raids;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A raid as a job: the <see cref="TownRaids"/> of the town with all its guards, a number of raiders of its own, and
    /// an end. Whoever gave the job fights along and can fall. A player who falls watches the others.
    /// </summary>
    public sealed class DefenceRun : MonoBehaviour
    {
        private const float WatchAfter = 2.5f, TellSeconds = 12f;

        private MeleeCombatant _player;
        private TownRaids _raids;
        private RaidSettings _settings;
        private Spectator _spectator;
        private SettlementScreen _screen;
        private float _fellAt = float.PositiveInfinity, _rangAt = float.PositiveInfinity;
        private bool _ready, _gathered;
        /// <summary>Whom he has brought along himself.</summary>
        private System.Collections.Generic.IReadOnlyList<MeleeCombatant> _hired = System.Array.Empty<MeleeCombatant>();
        private GUIStyle _line;

        private IEnumerator Start()
        {
            _player = FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            if (_player.TryGetComponent(out PlayerVitals vitals))
            {
                vitals.AutoRespawn = false;
            }

            _player.Health.Died += OnPlayerDied;
            _screen = gameObject.AddComponent<SettlementScreen>();
            _spectator = gameObject.AddComponent<Spectator>();
            _raids = FindAnyObjectByType<TownRaids>();
            Job job = Duty.Job;
            _settings = Instantiate(_raids.Settings);
            _raids.Settings = _settings;
            _raids.Through = job.Gates;
            _raids.Decided += OnDecided;
            gameObject.AddComponent<Tally>().Keep(Duty.Score, _player, man => man.Side == Sides.Raiders).With(() => _gathered ? _raids.Defenders.Concat(_hired) : null);

            for (int i = 0; i < 3; i++)
            {
                yield return null; // the town is built, and its people are out
            }

            foreach (Giver.Person person in TownBook.People)
            {
                if (person.Scene == gameObject.scene.name)
                {
                    Giver.Build(person, _raids.transform, Stock.Found, null);
                }
            }

            yield return null;
            _settings.raidersPerGuard = (float)job.Raiders / Mathf.Max(1, CountGuards());
            _raids.RaidNow();
            _ready = true;
            while (_raids.Current != TownRaids.State.Raided || _raids.Host == null)
            {
                yield return null;
            }

            Company hired = Company.Muster(_raids.Host, NavGround.Current, _player, false, _player.transform.forward, new System.Collections.Generic.List<Vector3> { _player.transform.position }, _raids.Host.GetComponent<Fallen>(),
                new System.Random(), () => _spectator.enabled || _screen.Settlement != null);
            if (hired != null)
            {
                _hired = hired.Men;
            }

            _gathered = true;
        }

        private void OnDestroy()
        {
            if (_raids != null)
            {
                _raids.Decided -= OnDecided;
            }

            Destroy(_settings);
        }

        /// <summary>All who will take up arms when the bell rings, those who give the jobs among them.</summary>
        private int CountGuards()
        {
            int guards = 0;
            foreach (TownVillagerBrain one in _raids.GetComponentsInChildren<TownVillagerBrain>())
            {
                guards += one.IsArmed ? 1 : 0;
            }

            return guards;
        }

        private void OnPlayerDied(Health health, HitInfo hit) => _fellAt = Time.time;

        private void Update()
        {
            if (!_ready || _screen.Settlement != null)
            {
                return;
            }

            bool raided = _raids.Current != TownRaids.State.Quiet;
            if (raided && float.IsPositiveInfinity(_rangAt))
            {
                _rangAt = Time.time;
            }

            if (!_player.IsDead)
            {
                return;
            }

            if (!raided || _raids.GuardsStanding == 0)
            {
                OnDecided(false); // nobody is left who could still hold the town
            }
            else if (!_spectator.enabled && Time.time >= _fellAt + WatchAfter)
            {
                _spectator.Watch(() => _raids.Defenders, _player.transform.position, () => _screen.IsShown);
            }
        }

        private void OnDecided(bool held)
        {
            if (_screen.Settlement != null)
            {
                return;
            }

            bool alive = !_player.IsDead;
            _screen.Show(Settlement.Of(held, alive,
                !held ? "小鎮淪陷" : alive ? "拯救小鎮的英雄" : "小鎮守住了",
                !held ? "守衛都倒下了，強盜在搶剩下的東西" : alive ? $"強盜跑了，還有 {_raids.GuardsStanding} 個守衛站著" : "你倒下了，但守衛把他們趕了出去"));
        }

        private void OnGUI()
        {
            if (!_ready || _screen.Settlement != null || GamePause.IsPaused || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            _line ??= new GUIStyle(MenuStyle.Row) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
            string say = float.IsPositiveInfinity(_rangAt) ? "強盜就要來了"
                : Time.time < _rangAt + TellSeconds || _raids.Raiders == 0 ? "鐘響了，守住城門！"
                : $"強盜 {_raids.RaidersStanding} / {_raids.Raiders}　　守衛 {_raids.GuardsStanding} / {_raids.Guards}";
            MenuStyle.Word(new Rect(0f, 40f, MenuStyle.Width, 36f), say, _line, 0.85f);
            if (_spectator.enabled)
            {
                MenuStyle.Word(new Rect(0f, MenuStyle.Height - 80f, MenuStyle.Width, 36f), "你倒下了，正在看守衛作戰　　A、D 換人", _line, 0.7f);
            }
        }
    }
}
