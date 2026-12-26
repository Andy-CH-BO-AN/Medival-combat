using System;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Jobs;
using MedievalCombat.Lobby;
using MedievalCombat.Sieges;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// Linen, water and a stool behind a post: whoever holds E there for a few seconds, and is not struck meanwhile, has
    /// his wounds bound and gets half of his life back. There is linen for one.
    /// </summary>
    public sealed class BandagePlace : Spot
    {
        /// <summary>How long it takes (s), and the part of his whole life that he gets back.</summary>
        public const float Seconds = 3f, Mends = 0.5f;
        private const float RustlesEvery = 0.7f;

        private MeleeCombatant _player;
        private HitReactions _reactions;
        private PlayerInputReader _reader;
        private PlayerCombatInput _combat;
        private GameObject _linen;
        private float _since = float.PositiveInfinity, _lifeThen, _nextRustle;

        /// <summary>He keeps the key down.</summary>
        public Func<bool> IsHeld { get; set; }
        private bool IsBinding => !float.IsPositiveInfinity(_since);

        /// <summary>One behind each post, where there is room; before the ground is worked out, so that everybody walks round it.</summary>
        public static void BuildAll(Transform parent, MeleeCombatant player, PropMaterials materials)
        {
            foreach (Post post in Posts.All)
            {
                Vector3 right = Vector3.Cross(Vector3.up, post.Facing);
                Quaternion turn = Quaternion.LookRotation(post.Facing);
                Vector3 at;
                if (post.Id == "wall")
                {
                    at = post.Place - post.Facing * 0.95f + right * 1.5f; // along the town's side of the walk, which is narrow
                }
                else
                {
                    Vector3 wanted = post.IsGate ? post.Place - post.Facing * 5f + right * 4.2f : post.Place - post.Facing * 2.5f + right * 2.6f;
                    if (!FreeSpot.Find(wanted, turn, new Vector3(0.65f, 0.5f, 0.35f), out at))
                    {
                        Debug.LogWarning($"[BandagePlace] no room for it at {post.Id}");
                        continue;
                    }
                }

                var place = new GameObject("Bandages " + post.Id).AddComponent<BandagePlace>();
                place.transform.SetParent(parent, false);
                place.transform.SetPositionAndRotation(at, turn);
                place.Take(player);
                place.Lay(materials);
            }
        }

        private void Take(MeleeCombatant player)
        {
            (_player, _reader, _combat) = (player, player.GetComponent<PlayerInputReader>(), player.GetComponent<PlayerCombatInput>());
            _reactions = player.GetComponent<HitReactions>();
            InputAction interact = InputSystem.actions != null ? InputSystem.actions.FindActionMap("Player", throwIfNotFound: false)?.FindAction("Interact") : null;
            IsHeld = () => interact != null && interact.IsPressed();
        }

        private void Lay(PropMaterials materials)
        {
            // A low bench with a bowl and a jar on it, and rags that have been used beside it.
            var wood = new MeshBuilder { Vary = new System.Random(13), Tint = new Color(0.52f, 0.42f, 0.31f) };
            wood.Box(new Vector3(0f, 0.43f, 0f), new Vector3(1.05f, 0.06f, 0.34f));
            foreach (float x in new[] { -0.43f, 0.43f })
            {
                wood.Box(new Vector3(x, 0.2f, 0f), new Vector3(0.07f, 0.4f, 0.28f));
            }

            GameObject bench = Props.Piece(transform, "Bench", wood, materials.Wood);
            Props.Solid(bench, new Vector3(0f, 0.24f, 0f), new Vector3(1.05f, 0.48f, 0.34f), SurfaceKind.Wood);
            var bronze = new MeshBuilder { Vary = new System.Random(26) };
            bronze.Cylinder(new Vector3(0.3f, 0.46f, 0f), Vector3.up, 0.08f, 0.14f, 0.08f, 12);
            Props.Piece(transform, "Bowl", bronze, materials.Bronze);
            var jar = new MeshBuilder { Vary = new System.Random(39), Tint = new Color(0.62f, 0.40f, 0.28f) };
            jar.Cylinder(new Vector3(0.44f, 0f, 0.26f), Vector3.up, 0.09f, 0.15f, 0.26f, 12);
            jar.Cylinder(new Vector3(0.44f, 0.26f, 0.26f), Vector3.up, 0.15f, 0.06f, 0.14f, 12);
            Props.Piece(transform, "Jar", jar, materials.Stone);

            var used = new MeshBuilder { Vary = new System.Random(52), Tint = new Color(0.45f, 0.17f, 0.13f) };
            foreach ((float x, float z, float turn) in new[] { (-0.62f, 0.12f, 20f), (-0.5f, 0.3f, 75f), (-0.15f, 0.34f, 130f) })
            {
                used.Box(new Vector3(x, 0.02f, z), new Vector3(0.26f, 0.035f, 0.09f), Quaternion.Euler(0f, turn, 0f));
            }

            Props.Piece(transform, "Rags", used, materials.Cloth);
            var linen = new MeshBuilder { Vary = new System.Random(65), Tint = new Color(0.86f, 0.82f, 0.72f) };
            foreach ((float x, float y, float z) in new[] { (-0.34f, 0.51f, -0.06f), (-0.2f, 0.51f, 0.05f), (-0.27f, 0.6f, 0f) })
            {
                linen.Cylinder(new Vector3(x, y, z - 0.09f), Vector3.forward, 0.055f, 0.055f, 0.18f, 10);
            }

            linen.Box(new Vector3(0.02f, 0.475f, 0f), new Vector3(0.24f, 0.03f, 0.22f), Quaternion.Euler(0f, 12f, 0f));
            _linen = Props.Piece(transform, "Linen", linen, materials.Cloth);
        }

        public override Vector3 Point => transform.position + Vector3.up * 0.55f;
        public override float Size => 0.4f;
        public override float Reach => 2.6f;
        public override string Title => "繃帶";
        private bool IsDown => _reactions != null && _reactions.IsDown;
        private bool Helps => _player != null && !_player.IsDead && !IsDown && _player.Ride == null && _player.Health.Current < _player.Health.Max;
        public override string MineVerb => Helps ? "按住，包紮傷口" : null;

        public override void UseMine()
        {
            if (Helps && !IsBinding)
            {
                (_since, _lifeThen, _nextRustle) = (Time.time, _player.Health.Current, 0f);
                Busy(true);
            }
        }

        private void Update()
        {
            if (!IsBinding)
            {
                return;
            }

            if (_player == null || _player.IsDead || !IsHeld() || _player.Health.Current < _lifeThen || IsDown || GamePause.IsPaused || IsOver
                || (_player.transform.position - transform.position).sqrMagnitude > Reach * Reach)
            {
                Stop();
                return;
            }

            if (Time.time >= _nextRustle)
            {
                _nextRustle = Time.time + RustlesEvery;
                SiegeSounds.Play(SoundId.HitStraw, Point, 0.22f, 1.35f);
            }

            if (Time.time - _since >= Seconds)
            {
                _player.Health.Mend(_player.Health.Max * Mends);
                Stop();
                _linen.SetActive(false);
                enabled = false; // no longer looked at
            }
        }

        private static bool IsOver => Invasion.Active != null && Invasion.Active.Current == Invasion.State.Over;

        private void Stop()
        {
            _since = float.PositiveInfinity;
            if (_player != null && !_player.IsDead && !IsDown && !IsOver)
            {
                Busy(false); // otherwise he is held, and let go, by whatever ended it
            }
        }

        /// <summary>He has no hand free, and stands still.</summary>
        private void Busy(bool busy)
        {
            _reader.Suppressed = busy;
            _combat.Suppressed = busy;
        }
    }
}
