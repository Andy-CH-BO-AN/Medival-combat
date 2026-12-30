using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// Shows on the bodies themselves how badly they are hurt: a wound where each blow landed, and one
    /// more marked place at each of three levels of lost health (<see cref="CueTuning.WoundLevels"/>), on
    /// the player's own forearms, on others' chest, thigh and face, on a mount's neck. A wooden shield
    /// keeps the cuts it took. With blood switched off, and where metal let nothing through, the same
    /// places show scuffs and scratches instead. One more material on a body, worn only near the eye.
    /// </summary>
    [DefaultExecutionOrder(210)] // after every body has been posed and the spectator's eye has moved
    public sealed class Wounds : MonoBehaviour
    {
        private const string MaterialName = "M_Wounds";
        /// <summary>What the shader has room for: the first are kept for the levels, the rest go round.</summary>
        private const int Room = 6;
        /// <summary>The skin lies this near to where a blow is told to have landed (m).</summary>
        private const float SkinDeep = 0.11f;
        /// <summary>Added to a wound's depth: it goes round the limb.</summary>
        private const float AllRound = 10f;

        private static readonly int[] At = Ids("_At"), Face = Ids("_Out"), Along = Ids("_Cut"), Run = Ids("_Run");
        private static readonly int Through = Shader.PropertyToID("_Through");

        private struct Wound
        {
            public Transform On; // the bone; null: none here
            public Vector3 Point, Face, Along, Run; // in the bone's own space
            public float Width, Length, Deep, Since; // Deep: how far from the point the skin may lie
            public bool Bleeds;
        }

        /// <summary>One body, or one shield, that wounds are drawn on.</summary>
        private sealed class Canvas
        {
            public GameObject Self;
            public Health Health; // null: a shield
            public Renderer[] Parts;
            /// <summary>Drawn a second time with nothing but the wounds: a mesh of several parts, whose first is the skin.</summary>
            public readonly List<SkinnedMeshRenderer> Twins = new List<SkinnedMeshRenderer>();
            public List<Transform> Bones;
            public Material Ink;
            public readonly Wound[] Wounds = new Wound[Room];
            public int Next, Levels;
            public bool Worn;
            /// <summary>A blow has drawn blood: the marks of how badly he is hurt are blood too, whatever the last one was.</summary>
            public bool Bled;
        }

        private readonly Dictionary<GameObject, Canvas> _canvases = new Dictionary<GameObject, Canvas>();
        private readonly List<GameObject> _gone = new List<GameObject>();
        private readonly List<Material> _worn = new List<Material>();
        private Material _ink;

        private static int[] Ids(string name)
        {
            var ids = new int[Room];
            for (int i = 0; i < Room; i++)
            {
                ids[i] = Shader.PropertyToID(name + i);
            }

            return ids;
        }

        /// <summary>How many wounds this body, or shield, carries (for tests).</summary>
        public int Count(GameObject body)
        {
            int count = 0;
            if (_canvases.TryGetValue(body, out Canvas canvas))
            {
                foreach (Wound wound in canvas.Wounds)
                {
                    count += wound.On != null ? 1 : 0;
                }
            }

            return count;
        }

        private void Awake() => _ink = Resources.Load<Material>(MaterialName); // no scene or prefab has to know it

        private void OnEnable()
        {
            Health.AnyDamaged += OnDamaged;
            MeleeCombatant.AnyContact += OnContact;
        }

        private void OnDisable()
        {
            Health.AnyDamaged -= OnDamaged;
            MeleeCombatant.AnyContact -= OnContact;
            foreach (Canvas canvas in _canvases.Values)
            {
                Forget(canvas);
            }

            _canvases.Clear();
        }

        // ------------------------------------------------------------------ taking wounds

        private void OnDamaged(Health health, HitInfo hit)
        {
            Canvas canvas = CanvasOf(health.gameObject, health);
            if (canvas == null)
            {
                return; // straw, or a body of plain blocks
            }

            bool blunt = hit.ShaftHit || hit.Kind is AttackKind.Kick or AttackKind.Bash or AttackKind.Trample or AttackKind.Fall
                || (hit.Weapon != null && hit.Weapon.IsBareHanded);
            bool stopped = hit.Armour.IsMetal() && hit.Damage < ArmourRules.BleedsFrom;
            float hard = Mathf.Clamp01(hit.Damage / CueTuning.WoundFullDamage);
            float width = Mathf.Lerp(CueTuning.WoundSmall, CueTuning.WoundBig, hard);
            Transform bone = Nearest(canvas.Bones, hit.Point, out Vector3 face);
            if (bone != null && hit.Kind != AttackKind.Fall) // a fall strikes nowhere in particular
            {
                if (Vector3.Dot(face, hit.Direction) > 0.5f)
                {
                    face = -hit.Direction; // it went in from the other side
                }

                int levels = CueTuning.WoundLevels.Length;
                bool cut = !blunt && hit.Kind == AttackKind.Swing && (hit.Weapon == null || !hit.Weapon.HasMaceHead);
                Put(canvas, levels + canvas.Next, bone, hit.Point, face, hit.Direction, width, cut ? CueTuning.CutLength : 1f, SkinDeep, !blunt && !stopped);
                canvas.Next = (canvas.Next + 1) % (Room - levels);
            }

            canvas.Bled |= !blunt && !stopped;
            for (; canvas.Levels < CueTuning.WoundLevels.Length && health.Current < health.Max * CueTuning.WoundLevels[canvas.Levels]; canvas.Levels++)
            {
                MarkLevel(canvas, canvas.Levels, canvas.Bled);
            }
        }

        /// <summary>Marks how far gone he is where it is seen best.</summary>
        private static void MarkLevel(Canvas canvas, int level, bool bleeds)
        {
            Transform root = canvas.Self.transform;
            if (canvas.Self.TryGetComponent(out Mount _))
            {
                foreach (HitZone zone in canvas.Self.GetComponentsInChildren<HitZone>())
                {
                    if (zone.name != (level < 2 ? "Zone_Neck" : "Zone_Head") || !zone.TryGetComponent(out CapsuleCollider neck))
                    {
                        continue;
                    }

                    // Up and to one side: seen from the saddle and from the ground.
                    Vector3 face = (root.up + root.right * (level == 0 ? 0.9f : level == 1 ? -0.9f : 0f)).normalized;
                    Vector3 middle = neck.transform.TransformPoint(neck.center);
                    Transform bone = Nearest(canvas.Bones, middle, out _);
                    float radius = neck.radius * Mathf.Abs(neck.transform.lossyScale.x);
                    // Animals are no capsules: whatever skin faces that way there.
                    Put(canvas, level, bone, middle + face * radius, face, root.forward, CueTuning.LevelMarkOnMount, 1.6f, 0.5f, bleeds);
                    return;
                }

                return;
            }

            if (!canvas.Self.TryGetComponent(out SoldierBody body))
            {
                return;
            }

            if (body.IsFirstPerson)
            {
                bool right = level != 1;
                Transform elbow = body.Bone(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
                Transform hand = body.Bone(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                if (elbow != null && hand != null)
                {
                    // All round it: however he turns his arm, he sees it.
                    Vector3 arm = (hand.position - elbow.position).normalized;
                    Vector3 face = Vector3.ProjectOnPlane(Mathf.Abs(arm.y) < 0.9f ? Vector3.up : root.right, arm).normalized;
                    bool onHand = level == 2;
                    Vector3 point = onHand ? hand.position + arm * 0.05f : Vector3.Lerp(elbow.position, hand.position, 0.65f);
                    Put(canvas, level, onHand ? hand : elbow, point, face, arm, CueTuning.LevelRound, CueTuning.LevelMark / CueTuning.LevelRound, AllRound + 0.12f, bleeds);
                }

                return;
            }

            HumanBodyBones where = level == 0 ? HumanBodyBones.Chest : level == 1 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.Head;
            Transform place = body.Bone(where);
            if (place != null)
            {
                Vector3 front = root.forward;
                Vector3 point = place.position + root.up * (level == 0 ? 0.08f : 0.06f) + root.right * (level == 0 ? 0.06f : 0f);
                Transform knee = level == 1 ? body.Bone(HumanBodyBones.LeftLowerLeg) : null;
                if (knee != null) // standing or in the saddle
                {
                    Vector3 thigh = (knee.position - place.position).normalized;
                    point = Vector3.Lerp(place.position, knee.position, 0.42f);
                    front = Vector3.ProjectOnPlane(root.forward + root.up * 0.5f, thigh).normalized;
                }

                point += front * 0.12f;
                Put(canvas, level, place, point, front, (root.right + root.up * 0.7f).normalized, CueTuning.LevelMark * (level == 2 ? 0.8f : 1.3f), 1.8f, 0.17f, bleeds);
            }
        }

        /// <summary>A blade that a wooden shield stopped leaves its cut in the wood.</summary>
        private void OnContact(CombatContact contact)
        {
            GameObject shield = contact.Defender != null ? contact.Defender.ShieldModel : null;
            if (shield == null || !contact.Defender.ShieldActive || contact.Attacker == null || contact.Attacker.CurrentAttack is AttackKind.Bash or AttackKind.Kick
                || (contact.Attacker.Weapon != null && contact.Attacker.Weapon.HasMaceHead) || contact.ByArrow || contact.Surface != SurfaceKind.Wood
                || contact.Type is not (ContactType.Blocked or ContactType.Parried or ContactType.GuardBroken))
            {
                return;
            }

            Canvas canvas = CanvasOf(shield, null);
            if (canvas != null)
            {
                Put(canvas, canvas.Next, shield.transform, contact.Point, shield.transform.forward, contact.Direction, CueTuning.WoundSmall, 4f, 1f, false);
                canvas.Next = (canvas.Next + 1) % Room;
            }
        }

        private static void Put(Canvas canvas, int slot, Transform on, Vector3 point, Vector3 face, Vector3 along, float width, float longer, float deep, bool bleeds)
        {
            if (on == null)
            {
                return;
            }

            along = Vector3.ProjectOnPlane(along, face);
            along = along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.Cross(face, Mathf.Abs(face.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 down = Vector3.ProjectOnPlane(Vector3.down, face);
            Quaternion still = Quaternion.Inverse(on.rotation);
            canvas.Wounds[slot] = new Wound
            {
                On = on,
                Point = on.InverseTransformPoint(point),
                Face = still * face,
                Along = still * along,
                Run = still * (down.sqrMagnitude > 0.05f ? down.normalized : along),
                Width = width,
                Length = width * longer,
                Deep = deep,
                Since = Time.time,
                Bleeds = bleeds,
            };
        }

        // ------------------------------------------------------------------ bodies

        private Canvas CanvasOf(GameObject self, Health health)
        {
            if (_ink == null)
            {
                return null;
            }

            if (_canvases.TryGetValue(self, out Canvas canvas))
            {
                return canvas.Parts.Length > 0 ? canvas : null;
            }

            canvas = new Canvas { Self = self, Health = health, Bones = new List<Transform>() };
            if (health == null)
            {
                canvas.Parts = self.GetComponentsInChildren<MeshRenderer>(true);
            }
            else
            {
                SkinnedMeshRenderer[] skins = self.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                canvas.Parts = skins;
                foreach (SkinnedMeshRenderer skin in skins)
                {
                    foreach (Transform bone in skin.bones)
                    {
                        if (bone != null && !canvas.Bones.Contains(bone))
                        {
                            canvas.Bones.Add(bone);
                        }
                    }
                }

                health.Revived += OnRevived;
                health.Mended += OnMended;
            }

            if (canvas.Parts.Length > 0)
            {
                canvas.Ink = new Material(_ink);
                canvas.Ink.SetFloat(Through, health == null ? 1f : 0f); // a split board shows on its back too
                if (health != null)
                {
                    MakeTwins(canvas);
                }
            }

            _canvases.Add(self, canvas);
            return canvas.Parts.Length > 0 ? canvas : null;
        }

        /// <summary>
        /// One more material is drawn over a mesh's last part only: a soldier is all one, but a horse's last is
        /// its saddle. Such a mesh gets a twin with a single material, which draws the first part alone, its skin.
        /// </summary>
        private static void MakeTwins(Canvas canvas)
        {
            var far = new HashSet<Renderer>(); // all but the nearest look of whatever has several for the distance
            foreach (LODGroup group in canvas.Self.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] looks = group.GetLODs();
                for (int i = 1; i < looks.Length; i++)
                {
                    far.UnionWith(looks[i].renderers);
                }

                if (looks.Length > 0)
                {
                    far.ExceptWith(looks[0].renderers);
                }
            }

            for (int i = 0; i < canvas.Parts.Length; i++)
            {
                var skin = (SkinnedMeshRenderer)canvas.Parts[i];
                if (skin.sharedMesh == null || skin.sharedMesh.subMeshCount < 2)
                {
                    continue;
                }

                canvas.Parts[i] = null;
                if (far.Contains(skin))
                {
                    continue;
                }

                var go = new GameObject(skin.name + "_Wounds") { layer = skin.gameObject.layer };
                go.transform.SetParent(skin.transform, false);
                var twin = go.AddComponent<SkinnedMeshRenderer>();
                twin.sharedMesh = skin.sharedMesh;
                twin.bones = skin.bones;
                twin.rootBone = skin.rootBone;
                twin.localBounds = skin.localBounds;
                twin.updateWhenOffscreen = skin.updateWhenOffscreen;
                twin.quality = skin.quality;
                twin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                twin.receiveShadows = false;
                twin.sharedMaterials = new[] { canvas.Ink };
                twin.enabled = false;
                canvas.Twins.Add(twin);
            }
        }

        /// <summary>The marks of the levels that he is above again are bound up.</summary>
        private void OnMended(Health health)
        {
            if (_canvases.TryGetValue(health.gameObject, out Canvas canvas))
            {
                while (canvas.Levels > 0 && health.Current >= health.Max * CueTuning.WoundLevels[canvas.Levels - 1])
                {
                    canvas.Wounds[--canvas.Levels] = default;
                }
            }
        }

        private void OnRevived(Health health)
        {
            if (_canvases.TryGetValue(health.gameObject, out Canvas canvas))
            {
                Clear(canvas);
            }

            if (health.TryGetComponent(out MeleeCombatant man) && man.ShieldModel != null && _canvases.TryGetValue(man.ShieldModel, out Canvas shield))
            {
                Clear(shield);
            }
        }

        private static void Clear(Canvas canvas)
        {
            System.Array.Clear(canvas.Wounds, 0, Room);
            canvas.Next = canvas.Levels = 0;
            canvas.Bled = false;
        }

        private void Forget(Canvas canvas)
        {
            if (canvas.Health != null)
            {
                canvas.Health.Revived -= OnRevived;
                canvas.Health.Mended -= OnMended;
            }

            if (canvas.Worn)
            {
                Wear(canvas, false);
            }

            foreach (SkinnedMeshRenderer twin in canvas.Twins)
            {
                if (twin != null)
                {
                    Destroy(twin.gameObject);
                }
            }

            if (canvas.Ink != null)
            {
                Destroy(canvas.Ink);
            }
        }

        /// <summary>The bone nearest to a point, and which way out of the body is there.</summary>
        private static Transform Nearest(List<Transform> bones, Vector3 point, out Vector3 outward)
        {
            Transform nearest = null;
            float least = float.PositiveInfinity;
            Vector3 away = Vector3.up;
            foreach (Transform bone in bones)
            {
                if (bone == null)
                {
                    continue;
                }

                Vector3 from = bone.position, to = bone.childCount > 0 ? bone.GetChild(0).position : from;
                Vector3 length = to - from;
                float along = length.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(point - from, length) / length.sqrMagnitude) : 0f;
                Vector3 off = point - (from + length * along);
                if (off.sqrMagnitude < least)
                {
                    least = off.sqrMagnitude;
                    nearest = bone;
                    away = off;
                }
            }

            outward = away.sqrMagnitude > 1e-5f ? away.normalized : Vector3.up;
            return nearest;
        }

        // ------------------------------------------------------------------ showing them

        private void LateUpdate()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Marks);
            Camera view = Camera.main;
            if (view == null || _canvases.Count == 0)
            {
                return;
            }

            Vector3 eye = view.transform.position, gaze = view.transform.forward;
            _gone.Clear();
            foreach (KeyValuePair<GameObject, Canvas> pair in _canvases)
            {
                Canvas canvas = pair.Value;
                if (canvas.Self == null)
                {
                    Forget(canvas);
                    _gone.Add(pair.Key);
                    continue;
                }

                if (canvas.Ink == null)
                {
                    continue;
                }

                bool near = FarSight.Seems(canvas.Self.transform.position - eye, gaze) < CueTuning.WoundsWithin;
                if (near)
                {
                    Draw(canvas);
                }

                if (near != canvas.Worn)
                {
                    Wear(canvas, near);
                }
            }

            foreach (GameObject gone in _gone)
            {
                _canvases.Remove(gone);
            }
        }

        private static void Draw(Canvas canvas)
        {
            bool blood = EffectSettings.Blood;
            for (int i = 0; i < Room; i++)
            {
                Wound wound = canvas.Wounds[i];
                if (wound.On == null)
                {
                    canvas.Ink.SetVector(At[i], Vector4.zero);
                    continue;
                }

                bool bleeds = blood && wound.Bleeds;
                Quaternion turn = wound.On.rotation;
                float run = bleeds ? Mathf.SmoothStep(0f, 1f, (Time.time - wound.Since) / CueTuning.BloodRunSeconds) * CueTuning.BloodRuns * wound.Width : 0f;
                canvas.Ink.SetVector(At[i], With(wound.On.TransformPoint(wound.Point), wound.Width));
                canvas.Ink.SetVector(Face[i], With(turn * wound.Face, bleeds ? wound.Deep : -wound.Deep));
                canvas.Ink.SetVector(Along[i], With(turn * wound.Along, wound.Length));
                canvas.Ink.SetVector(Run[i], With(turn * wound.Run, run));
            }
        }

        private static Vector4 With(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);

        private void Wear(Canvas canvas, bool on)
        {
            canvas.Worn = on;
            foreach (SkinnedMeshRenderer twin in canvas.Twins)
            {
                if (twin != null)
                {
                    twin.enabled = on;
                }
            }

            foreach (Renderer part in canvas.Parts)
            {
                if (part == null)
                {
                    continue;
                }

                part.GetSharedMaterials(_worn);
                _worn.Remove(canvas.Ink);
                if (on)
                {
                    _worn.Add(canvas.Ink); // drawn over the mesh's last part, and it has no other
                }

                part.SetSharedMaterials(_worn);
            }
        }
    }
}
