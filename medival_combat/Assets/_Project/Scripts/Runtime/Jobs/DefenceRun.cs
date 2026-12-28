using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Raids;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A raid as a job: the <see cref="TownRaids"/> of the town with fewer guards, a number of raiders to fit, and
    /// an end. Whoever gave the job fights along and can fall. A player who falls watches the others.
    /// </summary>
    public sealed class DefenceRun : MonoBehaviour
    {
        private const float WatchAfter = 2.5f, TellSeconds = 12f;
        /// <summary>Of the guards who stay, this many at most stand on the towers.</summary>
        private const int Archers = 2;

        private MeleeCombatant _player;
        private TownRaids _raids;
        private RaidSettings _settings;
        private Spectator _spectator;
        private SettlementScreen _screen;
        private float _fellAt = float.PositiveInfinity, _rangAt = float.PositiveInfinity;
        private bool _ready;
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
            _settings.raidersPerGuard = (float)job.Raiders / job.Guards;
            _raids.Settings = _settings;
            _raids.Through = job.Gates;
            _raids.Decided += OnDecided;
            gameObject.AddComponent<Tally>().Keep(Duty.Score, _player, man => man.Side == Sides.Raiders);

            for (int i = 0; i < 3; i++)
            {
                yield return null; // the town is built, and its people are out
            }

            var givers = new List<MeleeCombatant>();
            foreach (Giver.Person person in TownBook.People)
            {
                if (person.Scene == gameObject.scene.name)
                {
                    givers.Add(Giver.Build(person, _raids.transform, Stock.Found, null).GetComponent<MeleeCombatant>());
                }
            }

            SendAway(givers, job.Guards);
            yield return null;
            _raids.RaidNow();
            _ready = true;
        }

        private void OnDestroy()
        {
            if (_raids != null)
            {
                _raids.Decided -= OnDecided;
            }

            Destroy(_settings);
        }

        /// <summary>Most guards are out of town today. Those who stay are the ones nearest to its middle.</summary>
        private void SendAway(List<MeleeCombatant> givers, int stay)
        {
            var guards = new List<MeleeCombatant>();
            foreach (TownVillagerBrain one in _raids.GetComponentsInChildren<TownVillagerBrain>())
            {
                var man = one.GetComponent<MeleeCombatant>();
                if (one.IsArmed && !givers.Contains(man))
                {
                    guards.Add(man);
                }
            }

            guards.Sort((a, b) => a.transform.position.sqrMagnitude.CompareTo(b.transform.position.sqrMagnitude));
            int left = stay - givers.Count, archers = Archers;
            foreach (MeleeCombatant man in guards)
            {
                if (left > 0 && (!man.IsArcher || archers-- > 0))
                {
                    left--;
                }
                else
                {
                    FighterPick.Remove(man);
                }
            }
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
