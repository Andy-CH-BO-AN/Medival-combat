using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// The edges of everybody near glow faintly: blue on your side, orange on theirs. Who is who is asked anew all the time
    /// (<see cref="Sides"/>), so whoever changes sides changes colour. Not on the dead, nor on the player, nor on
    /// those who take no side or are townspeople about their own business; and not at all in the hardcore mode
    /// (<see cref="BattleSettings.Hardcore"/>), where one has to look at who it is. It is a second material on the
    /// body, worn only while he is near enough to show it; how strong it is, is in that material (M_AllegianceLight).
    /// </summary>
    public sealed class AllegianceLight : MonoBehaviour
    {
        public static readonly Color Friend = new Color(0.24f, 0.61f, 1f), Enemy = new Color(1f, 0.32f, 0.04f);
        /// <summary>From here on it cannot be seen (m); the shader fades it out before.</summary>
        public const float Reach = 30f;
        /// <summary>So often it is looked who has come since, where it is on everybody there is (s).</summary>
        private const float LooksEvery = 0.25f;
        /// <summary>So near it is noticed (m), and so far from the middle of the view (cosine).</summary>
        private const float Noticed = 20f, InView = 0.85f;

        private static readonly int s_color = Shader.PropertyToID("_Color"), s_night = Shader.PropertyToID("_Night");
        private static AllegianceLight s_shown;

        private sealed class Man
        {
            public MeleeCombatant Self;
            /// <summary>He is of a town: while this is on he goes about his day, and fights nobody's fight.</summary>
            public TownVillagerBrain AtHome;
            public SkinnedMeshRenderer[] Body;
            /// <summary>What he wears now; null: nothing.</summary>
            public Material Light;
        }

        private readonly List<Man> _men = new List<Man>();
        private readonly HashSet<MeleeCombatant> _known = new HashSet<MeleeCombatant>();
        private readonly List<Material> _worn = new List<Material>();
        private Material _friend, _enemy;
        private MeleeCombatant _player;
        private bool _everybody, _night;
        private float _nextLook;
        private int _noticed;

        /// <summary>Somebody glows before the player's eyes, near enough to be noticed.</summary>
        public static bool IsSeen => s_shown != null && s_shown._noticed > 0;

        /// <summary>His own do not glow: they run against him.</summary>
        public bool EnemiesOnly { get; set; }

        /// <summary>This man glows now, as one of his or as one of theirs.</summary>
        public bool IsLit(MeleeCombatant man, bool friend) => _men.Exists(m => m.Self == man && m.Light != null && m.Light == (friend ? _friend : _enemy));

        public bool IsLit(MeleeCombatant man) => IsLit(man, true) || IsLit(man, false);

        /// <summary>On everybody there is, also those who come later, as they stand to this player.</summary>
        public static AllegianceLight OnAll(GameObject under, MeleeCombatant player, Material light)
        {
            AllegianceLight all = under.AddComponent<AllegianceLight>().Take(light, player);
            all._everybody = true;
            return all;
        }

        /// <summary>Whoever is to glow in this light comes later (<see cref="Add"/>).</summary>
        public AllegianceLight Take(Material light, MeleeCombatant player)
        {
            _player = player;
            _friend = new Material(light);
            _enemy = new Material(light);
            _friend.SetColor(s_color, Friend);
            _enemy.SetColor(s_color, Enemy);
            return this;
        }

        public void Watch(BattleMatch match, Material light)
        {
            Take(light, match.Player);
            foreach (IReadOnlyList<MeleeCombatant> men in new[] { match.Men(true), match.Men(false), match.Civilians })
            {
                foreach (MeleeCombatant man in men)
                {
                    Add(man);
                }
            }
        }

        public void Add(MeleeCombatant man)
        {
            if (man != _player && _known.Add(man))
            {
                _men.Add(new Man { Self = man, AtHome = man.GetComponent<TownVillagerBrain>(), Body = man.GetComponentsInChildren<SkinnedMeshRenderer>(true) });
            }
        }

        private void OnEnable() => s_shown = this;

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

            if (_everybody && Time.time >= _nextLook)
            {
                _nextLook = Time.time + LooksEvery;
                foreach (MeleeCombatant one in MeleeCombatant.All)
                {
                    Add(one);
                }
            }

            WeatherController weather = WeatherController.Active;
            bool night = weather != null && weather.Current == WeatherKind.Night;
            if (night != _night)
            {
                _night = night; // the same light is glaring in the dark
                _friend.SetFloat(s_night, night ? 1f : 0f);
                _enemy.SetFloat(s_night, night ? 1f : 0f);
            }

            Vector3 eye = view.transform.position;
            bool on = !BattleSettings.Hardcore && _player != null;
            if (Time.frameCount % 300 == 0)
            {
                _men.RemoveAll(m => m.Self == null); // cleared away
                _known.RemoveWhere(m => m == null);
            }

            Vector3 ahead = view.transform.forward;
            _noticed = 0;
            foreach (Man man in _men)
            {
                if (man.Self == null)
                {
                    continue;
                }

                Vector3 to = man.Self.transform.position - eye;
                bool near = on && !man.Self.IsDead && to.sqrMagnitude < (Reach + 2f) * (Reach + 2f);
                Material light = near ? Of(man) : null;
                if (light != man.Light)
                {
                    Wear(man, light);
                }

                _noticed += light != null && to.sqrMagnitude < Noticed * Noticed && Vector3.Dot(to, ahead) > InView * to.magnitude ? 1 : 0;
            }
        }

        private Material Of(Man man) =>
            Sides.AreEnemies(man.Self, _player) ? _enemy
            : !EnemiesOnly && Sides.AreFriends(man.Self, _player) && (man.AtHome == null || !man.AtHome.enabled) ? _friend
            : null;

        private void Wear(Man man, Material light)
        {
            foreach (SkinnedMeshRenderer part in man.Body)
            {
                if (part == null)
                {
                    continue;
                }

                part.GetSharedMaterials(_worn);
                if (man.Light != null)
                {
                    _worn.Remove(man.Light);
                }

                if (light != null)
                {
                    _worn.Add(light); // one more than the mesh has parts: drawn over its last, and a soldier is all one
                }

                part.SetSharedMaterials(_worn);
            }

            man.Light = light;
        }
    }
}
