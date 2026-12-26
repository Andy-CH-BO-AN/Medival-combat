using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// Spares work on those of a battle whom nobody looks at closely: far away or out of sight they are posed only
    /// now and then, without a shadow and with coarser skin; who stands and waits thinks and feels for the ground
    /// less often. Whoever has an enemy near is never spared, so it changes what a battle costs and not how it goes.
    /// Their mounts are spared along with them, and those that run loose. The dead throw no shadow from afar either. Whoever a drawn bow is aimed at through the closed-in view counts as
    /// so much nearer (<see cref="FarSight"/>). While the frames are long the physics takes fewer and longer steps.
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
        /// <summary>And so much further as a rider comes on before he is looked at again: at a man on foot, and at another rider (m/s).</summary>
        private const float ComesOn = 10f, ComeTogether = 20f;
        /// <summary>A mount that runs within hearing is posed at least as often as one afar: its hoofs are heard by where its feet are (m).</summary>
        private const float Heard = 45f;
        /// <summary>Who stands and waits, with no enemy this near (m), thinks so much less often; and he feels for the ground after so long (s).</summary>
        private const float EnemyAbout = 20f, WaitingThinks = 2f, WaitingFeels = 0.2f;
        /// <summary>Everybody is looked at once in so many frames.</summary>
        private const int Turns = 6;
        /// <summary>
        /// With frames longer than the first (s) physics steps so far apart, until they are shorter than the second: only
        /// the falling go by it, and catching up with several steps a frame makes the frame longer still.
        /// </summary>
        private const float SlowFrame = 0.04f, QuickFrame = 0.03f, LongStep = 1f / 30f;

        private sealed class Man
        {
            public MeleeCombatant Self;
            public SoldierBody Body;
            public DuelistBrain Brain;
            public FirstPersonMotor Motor;
            public Looks Looks;
            public float Thinks;
        }

        /// <summary>What is seen of a man or a mount.</summary>
        private sealed class Looks
        {
            private readonly SkinnedMeshRenderer[] _skins;
            private readonly SkinQuality[] _fine;
            private readonly List<Renderer> _parts = new List<Renderer>();
            private readonly List<ShadowCastingMode> _shadows = new List<ShadowCastingMode>();
            private bool _shadowless, _coarse;

            public Looks(Component one)
            {
                foreach (Renderer part in one.GetComponentsInChildren<Renderer>(true))
                {
                    if (part is SkinnedMeshRenderer or MeshRenderer && part.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        _parts.Add(part);
                        _shadows.Add(part.shadowCastingMode);
                    }
                }

                _skins = one.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                _fine = System.Array.ConvertAll(_skins, s => s.quality);
            }

            public bool AreSeen
            {
                get
                {
                    foreach (SkinnedMeshRenderer skin in _skins)
                    {
                        if (skin != null && skin.isVisible)
                        {
                            return true;
                        }
                    }

                    return false;
                }
            }

            public void From(float far)
            {
                Shade(far <= ShadowsTo - (_shadowless ? ComesBack : 0f));
                Smooth(far <= FineSkinTo - (_coarse ? ComesBack : 0f));
            }

            public void Shade(bool shades)
            {
                if (shades != _shadowless)
                {
                    return;
                }

                _shadowless = !shades;
                for (int i = 0; i < _parts.Count; i++)
                {
                    if (_parts[i] != null)
                    {
                        _parts[i].shadowCastingMode = shades ? _shadows[i] : ShadowCastingMode.Off;
                    }
                }
            }

            public void Smooth(bool fine)
            {
                if (fine != _coarse)
                {
                    return;
                }

                _coarse = !fine;
                for (int i = 0; i < _skins.Length; i++)
                {
                    if (_skins[i] != null)
                    {
                        _skins[i].quality = fine ? _fine[i] : SkinQuality.Bone2;
                    }
                }
            }
        }

        private static readonly List<MeleeCombatant> Around = new List<MeleeCombatant>();

        private readonly List<Man> _men = new List<Man>();
        private readonly Dictionary<Mount, Looks> _mounts = new Dictionary<Mount, Looks>();
        private readonly List<Mount> _gone = new List<Mount>();
        private float _frame, _usualStep;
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
                var brain = one.GetComponent<DuelistBrain>();
                _men.Add(new Man
                {
                    Self = one, Body = one.GetComponent<SoldierBody>(), Brain = brain, Motor = one.GetComponent<FirstPersonMotor>(),
                    Looks = new Looks(one), Thinks = brain.ThinkEvery,
                });
            }
        }

        private void Awake() => _usualStep = Time.fixedDeltaTime;

        private void OnDisable() => Time.fixedDeltaTime = _usualStep;

        private void Update()
        {
            _frame = Mathf.Lerp(_frame, Time.deltaTime, 0.1f);
            Time.fixedDeltaTime = On && _frame > (Time.fixedDeltaTime > _usualStep ? QuickFrame : SlowFrame) ? Mathf.Max(LongStep, _usualStep) : _usualStep;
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
                    foreach (KeyValuePair<Mount, Looks> one in _mounts)
                    {
                        LeaveAlone(one.Key, one.Value);
                    }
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

            LookAtLooseMounts(eye, gaze);
        }

        /// <summary>Those without a rider, and the player's own, which is never spared.</summary>
        private void LookAtLooseMounts(Vector3 eye, Vector3 gaze)
        {
            for (int i = _turn; i < Mount.All.Count; i += Turns)
            {
                Mount mount = Mount.All[i];
                if (mount.Rider == null)
                {
                    float far = FarSight.Seems(mount.transform.position - eye, gaze);
                    Spare(mount, LooksOf(mount), far, HowOften(far, LooksOf(mount).AreSeen));
                }
                else if (_mounts.TryGetValue(mount, out Looks looks) && !mount.Rider.TryGetComponent(out DuelistBrain _))
                {
                    LeaveAlone(mount, looks);
                    _mounts.Remove(mount);
                }
            }

            if (Time.frameCount % 300 != 0)
            {
                return;
            }

            _gone.Clear();
            foreach (Mount mount in _mounts.Keys)
            {
                if (mount == null)
                {
                    _gone.Add(mount); // destroyed
                }
            }

            _gone.ForEach(m => _mounts.Remove(m));
        }

        private Looks LooksOf(Mount mount)
        {
            if (!_mounts.TryGetValue(mount, out Looks looks))
            {
                _mounts[mount] = looks = new Looks(mount);
            }

            return looks;
        }

        private static float HowOften(float far, bool seen) => !seen && far > Close ? PoseUnseen : far > FarOff ? PoseFarOff : far > Afar ? PoseAfar : 0f;

        private static void Spare(Mount mount, Looks looks, float far, float poseEvery)
        {
            mount.Body.PoseEvery = far < Heard && Mathf.Abs(mount.Motor.Speed) > 0.1f ? Mathf.Min(poseEvery, PoseAfar) : poseEvery;
            mount.Motor.RestEvery = WaitingFeels;
            looks.From(far);
        }

        private void LookAt(Man man, float far)
        {
            if (!man.Self.IsDead)
            {
                Mount ride = man.Self.Ride;
                Looks mounts = ride != null ? LooksOf(ride) : null;
                bool seen = man.Looks.AreSeen || (mounts != null && mounts.AreSeen);
                float often = HowOften(far, seen);
                man.Body.PoseEvery = often > 0f && IsEnemyWithin(man.Self, EnemyNear + (ride != null ? ComeTogether : ComesOn) * Turns * Mathf.Min(_frame, 0.1f)) ? 0f : often;
                if (ride != null)
                {
                    Spare(ride, mounts, far, man.Body.PoseEvery);
                }

                bool waits = (!seen || far > Afar) && man.Brain.Opponent == null && !man.Brain.Squad.Engaged && ride == null
                    && man.Self.AtWork == null && man.Self.OnLadder == null && Flat(man.Motor.Velocity) < 0.01f && !IsEnemyWithin(man.Self, EnemyAbout);
                man.Brain.ThinkEvery = waits ? man.Thinks * WaitingThinks : man.Thinks;
                man.Motor.RestEvery = WaitingFeels;
            }

            man.Looks.From(far);
        }

        private static bool IsEnemyWithin(MeleeCombatant man, float metres)
        {
            Vector3 at = man.transform.position;
            Crowd.Near(at, metres, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (!one.IsDead && Sides.AreEnemies(man, one) && (one.transform.position - at).sqrMagnitude < metres * metres)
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
            man.Looks.Shade(true);
            man.Looks.Smooth(true);
        }

        private static void LeaveAlone(Mount mount, Looks looks)
        {
            if (mount == null)
            {
                return;
            }

            mount.Body.PoseEvery = mount.Motor.RestEvery = 0f;
            looks.Shade(true);
            looks.Smooth(true);
        }
    }
}
