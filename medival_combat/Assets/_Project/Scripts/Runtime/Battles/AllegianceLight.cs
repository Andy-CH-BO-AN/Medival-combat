using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// The edges of everybody near glow: blue on your side, orange on theirs. Not on the dead, nor on the
    /// player, and not at all in the hardcore mode (<see cref="BattleSettings.Hardcore"/>), where one has
    /// to look at who it is. It is a second material on the body, worn only while he is near enough to show it.
    /// </summary>
    public sealed class AllegianceLight : MonoBehaviour
    {
        public static readonly Color Friend = new Color(0.24f, 0.61f, 1f), Enemy = new Color(1f, 0.32f, 0.04f);
        /// <summary>From here on it cannot be seen (m); the shader fades it out before.</summary>
        public const float Reach = 30f;

        private static readonly int s_color = Shader.PropertyToID("_Color");

        private sealed class Man
        {
            public MeleeCombatant Self;
            public SkinnedMeshRenderer[] Body;
            public Material Light;
            public bool Lit;
        }

        private readonly List<Man> _men = new List<Man>();
        private readonly List<Material> _worn = new List<Material>();
        private Material _friend, _enemy;

        /// <summary>This man glows now.</summary>
        public bool IsLit(MeleeCombatant man) => _men.Exists(m => m.Self == man && m.Lit);

        /// <summary>Whoever is to glow in this light comes later (<see cref="Add"/>).</summary>
        public AllegianceLight Take(Material light)
        {
            _friend = new Material(light);
            _enemy = new Material(light);
            _friend.SetColor(s_color, Friend);
            _enemy.SetColor(s_color, Enemy);
            return this;
        }

        public void Watch(BattleMatch match, Material light)
        {
            Take(light);
            foreach (bool mine in new[] { true, false })
            {
                foreach (MeleeCombatant man in match.Men(mine))
                {
                    if (man != match.Player)
                    {
                        Add(man, mine);
                    }
                }
            }

            foreach (MeleeCombatant one in match.Civilians)
            {
                Add(one, match.GuardsCivilians);
            }
        }

        public void Add(MeleeCombatant man, bool friend) =>
            _men.Add(new Man { Self = man, Body = man.GetComponentsInChildren<SkinnedMeshRenderer>(true), Light = friend ? _friend : _enemy });

        private void OnDestroy()
        {
            Destroy(_friend);
            Destroy(_enemy);
        }

        private void LateUpdate()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Marks);
            Camera view = Camera.main;
            if (view == null)
            {
                return;
            }

            Vector3 eye = view.transform.position;
            bool on = !BattleSettings.Hardcore;
            if (Time.frameCount % 300 == 0)
            {
                _men.RemoveAll(m => m.Self == null); // cleared away
            }

            foreach (Man man in _men)
            {
                if (man.Self == null)
                {
                    continue;
                }

                bool lit = on && !man.Self.IsDead && (man.Self.transform.position - eye).sqrMagnitude < (Reach + 2f) * (Reach + 2f);
                if (lit != man.Lit)
                {
                    man.Lit = lit;
                    Wear(man);
                }
            }
        }

        private void Wear(Man man)
        {
            foreach (SkinnedMeshRenderer part in man.Body)
            {
                if (part == null)
                {
                    continue;
                }

                part.GetSharedMaterials(_worn);
                _worn.Remove(man.Light);
                if (man.Lit)
                {
                    _worn.Add(man.Light); // one more than the mesh has parts: drawn over its last, and a soldier is all one
                }

                part.SetSharedMaterials(_worn);
            }
        }
    }
}
