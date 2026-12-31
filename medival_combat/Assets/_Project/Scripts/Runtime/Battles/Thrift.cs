using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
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
    /// less often. Whoever is seen with an enemy near is not spared unless he is far off, so it changes what a battle
    /// costs and hardly how it goes.
    /// Those out of sight, behind the camera or behind a wall, move on only every second or third frame, fighting or
    /// not, by all the time that has gone by (see <see cref="Beat"/>).
    /// Their mounts are spared along with them, and those that run loose. The dead throw no shadow from afar either. Whoever a drawn bow is aimed at through the closed-in view counts as
    /// so much nearer (<see cref="FarSight"/>). While the frames are long the physics takes fewer and longer steps, and
    /// in a crowd whoever nothing comes near has his limbs out of it (<see cref="Mannequin.PutLimbsAway"/>), and whoever
    /// stands still takes root (<see cref="FirstPersonMotor.MayTakeRoot"/>).
    /// </summary>
    public sealed class Thrift : MonoBehaviour
    {
        /// <summary>From here on a man is posed less often, and from there on seldom (m).</summary>
        private const float Afar = 28f, FarOff = 55f;
        /// <summary>Out of sight he is posed as he should be at least this near, for his shadow and for who turns round (m).</summary>
        private const float Close = 8f;
        /// <summary>How often then (s): afar, far off and out of sight.</summary>
        private const float PoseAfar = 1f / 15f, PoseFarOff = 1f / 8f, PoseUnseen = 0.25f, PoseUnminded = 0.5f;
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
        /// <summary>The dead who have come to rest are posed every so many frames.</summary>
        private const int LiesStill = 4;
        /// <summary>
        /// With frames longer than the first (s) physics steps so far apart, until they are shorter than the second: only
        /// the falling go by it, and catching up with several steps a frame makes the frame longer still.
        /// </summary>
        private const float SlowFrame = 0.04f, QuickFrame = 0.03f, LongStep = 1f / 30f;
        /// <summary>And no more than so many of them in a frame, as long as that does not make them longer than this (s): any longer and the limbs of the falling come apart.</summary>
        private const float StepsAFrame = 2f, LongestStep = 1f / 15f;

        /// <summary>Out of sight and further off than this he moves on every second frame, or every third while they are shorter than so much (s); never while they are quick.</summary>
        private const float OutOfTouch = 12f, SeldomBelow = 0.05f, EveryFrameBelow = 1f / 55f;
        /// <summary>From here on it is worth asking whether a wall hides him (m).</summary>
        private const float WallsFrom = 25f;
        /// <summary>He counts as hidden when a man this much to either side of him would be too (m), and as far as he comes in a moment (s).</summary>
        private const float Beside = 1f, ComesForth = 0.25f, AboveHim = 2.8f;
        /// <summary>
        /// Whoever is spared is posed at most every so many frames afar, far off and out of sight, also while they are long;
        /// and who stands still out of sight feels for the ground at most every so many. By the seconds alone it would come
        /// round on every frame just when there is the most to do.
        /// </summary>
        private const float FramesAfar = 1.6f, FramesFarOff = 3.5f, FramesUnseen = 5.5f, FramesUnminded = 11f, FramesFeels = 5.5f;
        /// <summary>Among so many or more, nothing has come near his limbs for so long (s): he does without them. Of so many of those looked at in one frame, for it takes a moment.</summary>
        private const int ManyMen = 80, PutAwayAFrame = 60;
        private const float DoesWithoutAfter = 3f;
        /// <summary>A mount looks out for walls and feels for the slope so often (s).</summary>
        private const float MountLooks = 1f / 15f, MountFeels = 1f / 15f;

        private sealed class Man
        {
            public MeleeCombatant Self;
            public SoldierBody Body;
            public DuelistBrain Brain;
            public FirstPersonMotor Motor;
            public Looks Looks;
            public Mannequin Limbs;
            public float Thinks;
            /// <summary>The camera does not have him in its picture; or it has, but a wall is in between.</summary>
            public bool OutOfSight, Hidden;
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
        private static readonly RaycastHit[] Hits = new RaycastHit[64];

        private readonly List<Man> _men = new List<Man>();
        private readonly Dictionary<Mount, Looks> _mounts = new Dictionary<Mount, Looks>();
        private readonly List<Mount> _gone = new List<Mount>();
        private float _frame, _usualStep;
        private Vector3 _eye, _eyeGoes; // where the camera is, and how far it moves until everybody has been looked at again
        private int _turn, _mayPutAway;
        private bool _wasOn = true;

        /// <summary>Off: everybody costs what he costs, to compare.</summary>
        public static bool On { get; set; } = true;

        /// <summary>How many are posed only now and then just now, how many do not move on every frame, and how many of these a wall hides.</summary>
        public (int spared, int seldom, int hidden) Count()
        {
            (int spared, int seldom, int hidden) = (0, 0, 0);
            foreach (Man man in _men)
            {
                if (man.Self != null)
                {
                    spared += man.Body.IsSpared ? 1 : 0;
                    seldom += man.Self.Beat.Every > 1 ? 1 : 0;
                    hidden += man.Self.Beat.Every > 1 && man.Hidden ? 1 : 0;
                }
            }

            return (spared, seldom, hidden);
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
                    Looks = new Looks(one), Limbs = one.GetComponent<Mannequin>(), Thinks = brain.ThinkEvery,
                });
            }
        }

        private void Awake() => _usualStep = Time.fixedDeltaTime;

        private void OnDisable()
        {
            Time.fixedDeltaTime = _usualStep;
            LeaveAllAlone();
        }

        private void LeaveAllAlone()
        {
            _men.ForEach(LeaveAlone);
            foreach (KeyValuePair<Mount, Looks> one in _mounts)
            {
                LeaveAlone(one.Key, one.Value);
            }
        }

        private void Update()
        {
            _frame = Mathf.Lerp(_frame, Time.deltaTime, 0.1f);
            Time.fixedDeltaTime = On && _frame > (Time.fixedDeltaTime > _usualStep ? QuickFrame : SlowFrame)
                ? Mathf.Max(_usualStep, Mathf.Clamp(_frame / StepsAFrame, LongStep, LongestStep)) : _usualStep;
            Camera view = Camera.main;
            if (view == null)
            {
                return;
            }

            if (!On)
            {
                if (_wasOn)
                {
                    LeaveAllAlone();
                    _men.ForEach(m => { if (m.Self != null && m.Limbs != null) { m.Limbs.Rouse(); } });
                }

                _wasOn = false;
                return;
            }

            _wasOn = true;
            _turn = (_turn + 1) % Turns;
            Vector3 eye = view.transform.position, gaze = view.transform.forward;
            _eyeGoes = Time.deltaTime > 0f ? Vector3.ClampMagnitude((eye - _eye) * Turns, 6f) : Vector3.zero;
            _eye = eye;
            foreach (Man man in _men)
            {
                if (man.OutOfSight && man.Self != null && (man.Looks.AreSeen || (man.Self.Ride != null && LooksOf(man.Self.Ride).AreSeen)))
                {
                    LookAt(man, eye, gaze); // the camera has turned to him: at once
                }
            }

            _mayPutAway = MeleeCombatant.All.Count < ManyMen ? 0 : PutAwayAFrame;
            for (int i = _men.Count - 1 - _turn; i >= 0; i -= Turns)
            {
                Man man = _men[i];
                if (man.Self == null)
                {
                    _men[i] = _men[_men.Count - 1]; // looked at this turn or in one of the next
                    _men.RemoveAt(_men.Count - 1);
                    continue;
                }

                LookAt(man, eye, gaze);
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
                    bool seen = LooksOf(mount).AreSeen && !(far > WallsFrom && IsHidden(eye, mount.transform.position, mount.Velocity));
                    Spare(mount, LooksOf(mount), far, HowOften(far, seen));
                    mount.Beat.Every = Seldom(far, seen, mount);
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

        private float HowOften(float far, bool seen) => !seen && far > Close ? Mathf.Max(PoseUnseen, FramesUnseen * _frame)
            : far > FarOff ? OftenFarOff : far > Afar ? Mathf.Max(PoseAfar, FramesAfar * _frame) : 0f;

        private float OftenFarOff => Mathf.Max(PoseFarOff, FramesFarOff * _frame);

        /// <summary>Every so many frames he moves on; a mount that is heard running at least every second one.</summary>
        private int Seldom(float far, bool seen, Mount ride) => seen || far < OutOfTouch || _frame < EveryFrameBelow ? 1
            : _frame < SeldomBelow && !(ride != null && IsHeard(ride, far)) ? 3 : 2;

        private static bool IsHeard(Mount mount, float far) => far < Heard && Mathf.Abs(mount.Motor.Speed) > 0.1f;

        /// <summary>A wall, a house or a hill stands between the camera and all of this man or mount, and some way to both sides, and still will when the camera has moved on a little.</summary>
        private bool IsHidden(Vector3 eye, Vector3 at, Vector3 velocity)
        {
            Vector3 head = at + Vector3.up * AboveHim;
            Vector3 side = Vector3.Cross(Vector3.up, head - eye).normalized;
            side *= Beside + Mathf.Abs(Vector3.Dot(velocity, side)) * ComesForth;
            return IsBarred(eye, head) && IsBarred(eye, head + side) && IsBarred(eye, head - side) && IsBarred(eye + _eyeGoes, head);
        }

        private static bool IsBarred(Vector3 eye, Vector3 to)
        {
            Vector3 way = to - eye;
            int count = Physics.RaycastNonAlloc(eye, way, Hits, way.magnitude, MountGround.Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider met = Hits[i].collider;
                if (!(met is CharacterController) && met.attachedRigidbody == null && MeleeCombatant.IsEnvironment(met) && !met.TryGetComponent(out SeeThrough _))
                {
                    return true;
                }
            }

            return false;
        }

        private static void Spare(Mount mount, Looks looks, float far, float poseEvery)
        {
            mount.Body.PoseEvery = IsHeard(mount, far) ? Mathf.Min(poseEvery, PoseAfar) : poseEvery;
            mount.Body.FeelsEvery = MountFeels;
            mount.Motor.RestEvery = WaitingFeels;
            mount.Motor.LooksEvery = MountLooks;
            looks.From(far);
        }

        private void LookAt(Man man, Vector3 eye, Vector3 gaze)
        {
            Vector3 at = man.Self.transform.position;
            float far = FarSight.Seems(at - eye, gaze);
            Mount ride = man.Self.Ride;
            Looks mounts = ride != null ? LooksOf(ride) : null;
            bool drawn = man.Looks.AreSeen || (mounts != null && mounts.AreSeen);
            man.Hidden = drawn && far > WallsFrom && IsHidden(eye, at, ride != null ? ride.Velocity : man.Motor.Velocity);
            man.OutOfSight = !drawn;
            bool seen = drawn && !man.Hidden;
            // Whoever lies still looks the same however seldom he is posed.
            bool still = man.Self.IsDead && man.Limbs != null && man.Limbs.IsLimp && man.Limbs.Pelvis.IsSleeping();
            man.Self.Beat.Every = still ? LiesStill : Seldom(far, seen, ride);
            if (!man.Self.IsDead)
            {
                float often = HowOften(far, seen);
                if (often > 0f && IsEnemyWithin(man.Self, EnemyNear + (ride != null ? ComeTogether : ComesOn) * Turns * Mathf.Min(_frame, 0.1f)))
                {
                    // Between two blows he may, where nobody can tell.
                    often = far > (seen ? FarOff : OutOfTouch) ? Mathf.Min(often, seen ? PoseFarOff : OftenFarOff) : 0f;
                }
                else if (!seen && far > OutOfTouch && ride == null && man.Limbs != null && man.Limbs.AreLimbsAway)
                {
                    often = Mathf.Max(PoseUnminded, FramesUnminded * _frame); // not even a blade or an arrow finds out how he stands
                }

                if (_mayPutAway > 0 && man.Limbs != null && !man.Limbs.AreLimbsAway && Time.time > man.Limbs.NeededAt + DoesWithoutAfter)
                {
                    _mayPutAway -= man.Limbs.PutLimbsAway() ? 1 : 0;
                }

                man.Body.PoseEvery = often;
                if (ride != null)
                {
                    Spare(ride, mounts, far, man.Body.PoseEvery);
                }

                bool waits = (!seen || far > Afar) && man.Brain.Opponent == null && !man.Brain.Squad.Engaged && ride == null
                    && man.Self.AtWork == null && man.Self.OnLadder == null && Flat(man.Motor.Velocity) < 0.01f && !IsEnemyWithin(man.Self, EnemyAbout);
                man.Brain.ThinkEvery = waits ? man.Thinks * WaitingThinks : man.Thinks;
                man.Motor.RestEvery = seen ? WaitingFeels : Mathf.Max(WaitingFeels, FramesFeels * _frame);
                // A crew steps to and fro with its engine all the time and never takes root where it is seen; unseen it goes lightly.
                man.Motor.MayTakeRoot = MeleeCombatant.All.Count >= ManyMen && ride == null && (man.Self.AtWork == null || !seen) && man.Self.OnLadder == null
                    && !man.Brain.InTestudo && !man.Brain.IsPassing && !(man.Limbs != null && (man.Limbs.IsLimp || man.Limbs.IsGettingUp));
            }

            man.Looks.From(far);
        }

        private static bool IsEnemyWithin(MeleeCombatant man, float metres)
        {
            Vector3 at = man.transform.position;
            Crowd.Foes(man, at, metres, Around);
            foreach (MeleeCombatant one in Around)
            {
                if ((one.transform.position - at).sqrMagnitude < metres * metres)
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

            man.Self.Beat.Every = 1;
            man.OutOfSight = man.Hidden = false;
            man.Body.PoseEvery = 0f;
            man.Brain.ThinkEvery = man.Thinks;
            man.Motor.RestEvery = 0f;
            man.Motor.Uproot();
            man.Looks.Shade(true);
            man.Looks.Smooth(true);
        }

        private static void LeaveAlone(Mount mount, Looks looks)
        {
            if (mount == null)
            {
                return;
            }

            mount.Beat.Every = 1;
            mount.Body.PoseEvery = mount.Body.FeelsEvery = mount.Motor.RestEvery = mount.Motor.LooksEvery = 0f;
            looks.Shade(true);
            looks.Smooth(true);
        }
    }
}
