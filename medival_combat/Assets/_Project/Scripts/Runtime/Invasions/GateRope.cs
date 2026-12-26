using System.Collections.Generic;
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
        private CityDoors _doors;
        private Horde _horde;
        private MeleeCombatant _player;
        private GameObject _whole, _ends;
        private float _shutAt = float.PositiveInfinity, _nextHeave;
        private bool _lifted;

        public FallingGate Gate => _gate;
        public int Number { get; private set; }

        /// <returns>The gratings, one for each gate that is attacked. The other gates are shut for good.</returns>
        /// <param name="doors">The doors of each of these gates, before its grating.</param>
        public static List<FallingGate> HangAll(Transform parent, Horde horde, MeleeCombatant player, PropMaterials materials, IReadOnlyList<CityDoors> doors)
        {
            var gratings = new List<FallingGate>();
            for (int gate = 0; gate < InvasionRoads.Gates; gate++)
            {
                var rope = new GameObject("Gate Rope " + gate).AddComponent<GateRope>();
                rope.transform.SetParent(parent, false);
                rope.transform.SetPositionAndRotation(Colosseum.WindlassOf(gate), Quaternion.LookRotation(ColosseumLayout.Normal(RomanCityLayout.MainStreets[gate].Theta)));
                (rope._whole, rope._ends) = (rope.Ropes("Ropes", materials.Wood, Colosseum.DrumHigh), rope.Ropes("Cut ends", materials.Wood, 0.32f));
                rope._ends.SetActive(false);
                (rope.Number, rope._horde, rope._player) = (gate, horde, player);
                rope._doors = doors[gate];
                rope._gate = FallingGate.Hang(gate, parent, materials.Wood, materials.Iron);
                gratings.Add(rope._gate);
            }

            return gratings;
        }

        /// <summary>From the drum so far down (m).</summary>
        private GameObject Ropes(string name, Material material, float down)
        {
            var ropes = new MeshBuilder { Vary = new System.Random(13), Tint = new Color(0.62f, 0.52f, 0.36f) };
            foreach (float x in Colosseum.RopesAt)
            {
                ropes.Cylinder(new Vector3(x, -down, Colosseum.RopesBefore), Vector3.up, 0.03f, 0.03f, down, 5);
            }

            return Props.Piece(transform, name, ropes, material);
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
                _whole.SetActive(false);
                _ends.SetActive(true);
                SiegeSounds.Play(SoundId.HitWood, Point, 0.8f, 1.2f);
            }
        }

        /// <summary>How many of them are before the gate, on the ground: whoever is in the city already does not lift it.</summary>
        private int Outside()
        {
            int outside = 0;
            foreach (MeleeCombatant man in _horde.Men)
            {
                if (man != null && !man.IsDead)
                {
                    Vector3 off = man.transform.position - _gate.Place;
                    outside += off.sqrMagnitude < Near * Near && Vector3.Dot(off, transform.forward) > 0f && off.y < 2.5f ? 1 : 0;
                }
            }

            return outside;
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

            if (!_doors.IsOpen)
            {
                _shutAt = Time.time; // nobody gets at it yet
            }

            if (Time.time < _nextHeave)
            {
                return;
            }

            bool tries = _doors.IsOpen && Outside() >= Enough;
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
