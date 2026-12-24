using System;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// The gong that starts the fight. Any blow or arrow of anybody's that meets its disc counts, and
    /// so does E. Struck, it swings on its rope. F is for a battle of squads here instead.
    /// </summary>
    public sealed class Gong : Spot
    {
        public const float DiscRadius = 0.55f;
        private const float DiscHeight = 1.32f, BeamHeight = 2.12f;
        /// <summary>How far from the middle a blow still counts (m): a little over the rim.</summary>
        private const float StrikeRadius = DiscRadius + 0.15f;

        private Transform _swing;
        private float _angle;
        private float _speed;

        /// <summary>What a strike leads to, for the words beside it.</summary>
        public Func<string> Says { get; set; }
        /// <summary>What F leads to: the battle of squads in this arena.</summary>
        public Action Battle { get; set; }

        /// <summary>Struck by this fighter's weapon or arrow; null when it was only touched (E).</summary>
        public event Action<MeleeCombatant> Struck;

        public override Vector3 Point => transform.TransformPoint(new Vector3(0f, DiscHeight, 0f));
        public override float Size => DiscRadius;
        public override float Reach => 4.5f;
        public override float NameHeight => 1.05f;
        public override string Title => "開打";
        public override string Trait => Says != null ? Says() : null;
        public override string MineVerb => "敲鑼";
        public override string TheirVerb => "小隊對戰";

        public override void UseMine() => Ring(null);

        public override void UseTheirs() => Battle?.Invoke();

        public void Build(PropMaterials materials)
        {
            var wood = new MeshBuilder();
            foreach (float side in new[] { -0.86f, 0.86f })
            {
                wood.Box(new Vector3(side, BeamHeight * 0.5f, 0f), new Vector3(0.12f, BeamHeight, 0.12f));
                wood.Box(new Vector3(side, 0.06f, 0f), new Vector3(0.16f, 0.12f, 0.8f));
            }

            wood.Box(new Vector3(0f, BeamHeight, 0f), new Vector3(2.1f, 0.14f, 0.14f));
            GameObject frame = Props.Piece(transform, "Frame", wood, materials.Wood);
            foreach (float side in new[] { -0.86f, 0.86f })
            {
                Props.Solid(frame, new Vector3(side, BeamHeight * 0.5f, 0f), new Vector3(0.14f, BeamHeight, 0.14f), SurfaceKind.Wood);
            }

            // The disc hangs from the beam and swings about it.
            _swing = new GameObject("Swing").transform;
            _swing.SetParent(transform, false);
            _swing.localPosition = new Vector3(0f, BeamHeight, 0f);
            float down = DiscHeight - BeamHeight;
            var bronze = new MeshBuilder();
            bronze.Cylinder(new Vector3(0f, down, -0.02f), Vector3.forward, DiscRadius, DiscRadius, 0.04f, 40);
            foreach (float face in new[] { -1f, 1f })
            {
                bronze.Cylinder(new Vector3(0f, down, face * 0.02f), Vector3.forward * face, 0.17f, 0.1f, 0.05f, 24);
            }

            GameObject disc = Props.Piece(_swing, "Disc", bronze, materials.Bronze);
            Props.Solid(disc, new Vector3(0f, down, 0f), new Vector3(DiscRadius * 1.8f, DiscRadius * 1.8f, 0.1f), SurfaceKind.Metal);
            var rope = new MeshBuilder();
            foreach (float side in new[] { -0.3f, 0.3f })
            {
                rope.Cylinder(new Vector3(side, down + 0.42f, 0f), Vector3.up, 0.014f, 0.014f, -down - 0.42f, 6, caps: false);
            }

            Props.Piece(_swing, "Rope", rope, materials.Cloth);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            MeleeCombatant.AnyContact += OnContact;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            MeleeCombatant.AnyContact -= OnContact;
        }

        private void OnContact(CombatContact contact)
        {
            if (contact.Type == ContactType.Environment && contact.Attacker != null
                && (contact.Point - Point).sqrMagnitude < StrikeRadius * StrikeRadius)
            {
                Ring(contact.Attacker);
            }
        }

        private void Ring(MeleeCombatant by)
        {
            _speed = 220f;
            Struck?.Invoke(by);
        }

        private void Update()
        {
            if (_swing == null)
            {
                return;
            }

            // A pendulum that dies away.
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _speed += (-90f * _angle - 1.6f * _speed) * dt;
            _angle += _speed * dt;
            _swing.localRotation = Quaternion.Euler(_angle, 0f, 0f);
        }
    }
}
