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

        private static readonly int[] Parents = { -1, 0, 1, 2, 3, 0, 0, 5, 6, 7, 8, 2, 2, 11, 12, 13, 14 };

        private readonly Transform _root;
        private readonly SkinnedMeshRenderer _renderer;
        private readonly CapsuleCollider _solid;
        private Transform[] _bones = System.Array.Empty<Transform>();
        private Vector3[] _at;
        private Quaternion[] _turned;
        private RomanFigures.Figure _figure;
        private Material[] _clothes;

        /// <summary>Whose place it takes; null while nobody is near.</summary>
        public RomanStreetFolk.Person Who;

        /// <summary>He is seen, and not only solid.</summary>
        public bool Shown { get; private set; }

        public RomanCloseUp(Transform on, int number)
        {
            var go = new GameObject("Near " + number) { hideFlags = HideFlags.DontSave, layer = on.gameObject.layer };
            _root = go.transform;
            _root.SetParent(on, false);
            _solid = go.AddComponent<CapsuleCollider>();
            (_solid.radius, _solid.enabled) = (0.27f, false);
            go.AddComponent<Surface>().Kind = SurfaceKind.Straw;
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
            if (_solid.enabled != (person != null))
            {
                _solid.enabled = person != null;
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

        /// <summary>Takes his place in this moment (0 to 1) of what he does, or gives it back.</summary>
        public void Show(RomanFigures.Move move, float moment, RomanStreetFolk.Person person)
        {
            Shown = move != null;
            if (_renderer.enabled != Shown)
            {
                _renderer.enabled = Shown;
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

            float at = moment * move.Frames;
            int from = Mathf.Min((int)at, move.Frames - 1), to = (from + 1) % move.Frames;
            float t = at - from;
            for (int i = 0, a = from * move.Bones, b = to * move.Bones; i < move.Bones; i++, a++, b++)
            {
                _at[i] = Vector3.LerpUnclamped(move.Joints[a], move.Joints[b], t);
                _turned[i] = Quaternion.LerpUnclamped(move.Turns[a], move.Turns[b], t);
                int parent = i < Parents.Length ? Parents[i] : -1;
                if (parent < 0)
                {
                    _bones[i].SetLocalPositionAndRotation(_at[i], _turned[i]);
                }
                else
                {
                    Quaternion back = Quaternion.Inverse(_turned[parent]);
                    _bones[i].SetLocalPositionAndRotation(back * (_at[i] - _at[parent]), back * _turned[i]);
                }
            }
        }

        private void Grow(int bones)
        {
            if (_bones.Length == bones)
            {
                return;
            }

            (_bones, _at, _turned) = (new Transform[bones], new Vector3[bones], new Quaternion[bones]);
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
