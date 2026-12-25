using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// Spares work on those of a battle whom nobody looks at closely: far away or out of sight they are posed only
    /// now and then, without a shadow and with coarser skin; who stands and waits thinks and feels for the ground
    /// less often. Whoever has an enemy near is never spared, so it changes what a battle costs and not how it goes.
    /// The dead throw no shadow from afar either. Whoever a drawn bow is aimed at through the closed-in view counts as
    /// so much nearer (<see cref="FarSight"/>).
    /// </summary>
    public sealed class Thrift : MonoBehaviour
    {
        /// <summary>From here on a man is posed less often, and from there on seldom (m).</summary>
        private const float Afar = 28f, FarOff = 55f;
        /// <summary>Out of sight he is posed as he should be at least this near, for his shadow and for who turns round (m).</summary>
        private const float Close = 8f;
        /// <summary>How often then (s): afar, far off and out of sight.</summary>
        private const float PoseAfar = 1f / 15f, PoseFarOff = 1f / 8f, PoseUnseen = 0.25f;
        /// <summary>Beyond this he throws no shadow (m), and his skin follows two bones instead of four; a little nearer it all comes back.</summary>
        private const float ShadowsTo = 45f, FineSkinTo = 30f, ComesBack = 4f;
        /// <summary>An enemy this near keeps him wide awake (m).</summary>
        private const float EnemyNear = 6f;
        /// <summary>Who stands and waits, with no enemy this near (m), thinks so much less often; and he feels for the ground after so long (s).</summary>
        private const float EnemyAbout = 20f, WaitingThinks = 2f, WaitingFeels = 0.2f;
        /// <summary>Everybody is looked at once in so many frames.</summary>
        private const int Turns = 6;

        private sealed class Man
        {
            public MeleeCombatant Self;
            public SoldierBody Body;
            public DuelistBrain Brain;
            public FirstPersonMotor Motor;
            public SkinnedMeshRenderer[] Skins;
            public Renderer[] Parts;
            public ShadowCastingMode[] Shadows;
            public SkinQuality[] Fine;
            public float Thinks;
            public bool Shadowless, Coarse;
        }

        private static readonly List<MeleeCombatant> Around = new List<MeleeCombatant>();

        private readonly List<Man> _men = new List<Man>();
        private int _turn;
        private bool _wasOn = true;

        /// <summary>Off: everybody costs what he costs, to compare.</summary>
        public static bool On { get; set; } = true;

        /// <summary>How many are posed only now and then just now.</summary>
        public int Spared
        {
            get
            {
                int n = 0;
                foreach (Man man in _men)
                {
                    n += man.Body != null && man.Body.IsSpared ? 1 : 0;
                }

                return n;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => On = true;

        public void Watch(IEnumerable<MeleeCombatant> men)
        {
            foreach (MeleeCombatant one in men)
            {
                var parts = new List<Renderer>();
                foreach (Renderer part in one.GetComponentsInChildren<Renderer>(true))
                {
                    if (part is SkinnedMeshRenderer or MeshRenderer && part.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        parts.Add(part);
                    }
                }

                SkinnedMeshRenderer[] skins = one.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var brain = one.GetComponent<DuelistBrain>();
                _men.Add(new Man
                {
                    Self = one, Body = one.GetComponent<SoldierBody>(), Brain = brain, Motor = one.GetComponent<FirstPersonMotor>(),
                    Skins = skins, Parts = parts.ToArray(), Shadows = parts.ConvertAll(p => p.shadowCastingMode).ToArray(),
                    Fine = System.Array.ConvertAll(skins, s => s.quality), Thinks = brain.ThinkEvery,
                });
            }
        }

        private void Update()
        {
            Camera view = Camera.main;
            if (view == null)
            {
                return;
            }

            if (!On)
            {
                if (_wasOn)
                {
                    _men.ForEach(LeaveAlone);
                }

                _wasOn = false;
                return;
            }

            _wasOn = true;
            _turn = (_turn + 1) % Turns;
            Vector3 eye = view.transform.position, gaze = view.transform.forward;
            for (int i = _men.Count - 1 - _turn; i >= 0; i -= Turns)
            {
                Man man = _men[i];
                if (man.Self == null)
                {
                    _men[i] = _men[_men.Count - 1]; // looked at this turn or in one of the next
                    _men.RemoveAt(_men.Count - 1);
                    continue;
                }

                LookAt(man, FarSight.Seems(man.Self.transform.position - eye, gaze));
            }
        }

        private static void LookAt(Man man, float far)
        {
            if (!man.Self.IsDead)
            {
                float enemy = NearestEnemy(man.Self);
                bool seen = IsSeen(man);
                man.Body.PoseEvery = enemy < EnemyNear ? 0f : !seen && far > Close ? PoseUnseen : far > FarOff ? PoseFarOff : far > Afar ? PoseAfar : 0f;
                bool waits = enemy > EnemyAbout && (!seen || far > Afar) && man.Brain.Opponent == null && !man.Brain.Squad.Engaged
                    && man.Self.Ride == null && man.Self.AtWork == null && man.Self.OnLadder == null && Flat(man.Motor.Velocity) < 0.01f;
                man.Brain.ThinkEvery = waits ? man.Thinks * WaitingThinks : man.Thinks;
                man.Motor.RestEvery = WaitingFeels;
            }

            bool shadowless = far > ShadowsTo - (man.Shadowless ? ComesBack : 0f), coarse = far > FineSkinTo - (man.Coarse ? ComesBack : 0f);
            if (shadowless != man.Shadowless)
            {
                Shade(man, !shadowless);
            }

            if (coarse != man.Coarse)
            {
                Smooth(man, !coarse);
            }
        }

        /// <summary>How near the nearest enemy is, looked for no further than matters here (m).</summary>
        private static float NearestEnemy(MeleeCombatant man)
        {
            Vector3 at = man.transform.position;
            Crowd.Near(at, EnemyAbout, Around);
            float least = float.PositiveInfinity;
            foreach (MeleeCombatant one in Around)
            {
                if (!one.IsDead && Sides.AreEnemies(man, one))
                {
                    least = Mathf.Min(least, (one.transform.position - at).sqrMagnitude);
                }
            }

            return Mathf.Sqrt(least);
        }

        private static bool IsSeen(Man man)
        {
            foreach (SkinnedMeshRenderer skin in man.Skins)
            {
                if (skin != null && skin.isVisible)
                {
                    return true;
                }
            }

            return false;
        }

        private static float Flat(Vector3 v) => v.x * v.x + v.z * v.z;

        private static void LeaveAlone(Man man)
        {
            if (man.Self == null)
            {
                return;
            }

            man.Body.PoseEvery = 0f;
            man.Brain.ThinkEvery = man.Thinks;
            man.Motor.RestEvery = 0f;
            Shade(man, true);
            Smooth(man, true);
        }

        private static void Shade(Man man, bool shades)
        {
            man.Shadowless = !shades;
            for (int i = 0; i < man.Parts.Length; i++)
            {
                if (man.Parts[i] != null)
                {
                    man.Parts[i].shadowCastingMode = shades ? man.Shadows[i] : ShadowCastingMode.Off;
                }
            }
        }

        private static void Smooth(Man man, bool fine)
        {
            man.Coarse = !fine;
            for (int i = 0; i < man.Skins.Length; i++)
            {
                if (man.Skins[i] != null)
                {
                    man.Skins[i].quality = fine ? man.Fine[i] : SkinQuality.Bone2;
                }
            }
        }
    }
}
