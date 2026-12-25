using System;
using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// Shows a new player that there is work to be had: a man comes running out of the gate to the medieval town
    /// and says that its captain looks for fighters. That happens once; from then on he stands beside the gate.
    /// Either way E goes with him.
    /// </summary>
    public sealed class Messenger : MonoBehaviour
    {
        /// <summary>First the player looks round for this long (s).</summary>
        private const float After = 8f;
        private const float Near = 2.6f, SaySeconds = 14f, StuckSeconds = 1.5f, LongestRun = 25f;
        private const string Look = CareerData.FirstSoldier;

        private Gate _gate;
        private GameObject _prefab;
        private SoldierRoster _soldiers;
        private WeaponCatalog _weapons;
        private Func<MeleeCombatant> _player;
        private Action _follow;
        private float _due;
        private Man _man;
        private FirstPersonMotor _motor;
        private bool _running;
        private float _ranSince, _movedAt, _saidAt = float.NegativeInfinity;
        private Vector3 _was;
        private GUIStyle _words;

        /// <param name="player">Whom he runs to: the player is put into another body now and then.</param>
        /// <param name="follow">Going with him.</param>
        public void Await(Gate gate, GameObject fighterPrefab, SoldierRoster soldiers, WeaponCatalog weapons, Func<MeleeCombatant> player, Action follow)
        {
            _gate = gate;
            _prefab = fighterPrefab;
            _soldiers = soldiers;
            _weapons = weapons;
            _player = player;
            _follow = follow;
            _due = Time.time + After;
        }

        private void Update()
        {
            if (_man == null)
            {
                if (_gate != null && Time.time >= _due)
                {
                    Come();
                }

                return;
            }

            if (_running)
            {
                Run();
            }
        }

        private void Come()
        {
            Transform gate = _gate.transform; // +Z into the arena
            bool known = PlayerCareer.Current.WasCalled;
            Vector3 at = gate.position + gate.forward * 1.6f + gate.right * (known ? 2.6f : 0f);
            MeleeCombatant fighter = FighterPick.Dress(_prefab, _soldiers.Prefabs, _soldiers.Find(Look), "Messenger", transform, at, gate.rotation);
            _weapons.Arm(fighter, Mathf.Max(0, _weapons.Find("W_Fists")), 0);
            StartCoroutine(Challenger.LetEverythingThrough(fighter));
            _motor = fighter.GetComponent<FirstPersonMotor>();
            _man = fighter.gameObject.AddComponent<Man>();
            _man.Follow = _follow;
            _running = !known;
            _ranSince = _movedAt = Time.time;
            _was = at;
        }

        /// <summary>To the player, or as near as he gets.</summary>
        private void Run()
        {
            MeleeCombatant player = _player();
            if (player == null)
            {
                return;
            }

            Vector3 to = Vector3.ProjectOnPlane(player.transform.position - _motor.transform.position, Vector3.up);
            _motor.AddLook(new Vector2(Mathf.Clamp(Mathf.DeltaAngle(_motor.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), -540f * Time.deltaTime, 540f * Time.deltaTime), 0f));
            if ((_motor.transform.position - _was).sqrMagnitude > 0.09f)
            {
                _was = _motor.transform.position;
                _movedAt = Time.time;
            }

            bool there = to.magnitude < Near;
            if (there || Time.time > _movedAt + StuckSeconds || Time.time > _ranSince + LongestRun)
            {
                _motor.SetMoveInput(Vector2.zero, false);
                _running = false;
                _saidAt = Time.time;
                PlayerCareer.Current.WasCalled = true;
                return;
            }

            _motor.SetMoveInput(Vector2.up, true);
        }

        private void OnGUI()
        {
            if (Time.time > _saidAt + SaySeconds || GamePause.IsPaused || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            _words ??= new GUIStyle(MenuStyle.Row) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            float y = MenuStyle.Height - 190f;
            MenuStyle.Fill(new Rect(MenuStyle.Width * 0.5f - 520f, y - 12f, 1040f, 104f), new Color(0f, 0f, 0f, 0.5f));
            MenuStyle.Word(new Rect(0f, y, MenuStyle.Width, 38f), "傳令兵：小鎮的守衛隊長在找能打的人，有錢拿！", _words);
            MenuStyle.Word(new Rect(0f, y + 40f, MenuStyle.Width, 38f), "看著他按 E 就跟他去。之後走進中古城鎮的城門也能去", _words, 0.75f);
        }

        private sealed class Man : Spot
        {
            public Action Follow;

            public override Vector3 Point => transform.position + Vector3.up * 1.4f;
            public override float Size => 0.4f;
            public override float Reach => 8f;
            public override float NameHeight => 0.7f;
            public override bool NeedsSight => true;
            public override string Title => "傳令兵";
            public override string Trait => "小鎮守衛隊長在找能打的人，用你自己的裝備賺錢";
            public override string MineVerb => "跟他去";
            public override void UseMine() => Follow();
        }
    }
}
