using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
using MedievalCombat.Sieges;
using UnityEngine;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The rope on the drum in the chamber over a gate. The player may cut it, once: the grating comes down and holds
    /// them up until enough of them have been at it for long enough to lift it.
    /// </summary>
    public sealed class GateRope : Spot
    {
        /// <summary>It holds for so long (s), and until some of them are this near (m).</summary>
        public const float Holds = 30f;
        private const float Near = 16f, HeavesEvery = 4.5f;
        private const int Enough = 3;

        private FallingGate _gate;
        private Horde _horde;
        private MeleeCombatant _player;
        private float _shutAt = float.PositiveInfinity, _nextHeave;
        private bool _lifted;

        public FallingGate Gate => _gate;
        public int Number { get; private set; }

        public static void HangAll(Transform parent, Horde horde, MeleeCombatant player, PropMaterials materials)
        {
            for (int gate = 0; gate < RomanCityLayout.MainStreets.Length; gate++)
            {
                var rope = new GameObject("Gate Rope " + gate).AddComponent<GateRope>();
                rope.transform.SetParent(parent, false);
                rope.transform.position = Colosseum.WindlassOf(gate);
                (rope.Number, rope._horde, rope._player) = (gate, horde, player);
                rope._gate = FallingGate.Hang(gate, parent, materials.Wood, materials.Iron);
            }
        }

        public override float Size => 0.5f;
        public override float Reach => 3f;
        public override string Title => _gate.IsCut ? "斷掉的繩子" : "閘門的繩子";
        public override string MineVerb => _gate.IsCut ? null : "砍斷，放下閘門";

        public override void UseMine()
        {
            if (!_gate.IsCut)
            {
                _gate.Cut(_player);
                SiegeSounds.Play(SoundId.HitWood, Point, 0.8f, 1.2f);
            }
        }

        private void Update()
        {
            if (!_gate.IsCut || _lifted)
            {
                return;
            }

            if (float.IsPositiveInfinity(_shutAt))
            {
                if (_gate.IsShut)
                {
                    _shutAt = Time.time;
                    _nextHeave = Time.time + HeavesEvery;
                    SiegeSounds.Play(SoundId.WoodCrash, _gate.Place, 1f, 0.7f, matters: true);
                    SiegeSounds.Play(SoundId.HitMetal, _gate.Place, 1f, 0.5f, matters: true);
                }

                return;
            }

            if (Time.time < _nextHeave)
            {
                return;
            }

            bool tries = _horde.Near(_gate.Place, Near) >= Enough;
            _nextHeave = Time.time + (tries ? HeavesEvery : 1f);
            if (!tries)
            {
                return;
            }

            _lifted = Time.time > _shutAt + Holds;
            SiegeSounds.Play(_lifted ? SoundId.CartCreak : SoundId.HitWood, _gate.Place + Vector3.up, _lifted ? 1f : 0.7f, _lifted ? 0.7f : 0.6f, matters: _lifted);
            if (_lifted)
            {
                _gate.Raise();
            }
        }
    }
}
