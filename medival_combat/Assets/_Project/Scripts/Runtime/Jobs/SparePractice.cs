using System;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>What he learns from a fight in a town that nobody pays him for: half of what he would on a job. It is kept as soon as it is quiet.</summary>
    public sealed class SparePractice : MonoBehaviour
    {
        private const float Share = 0.5f, QuietFor = 4f, TellSeconds = 5f;

        private readonly Score _score = new Score();
        private Func<MeleeCombatant> _who;
        private Func<bool> _strolls;
        private bool _strolled, _wantsSkills;
        private Tally _tally;
        private MeleeCombatant _player;
        private float _seen, _changedAt, _toldAt = float.NegativeInfinity;
        private string _learnt;
        private GUIStyle _line;

        /// <param name="player">He may be another man after he has changed his body.</param>
        /// <param name="strolls">He is out in the streets, where what he has learnt always counts.</param>
        public void Keep(Func<MeleeCombatant> player, Func<bool> strolls)
        {
            (_who, _strolls) = (player, strolls);
            _tally = gameObject.AddComponent<Tally>();
            Follow();
        }

        private void Follow()
        {
            MeleeCombatant now = _who();
            bool isNew = now != _player;
            if (isNew)
            {
                _player = now;
                _tally.Keep(_score, now, Counts);
            }

            bool strolls = _strolls(), wants = DuelSettings.UseSkills;
            if ((isNew || strolls != _strolled || wants != _wantsSkills) && now != null)
            {
                (_strolled, _wantsSkills) = (strolls, wants);
                PlayerKit.Train(now, strolls);
            }
        }

        /// <summary>Bandits, in their camp or on a raid, and the people of a town, who all come at him.</summary>
        private static bool Counts(MeleeCombatant man) => man.Side == Sides.Raiders || man.TryGetComponent(out TownVillagerBrain _);

        private float Gathered()
        {
            float all = 0f;
            foreach (float points in _score.Practice)
            {
                all += points;
            }

            return all;
        }

        private void Update()
        {
            Follow();
            float now = Gathered();
            if (now > _seen)
            {
                (_seen, _changedAt) = (now, Time.time);
            }
            else if (now > 0f && Time.time > _changedAt + QuietFor)
            {
                Learn();
            }
        }

        /// <summary>He may leave the scene in the middle of it.</summary>
        private void OnDisable() => Learn();

        private void Learn()
        {
            if (Gathered() <= 0f)
            {
                return;
            }

            for (int i = 0; i < _score.Practice.Length; i++)
            {
                _score.Practice[i] *= Share;
            }

            string learnt = Settlement.Learn(0, null, _score.Practice);
            Array.Clear(_score.Practice, 0, _score.Practice.Length);
            _seen = 0f;
            if (learnt != null && _player != null)
            {
                (_learnt, _toldAt) = (learnt, Time.time);
                PlayerKit.Train(_player, _strolled);
            }
        }

        private void OnGUI()
        {
            if (_learnt == null || Time.time > _toldAt + TellSeconds || GamePause.IsPaused || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            _line ??= new GUIStyle(MenuStyle.Row) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
            MenuStyle.Word(new Rect(0f, 40f, MenuStyle.Width, 36f), _learnt, _line, MenuStyle.Gold);
        }
    }
}
