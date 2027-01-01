using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// A whole model that stands in for one of the many in the street or the stands while the player is near him: the
    /// character as he was made, with his face, his clothes and his bones. It starts in the very pose the other had.
    /// There are a few of these, and whoever is nearest gets one (<see cref="RomanStreetFolk"/>).
    ///
    /// The bones are nested and named as in the project's own soldiers, down to the hands: a weapon can be put into
    /// <c>hand_r</c>, and what is written for a soldier's skeleton finds its way about in this one.
    /// </summary>
    internal sealed class RomanCloseUp
    {
        // In the order of ORDER in the script; what he holds comes after them and hangs on nothing.
        private static readonly string[] Names =
        {
            "hips", "spine", "chest", "neck", "head", "upper_leg_l", "upper_leg_r", "lower_leg_l", "lower_leg_r", "foot_l", "foot_r",
            "upper_arm_l", "upper_arm_r", "lower_arm_l", "lower_arm_r", "hand_l", "hand_r",
        };

        internal static string NameOf(int bone) => Names[bone];

        private static readonly int[] Parents = { -1, 0, 1, 2, 3, 0, 0, 5, 6, 7, 8, 2, 2, 11, 12, 13, 14 };

        private readonly Transform _root;
        private readonly SkinnedMeshRenderer _renderer;
        private readonly CapsuleCollider _solid;
        private Transform[] _bones = System.Array.Empty<Transform>();
        private RomanFigures.Figure _figure;
        private Material[] _clothes;

        /// <summary>What hangs on the things he holds: as everybody has them, only one of the three is ever seen on some.</summary>
        private GameObject _scabbard, _sword, _spear;
        /// <summary>From one movement to another, or from being a soldier (s).</summary>
        private const float ChangeSeconds = 0.22f;

        /// <summary>Whose place it takes; null while nobody is near.</summary>
        public RomanStreetFolk.Person Who;

        /// <summary>He is seen, and not only solid.</summary>
        public bool Shown { get; private set; }

        /// <param name="passable">Blades and arrows go through him, though nobody can walk through: he stands in a fight.</param>
        public RomanCloseUp(Transform on, int number, bool passable = false)
        {
            var go = new GameObject("Near " + number) { hideFlags = HideFlags.DontSave, layer = on.gameObject.layer };
            _root = go.transform;
            _root.SetParent(on, false);
            _solid = go.AddComponent<CapsuleCollider>();
            (_solid.radius, _solid.enabled) = (0.27f, false);
            go.AddComponent<Surface>().Kind = SurfaceKind.Straw;
            if (passable)
            {
                go.AddComponent<InvisibleWall>();
            }

            _renderer = go.AddComponent<SkinnedMeshRenderer>();
            _renderer.enabled = false;
            _renderer.quality = SkinQuality.Bone4;
            _renderer.updateWhenOffscreen = _renderer.skinnedMotionVectors = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        }

        /// <summary>He can be bumped into where he stands or sits.</summary>
        public void Stand(RomanStreetFolk.Person person)
        {
            bool solid = person != null && person.Home == null;
            if (_solid.enabled != solid)
            {
                _solid.enabled = solid;
            }

            if (person == null)
            {
                return;
            }

            float high = person.Act is RomanStreetFolk.Act.Sit or RomanStreetFolk.Act.Rest or RomanStreetFolk.Act.Clap or RomanStreetFolk.Act.Fist ? 1.3f : 1.7f;
            if (_solid.height != high)
            {
                (_solid.height, _solid.center) = (high, new Vector3(0f, high * 0.5f, 0f));
            }

            _root.localPosition = person.At;
            _root.localRotation = Quaternion.Euler(0f, person.Yaw, 0f);
            _root.localScale = Vector3.one * person.Tall;
        }

        /// <summary>
        /// Takes his place in this moment (0 to 1) of what he does, or gives it back. When he begins something else
        /// he goes over to it from the pose he had.
        /// </summary>
        /// <param name="clock">The time in the streets, and how much of it has just passed (s).</param>
        public void Show(RomanFigures.Move move, float moment, RomanStreetFolk.Person person, float clock = 0f, float seconds = 0f)
        {
            Shown = move != null;
            if (_renderer.enabled != Shown)
            {
                _renderer.enabled = Shown;
                if (!Shown)
                {
                    PutAside();
                }
            }

            if (person != null && person.Renderer.enabled == Shown)
            {
                person.Renderer.enabled = !Shown;
            }

            if (!Shown)
            {
                return;
            }

            if (_figure != move.Figure || _renderer.sharedMesh == null)
            {
                _figure = move.Figure;
                Grow(move.Bones);
                _renderer.sharedMesh = RomanFigures.MeshOf(_figure);
                _renderer.localBounds = RomanFigures.Room;
            }

            if (_clothes != person.Clothes)
            {
                _renderer.sharedMaterials = _clothes = person.Clothes;
            }

            RomanStreetFolk.Pose pose = person.Pose ??= new RomanStreetFolk.Pose(move.Bones);
            pose.Take(move, moment, clock, seconds / ChangeSeconds);
            for (int i = 0; i < move.Bones; i++)
            {
                int parent = i < Parents.Length ? Parents[i] : -1;
                if (parent < 0)
                {
                    _bones[i].SetLocalPositionAndRotation(pose.At[i], pose.Turned[i]);
                }
                else
                {
                    Quaternion back = Quaternion.Inverse(pose.Turned[parent]);
                    _bones[i].SetLocalPositionAndRotation(back * (pose.At[i] - pose.At[parent]), back * pose.Turned[i]);
                }
            }

            Arm(person.Look);
        }

        /// <summary>Gives him his sword and scabbard or his spear, the very ones he will fight with.</summary>
        private void Arm(RomanStreetFolk.Look look)
        {
            bool man = look is RomanStreetFolk.Look.Man or RomanStreetFolk.Look.Fighter, guard = look == RomanStreetFolk.Look.Guard;
            RomanCitizens citizens = RomanCitizens.Found;
            if (citizens == null || _bones.Length < RomanFigures.Bones + 2)
            {
                return;
            }

            Hang(ref _scabbard, man, 0, citizens.Sword != null ? citizens.Sword.ScabbardPrefab : null, Vector3.zero);
            Hang(ref _sword, man, 1, citizens.Sword != null ? citizens.Sword.ModelPrefab : null, citizens.Sword != null ? citizens.Sword.ModelOffset : default);
            Hang(ref _spear, guard, 0, citizens.Spear != null ? citizens.Spear.ModelPrefab : null, citizens.Spear != null ? citizens.Spear.ModelOffset : default);
        }

        private void Hang(ref GameObject thing, bool worn, int held, GameObject prefab, Vector3 offset)
        {
            if (thing == null && worn && prefab != null)
            {
                thing = Object.Instantiate(prefab, _bones[RomanFigures.Bones + held], false);
                thing.hideFlags = HideFlags.DontSave;
                thing.transform.SetLocalPositionAndRotation(offset, Quaternion.identity);
            }

            if (thing != null && thing.activeSelf != worn)
            {
                thing.SetActive(worn);
            }
        }

        private void PutAside()
        {
            foreach (GameObject thing in new[] { _scabbard, _sword, _spear })
            {
                if (thing != null && thing.activeSelf)
                {
                    thing.SetActive(false);
                }
            }
        }

        private void Grow(int bones)
        {
            if (_bones.Length == bones)
            {
                return;
            }

            _bones = new Transform[bones];
            for (int i = 0; i < bones; i++)
            {
                var go = new GameObject(i < Names.Length ? Names[i] : "held_" + (i - Names.Length)) { hideFlags = HideFlags.DontSave, layer = _root.gameObject.layer };
                _bones[i] = go.transform;
                _bones[i].SetParent(i < Parents.Length && Parents[i] >= 0 ? _bones[Parents[i]] : _root, false);
            }

            (_renderer.bones, _renderer.rootBone) = (_bones, _root);
        }
    }
}
