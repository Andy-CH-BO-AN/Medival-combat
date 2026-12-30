using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Imports the spear and shield models. For the spear it builds its material, model prefab and the two grip definitions
    /// (one hand with reach about 2.0 m, two hands about 2.6 m) that name each other as
    /// alternate grips. Called by <see cref="M0ArenaBuilder"/>. Like the sword, the definitions are
    /// created once with these numbers and then left alone, so Inspector tuning survives a rebuild;
    /// the model and grip links are set on every run.
    /// </summary>
    public static class WeaponsBuilder
    {
        private const string Root = "Assets/_Project";
        public const string WeaponsFolder = Root + "/Data/Weapons";
        public const string ModelPrefabsFolder = Root + "/Prefabs/Weapons";
        private const string SpearModelFolder = Root + "/Models/Weapons/Spear";
        private const string MaterialsFolder = Root + "/Materials/Weapons";

        public const string SpearOneHandPath = WeaponsFolder + "/W_Spear_OneHand.asset";
        public const string SpearTwoHandPath = WeaponsFolder + "/W_Spear_TwoHand.asset";
        public const string SpearModelPrefabPath = ModelPrefabsFolder + "/WM_Spear.prefab";
        public const string CatalogPath = WeaponsFolder + "/WeaponCatalog.asset";
        public const string HandAxePath = WeaponsFolder + "/W_HandAxe.asset";
        public const string GreatAxePath = WeaponsFolder + "/W_GreatAxe.asset";
        private const string AxeModelFolder = Root + "/Models/Weapons/Axe";
        public const string LongswordPath = WeaponsFolder + "/W_Longsword.asset";
        private const string LongswordModelFolder = Root + "/Models/Weapons/Longsword";
        public const string FistsPath = WeaponsFolder + "/W_Fists.asset";
        public const string FistModelPrefabPath = ModelPrefabsFolder + "/WM_Fist.prefab";
        public const string BowPath = WeaponsFolder + "/W_Bow.asset";
        private const string BowModelFolder = Root + "/Models/Weapons/Bow";
        public const string HuntingBowPath = WeaponsFolder + "/W_HuntingBow.asset";
        public const string HeavyBowPath = WeaponsFolder + "/W_HeavyBow.asset";
        private const float ArrowLength = 0.76f;
        public const string GladiusPath = WeaponsFolder + "/W_Gladius.asset";
        public const string PartisanPath = WeaponsFolder + "/W_Partisan.asset";
        public const string HolyLancePath = WeaponsFolder + "/W_HolyLance.asset";
        public const string MacePath = WeaponsFolder + "/W_Mace.asset";
        public const string BannerLancePath = WeaponsFolder + "/W_BannerLance.asset";

        // The spear model (metres from the butt): 2.2 m long, spearhead from 1.82 m to the tip.
        private const float SpearLength = 2.2f;
        private const float SpearHeadStart = 1.82f;
        private const float OneHandGrip = 0.85f;
        private const float TwoHandGrip = 0.3f;
        private const float TwoHandSupport = 0.45f;

        /// <summary>Builds the spear and returns its one-hand definition (the two-hand one is its alternate).</summary>
        public static WeaponDefinition BuildSpear()
        {
            M0ArenaBuilder.EnsureFolder(WeaponsFolder);
            M0ArenaBuilder.EnsureFolder(ModelPrefabsFolder);
            M0ArenaBuilder.EnsureFolder(MaterialsFolder);

            GameObject model = BuildSpearModel();
            WeaponDefinition oneHand = LoadOrCreate(SpearOneHandPath, ConfigureOneHand);
            WeaponDefinition twoHand = LoadOrCreate(SpearTwoHandPath, ConfigureTwoHand);
            Link(oneHand, model, new Vector3(0f, 0f, -OneHandGrip), twoHand);
            Link(twoHand, model, new Vector3(0f, 0f, -TwoHandGrip), oneHand);
            SetName(oneHand, "單手矛");
            SetName(twoHand, "雙手矛");
            SetFlag(oneHand, "piercesOneHandBlock", true);
            SetFlag(twoHand, "piercesOneHandBlock", true);
            return oneHand;
        }

        // The hand axe's mesh (grip at the origin, 1.6 m overall, head from 0.70 m to 1.36 m), scaled down;
        // the great axe has its own model at full size, with its head in the same place.
        private const float HandAxeScale = 0.4375f;  // 0.70 m overall
        private const float GreatAxeScale = 0.9375f; // 1.50 m overall
        private const float AxeHeadStart = 0.70f;
        private const float AxeHeadEnd = 1.36f;

        /// <summary>
        /// Builds the hand axe (one hand: hooks shields aside, bites into them) and the great axe
        /// (two hands: slow, heavy, knocks down). Definitions are created once, then left to the
        /// Inspector; models, names and the shield numbers are set on every run.
        /// </summary>
        public static void BuildAxes(out WeaponDefinition handAxe, out WeaponDefinition greatAxe)
        {
            M0ArenaBuilder.EnsureFolder(WeaponsFolder);
            M0ArenaBuilder.EnsureFolder(ModelPrefabsFolder);
            M0ArenaBuilder.EnsureFolder(MaterialsFolder);
            Mesh mesh = ImportMesh(AxeModelFolder + "/Axe.obj");
            Material material = BuildMaterial(AxeModelFolder, "Axe", MaterialsFolder + "/M_Axe.mat");

            handAxe = LoadOrCreate(HandAxePath, ConfigureHandAxe);
            greatAxe = LoadOrCreate(GreatAxePath, ConfigureGreatAxe);
            Link(handAxe, BuildScaledModel("WM_HandAxe", mesh, material, HandAxeScale), Vector3.zero, null);
            Link(greatAxe, BuildModel("GreatAxe"), Vector3.zero, null);
            SetName(handAxe, "手斧");
            SetName(greatAxe, "大斧");
            SetFlag(greatAxe, "rightHandOnSupportGrip", true);
            // Too heavy for the arms alone: a body raises it overhead and drops its weight with it.
            SetFlag(greatAxe, "wholeBodySwing", true);
            SetFlag(greatAxe, "crushesOneHandBlock", true);
        }

        // The longsword mesh, from the lower hand: pommel at -0.045 m, guard 0.30–0.34 m, tip 1.30 m.
        private const float LongswordGuard = 0.34f;
        private const float LongswordTip = 1.29f;

        /// <summary>
        /// Builds the longsword: two hands, long reach, cuts and thrusts, a wider parry window.
        /// Created once, then left to the Inspector; the model and name are set on every run.
        /// </summary>
        public static WeaponDefinition BuildLongsword()
        {
            M0ArenaBuilder.EnsureFolder(WeaponsFolder);
            M0ArenaBuilder.EnsureFolder(ModelPrefabsFolder);
            M0ArenaBuilder.EnsureFolder(MaterialsFolder);
            Mesh mesh = ImportMesh(LongswordModelFolder + "/Longsword.obj");
            Material material = BuildMaterial(LongswordModelFolder, "Longsword", MaterialsFolder + "/M_Longsword.mat");
            WeaponDefinition longsword = LoadOrCreate(LongswordPath, ConfigureLongsword);
            Link(longsword, BuildScaledModel("WM_Longsword", mesh, material, 1f), Vector3.zero, null);
            SetName(longsword, "長劍");
            SetFlag(longsword, "rightHandOnSupportGrip", true);
            SetFlag(longsword, "wholeBodySwing", true);
            return longsword;
        }

        private static void ConfigureLongsword(SerializedObject so)
        {
            so.FindProperty("handedness").enumValueIndex = (int)Handedness.TwoHanded;
            so.FindProperty("supportGrip").floatValue = 0.15f; // the upper hand, under the guard
            so.FindProperty("bladeStart").floatValue = LongswordGuard;
            so.FindProperty("bladeEnd").floatValue = LongswordTip;
            so.FindProperty("bladeRadius").floatValue = 0.035f;
            SetSwing(so, windup: 0.36f, release: 0.24f, recovery: 0.4f, damage: 46f);
            so.FindProperty("windupAngle").floatValue = -105f;
            so.FindProperty("followThroughAngle").floatValue = 75f;
            so.FindProperty("reach").floatValue = 0.35f;
            so.FindProperty("referenceSpeed").floatValue = 22f;
            SetThrust(so, windup: 0.3f, release: 0.16f, recovery: 0.38f, drawBack: 0.05f, extension: 0.7f, damage: 40f);
            so.FindProperty("thrustPreference").floatValue = 0f;
            so.FindProperty("couchable").boolValue = false;
            so.FindProperty("parryWindowScale").floatValue = 1.5f;
            SetAgainstShields(so, 1.2f, 9f);
            so.FindProperty("blockStaminaScale").floatValue = 1.2f;
            SetGuard(so, new Vector3(0.22f, -0.44f, 0.3f), new Vector3(0.15f, 0.9f, 0.4f));
        }

        /// <summary>
        /// Builds bare fists: a jab (thrust) and a hook (swing), short, fast and light. A punch to
        /// the head hurts but does not kill, and blocking with bare arms costs more stamina.
        /// Created once, then left to the Inspector; the model and name are set on every run.
        /// </summary>
        public static WeaponDefinition BuildFists(Material skin)
        {
            M0ArenaBuilder.EnsureFolder(WeaponsFolder);
            M0ArenaBuilder.EnsureFolder(ModelPrefabsFolder);
            WeaponDefinition fists = LoadOrCreate(FistsPath, ConfigureFists);
            Link(fists, BuildFistModel(skin), Vector3.zero, null);
            SetName(fists, "空手");
            SetFlag(fists, "bareHanded", true);
            return fists;
        }

        private static void ConfigureFists(SerializedObject so)
        {
            so.FindProperty("handedness").enumValueIndex = (int)Handedness.OneHanded;
            so.FindProperty("bladeStart").floatValue = 0f;
            so.FindProperty("bladeEnd").floatValue = 0.09f;
            so.FindProperty("bladeRadius").floatValue = 0.06f;
            so.FindProperty("edgeStart").floatValue = 0f; // the whole fist strikes
            so.FindProperty("shaftDamageScale").floatValue = 1f;
            SetSwing(so, windup: 0.18f, release: 0.16f, recovery: 0.26f, damage: 14f);
            so.FindProperty("windupAngle").floatValue = -70f;
            so.FindProperty("followThroughAngle").floatValue = 50f;
            so.FindProperty("reach").floatValue = 0.5f;
            so.FindProperty("referenceSpeed").floatValue = 7f;
            so.FindProperty("speedFactorRange").vector2Value = new Vector2(0.7f, 1.2f);
            SetThrust(so, windup: 0.12f, release: 0.12f, recovery: 0.22f, drawBack: 0f, extension: 0.62f, damage: 10f);
            so.FindProperty("thrustReferenceSpeed").floatValue = 3f;
            so.FindProperty("thrustPreference").floatValue = 0.5f;
            so.FindProperty("couchable").boolValue = false;
            so.FindProperty("headHitKills").boolValue = false;
            so.FindProperty("defendStaminaScale").floatValue = 1.6f;
            SetAgainstShields(so, 0.5f, 0f);
            SetGuard(so, new Vector3(0.17f, -0.19f, 0.36f), new Vector3(-0.1f, 0.3f, 1f));
        }

        /// <summary>A clenched fist: origin at the grip, knuckles towards +Z.</summary>
        private static GameObject BuildFistModel(Material skin)
        {
            var root = new GameObject("WM_Fist");
            try
            {
                GameObject fist = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fist.name = "Fist";
                Object.DestroyImmediate(fist.GetComponent<Collider>());
                fist.transform.SetParent(root.transform, false);
                fist.transform.localPosition = new Vector3(0f, 0f, 0.03f);
                fist.transform.localScale = new Vector3(0.085f, 0.095f, 0.1f);
                fist.GetComponent<MeshRenderer>().sharedMaterial = skin;
                return PrefabUtility.SaveAsPrefabAsset(root, FistModelPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Builds the bow (the limbs' mesh, a drawn string and the nocked arrow) and the arrow it
        /// looses. The definition is created once, then left to the Inspector; the models and name
        /// are set on every run.
        /// </summary>
        public static WeaponDefinition BuildBow(Material wood, Material steel, Material leather, WeaponDefinition sideArm)
        {
            M0ArenaBuilder.EnsureFolder(WeaponsFolder);
            M0ArenaBuilder.EnsureFolder(ModelPrefabsFolder);
            M0ArenaBuilder.EnsureFolder(MaterialsFolder);
            Mesh limbs = ImportMesh(BowModelFolder + "/Bow.obj", readable: true); // its limbs bend
            Material material = BuildMaterial(BowModelFolder, "Bow", MaterialsFolder + "/M_Bow.mat");
            Material cord = PlainMaterial(MaterialsFolder + "/M_BowString.mat", new Color(0.82f, 0.77f, 0.64f));
            Material feather = PlainMaterial(MaterialsFolder + "/M_Fletching.mat", new Color(0.86f, 0.83f, 0.76f));
            Mesh arrowMesh = ArrowMesh();
            var arrowMaterials = new[] { wood, steel, feather };

            WeaponDefinition bow = LoadOrCreate(BowPath, ConfigureBow);
            Link(bow, BuildBowModel("WM_Bow", limbs, material, cord, arrowMesh, arrowMaterials, 0.874f, -0.864f), Vector3.zero, null);
            SetName(bow, "弓");
            var so = new SerializedObject(bow);
            so.FindProperty("isBow").boolValue = true;
            so.FindProperty("quiverPrefab").objectReferenceValue = BuildQuiver(leather, arrowMesh, arrowMaterials);
            so.FindProperty("sideArm").objectReferenceValue = sideArm;
            so.FindProperty("arrowPrefab").objectReferenceValue = BuildArrow(arrowMesh, arrowMaterials);
            so.ApplyModifiedPropertiesWithoutUndo();
            return bow;
        }

        /// <summary>
        /// Builds the hunting bow: drawn and loosed sooner than <paramref name="bow"/>, with a slower,
        /// lighter arrow. It shares that bow's string, arrows and quiver.
        /// </summary>
        public static WeaponDefinition BuildHuntingBow(WeaponDefinition bow) =>
            BuildOtherBow(bow, "HuntingBow", "獵弓", HuntingBowPath, 0.674f, -0.682f, so =>
            {
                so.FindProperty("recoveryTime").floatValue = 0.85f;
                so.FindProperty("drawTime").floatValue = 0.65f;
                so.FindProperty("arrowSpeedRange").vector2Value = new Vector2(20f, 46f);
                so.FindProperty("arrowDamage").floatValue = 30f;
                so.FindProperty("holdStamina").floatValue = 10f;
                so.FindProperty("drawMoveScale").floatValue = 0.65f;
                so.FindProperty("drawStrength").floatValue = 0.85f;
                SetAgainstShields(so, 0.6f, 3f);
            });

        /// <summary>
        /// Builds the heavy war bow (its model: scripts/gen-heavy-bow.py): a faster, harder arrow than
        /// <paramref name="bow"/>'s, for a strong man who has the time to draw it.
        /// </summary>
        public static WeaponDefinition BuildHeavyBow(WeaponDefinition bow) =>
            BuildOtherBow(bow, "HeavyBow", "重型戰弓", HeavyBowPath, 0.742f, -0.742f, so =>
            {
                so.FindProperty("recoveryTime").floatValue = 1.25f;
                so.FindProperty("drawTime").floatValue = 1.35f;
                so.FindProperty("arrowSpeedRange").vector2Value = new Vector2(26f, 62f);
                so.FindProperty("arrowDamage").floatValue = 54f;
                so.FindProperty("steadyTime").floatValue = 1.3f;
                so.FindProperty("holdStamina").floatValue = 19f;
                so.FindProperty("drawMoveScale").floatValue = 0.4f;
                so.FindProperty("drawStrength").floatValue = 1.2f;
                SetAgainstShields(so, 1f, 6f);
            });

        /// <summary>A bow with limbs of its own, and the string, arrows, quiver and side arm of <paramref name="bow"/>.</summary>
        private static WeaponDefinition BuildOtherBow(WeaponDefinition bow, string name, string shownName, string path, float topTip, float bottomTip,
            System.Action<SerializedObject> configure)
        {
            string folder = Root + "/Models/Weapons/" + name;
            Mesh limbs = ImportMesh($"{folder}/{name}.obj", readable: true);
            Material material = BuildMaterial(folder, name, $"{MaterialsFolder}/M_{name}.mat");
            var cord = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/M_BowString.mat");
            Transform arrow = bow.ModelPrefab.GetComponent<Bow>().NockedArrow;
            GameObject model = BuildBowModel("WM_" + name, limbs, material, cord, arrow.GetComponent<MeshFilter>().sharedMesh,
                arrow.GetComponent<MeshRenderer>().sharedMaterials, topTip, bottomTip);

            WeaponDefinition other = LoadOrCreate(path, so =>
            {
                ConfigureBow(so);
                configure(so);
            });
            Link(other, model, Vector3.zero, null);
            SetName(other, shownName);
            var from = new SerializedObject(bow);
            var to = new SerializedObject(other);
            to.FindProperty("isBow").boolValue = true;
            foreach (string shared in new[] { "quiverPrefab", "arrowPrefab", "sideArm" })
            {
                to.FindProperty(shared).objectReferenceValue = from.FindProperty(shared).objectReferenceValue;
            }

            to.ApplyModifiedPropertiesWithoutUndo();
            return other;
        }

        private static void ConfigureBow(SerializedObject so)
        {
            so.FindProperty("handedness").enumValueIndex = (int)Handedness.TwoHanded;
            so.FindProperty("swings").boolValue = false;
            so.FindProperty("canThrust").boolValue = false;
            so.FindProperty("bladeStart").floatValue = 0.1f;
            so.FindProperty("bladeEnd").floatValue = 0.5f;
            so.FindProperty("releaseTime").floatValue = 0.14f;
            so.FindProperty("recoveryTime").floatValue = 1.05f; // taking and nocking the next arrow
            SetAgainstShields(so, 0.8f, 4f);
            SetGuard(so, new Vector3(-0.16f, -0.3f, 0.46f), new Vector3(0.5f, 0.85f, 0.15f));
            SetBodyGuard(so, new Vector3(-0.27f, -0.68f, 0.24f), new Vector3(-0.06f, 0.98f, 0.16f));
        }

        /// <summary>Bow space (see <see cref="Bow"/>): the grip at the origin, limbs along ±Z, the shot along +Y.</summary>
        private static GameObject BuildBowModel(string name, Mesh limbs, Material material, Material cord, Mesh arrowMesh, Material[] arrowMaterials,
            float topTip, float bottomTip)
        {
            var root = new GameObject(name);
            try
            {
                var body = new GameObject("Limbs");
                body.transform.SetParent(root.transform, false);
                MeshFilter filter = body.AddComponent<MeshFilter>();
                filter.sharedMesh = limbs;
                body.AddComponent<MeshRenderer>().sharedMaterial = material;

                var stringObject = new GameObject("String");
                stringObject.transform.SetParent(root.transform, false);
                var line = stringObject.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.positionCount = 3;
                Vector3 top = new Vector3(0f, -0.151f, topTip), bottom = new Vector3(0f, -0.151f, bottomTip);
                line.SetPositions(new[] { top, Bow.NockAt(Bow.BraceHeight), bottom });
                line.widthMultiplier = 0.006f;
                line.numCapVertices = 2;
                line.sharedMaterial = cord;
                line.shadowCastingMode = ShadowCastingMode.Off;

                var arrow = new GameObject("NockedArrow");
                arrow.transform.SetParent(root.transform, false);
                arrow.transform.localPosition = Bow.NockAt(Bow.BraceHeight) + Vector3.up * ArrowLength;
                arrow.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                arrow.AddComponent<MeshFilter>().sharedMesh = arrowMesh;
                arrow.AddComponent<MeshRenderer>().sharedMaterials = arrowMaterials;

                var bow = root.AddComponent<Bow>();
                var so = new SerializedObject(bow);
                so.FindProperty("limbs").objectReferenceValue = filter;
                so.FindProperty("bowString").objectReferenceValue = line;
                so.FindProperty("arrow").objectReferenceValue = arrow.transform;
                so.FindProperty("arrowLength").floatValue = ArrowLength;
                so.FindProperty("topTip").vector3Value = top;
                so.FindProperty("bottomTip").vector3Value = bottom;
                so.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, $"{ModelPrefabsFolder}/{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>A leather tube of arrows: its mouth at the origin, hanging along +Z.</summary>
        private static GameObject BuildQuiver(Material leather, Mesh arrowMesh, Material[] arrowMaterials)
        {
            var root = new GameObject("Quiver");
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = QuiverMesh(arrowMesh);
                root.AddComponent<MeshRenderer>().sharedMaterials = new[] { leather, arrowMaterials[0], arrowMaterials[2] };
                return PrefabUtility.SaveAsPrefabAsset(root, ModelPrefabsFolder + "/Quiver.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// A tube with seven arrows in it, in one piece: hundreds of archers wear one, and an arrow by itself is drawn once
        /// for each of its materials. Submeshes leather, wood, feathers; the heads are down in the tube where nobody sees them.
        /// </summary>
        private static Mesh QuiverMesh(Mesh arrow)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var parts = new[] { new List<int>(), new List<int>(), new List<int>() };

            void Add(int part, Mesh from, int submesh, Matrix4x4 at)
            {
                Vector3[] itsPoints = from.vertices, itsNormals = from.normals;
                Matrix4x4 turned = at.inverse.transpose;
                var taken = new Dictionary<int, int>();
                foreach (int corner in from.GetTriangles(submesh))
                {
                    if (!taken.TryGetValue(corner, out int here))
                    {
                        taken[corner] = here = points.Count;
                        points.Add(at.MultiplyPoint3x4(itsPoints[corner]));
                        normals.Add(turned.MultiplyVector(itsNormals[corner]).normalized);
                    }

                    parts[part].Add(here);
                }
            }

            GameObject tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Add(0, tube.GetComponent<MeshFilter>().sharedMesh, 0, Matrix4x4.TRS(Vector3.forward * 0.36f, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.085f, 0.29f, 0.085f)));
            Object.DestroyImmediate(tube);
            for (int i = 0; i < 7; i++)
            {
                float angle = i * 60f * Mathf.Deg2Rad;
                float out01 = i == 6 ? 0f : 0.024f;
                Matrix4x4 at = Matrix4x4.TRS(new Vector3(Mathf.Cos(angle) * out01, Mathf.Sin(angle) * out01, 0.62f - 0.015f * (i % 3)),
                    Quaternion.Euler(0f, 0f, i * 47f), new Vector3(1f, 1f, 0.8f));
                Add(1, arrow, 0, at);
                Add(2, arrow, 2, at);
            }

            return Kept("QuiverMesh", mesh =>
            {
                mesh.Clear();
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.subMeshCount = parts.Length;
                for (int i = 0; i < parts.Length; i++)
                {
                    mesh.SetTriangles(parts[i], i);
                }
            });
        }

        /// <summary>The arrow in flight, with a faint streak behind it so it can be seen coming.</summary>
        private static Arrow BuildArrow(Mesh mesh, Material[] materials)
        {
            var root = new GameObject("Arrow");
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                root.AddComponent<MeshRenderer>().sharedMaterials = materials;
                var tail = new GameObject("Streak");
                tail.transform.SetParent(root.transform, false);
                tail.transform.localPosition = Vector3.back * ArrowLength;
                var trail = tail.AddComponent<TrailRenderer>();
                trail.time = 0.12f;
                trail.minVertexDistance = 0.1f;
                trail.widthCurve = AnimationCurve.Linear(0f, 0.014f, 1f, 0.002f);
                trail.startColor = new Color(1f, 0.98f, 0.92f, 0.45f);
                trail.endColor = new Color(1f, 0.98f, 0.92f, 0f);
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.sharedMaterial = StreakMaterial();
                var arrow = root.AddComponent<Arrow>();
                var so = new SerializedObject(arrow);
                so.FindProperty("length").floatValue = ArrowLength;
                so.FindProperty("trail").objectReferenceValue = trail;
                so.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, ModelPrefabsFolder + "/Arrow.prefab").GetComponent<Arrow>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Material StreakMaterial()
        {
            string path = MaterialsFolder + "/M_ArrowStreak.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                // The package's own transparent particle material carries the blend settings.
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(ImpactEffectsBuilder.UrpParticleMaterial));
                material.SetTexture("_BaseMap", null);
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        private static Material PlainMaterial(string path, Color color)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.1f);
            material.SetFloat("_Cull", (float)CullMode.Off); // feathers and cord are seen from both sides
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// The arrow: tip at the origin, pointing along +Z; a wooden shaft, a steel head and three
        /// feathers (one submesh each).
        /// </summary>
        private static Mesh ArrowMesh() => Kept("ArrowMesh", mesh => ArrowModel.Fill(mesh, ArrowKind.Plain, ArrowLength));

        /// <summary>A mesh made here, kept beside the prefabs that use it; made anew it stays the same asset.</summary>
        private static Mesh Kept(string name, System.Action<Mesh> fill)
        {
            string path = $"{ModelPrefabsFolder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created)
            {
                mesh = new Mesh { name = name };
            }

            fill(mesh);
            if (created)
            {
                AssetDatabase.CreateAsset(mesh, path);
            }

            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void ConfigureHandAxe(SerializedObject so)
        {
            so.FindProperty("handedness").enumValueIndex = (int)Handedness.OneHanded;
            SetAxeBlade(so, HandAxeScale, radius: 0.05f);
            SetSwing(so, windup: 0.3f, release: 0.2f, recovery: 0.42f, damage: 38f);
            so.FindProperty("axeHead").boolValue = true;
            so.FindProperty("windupAngle").floatValue = -100f;
            so.FindProperty("followThroughAngle").floatValue = 70f;
            so.FindProperty("reach").floatValue = 0.4f;
            so.FindProperty("referenceSpeed").floatValue = 12f;
            so.FindProperty("canThrust").boolValue = false;
            so.FindProperty("blockStaminaScale").floatValue = 1.2f;
            SetAgainstShields(so, 1.6f, 20f);
            so.FindProperty("hooksShield").boolValue = true;
            so.FindProperty("hookStun").floatValue = 0.7f;
            so.FindProperty("risingSwings").boolValue = false;
        }

        private static void ConfigureGreatAxe(SerializedObject so)
        {
            so.FindProperty("handedness").enumValueIndex = (int)Handedness.TwoHanded;
            so.FindProperty("supportGrip").floatValue = 0.3f; // as far apart as the swing clip's hands
            SetAxeBlade(so, GreatAxeScale, radius: 0.07f);
            SetSwing(so, windup: 0.55f, release: 0.3f, recovery: 0.75f, damage: 62f);
            so.FindProperty("axeHead").boolValue = true;
            so.FindProperty("windupAngle").floatValue = -120f;
            so.FindProperty("followThroughAngle").floatValue = 80f;
            so.FindProperty("reach").floatValue = 0.3f;
            so.FindProperty("referenceSpeed").floatValue = 16f;
            so.FindProperty("speedFactorRange").vector2Value = new Vector2(0.75f, 1.3f);
            so.FindProperty("canThrust").boolValue = false;
            so.FindProperty("blockStaminaScale").floatValue = 1.8f;
            SetAgainstShields(so, 2.6f, 40f);
            so.FindProperty("crushesOneHandBlock").boolValue = true;
            SetGuard(so, new Vector3(0.26f, -0.52f, 0.32f), new Vector3(0.2f, 0.8f, 0.55f));
            so.FindProperty("risingSwings").boolValue = false;
            // The long haft turns in the hands as it swings.
            so.FindProperty("haftRoll").floatValue = 120f;
        }

        /// <summary>What it costs to stop it with a shield: the bearer's stamina, and the shield's durability.</summary>
        private static void SetAgainstShields(SerializedObject so, float staminaScale, float damage)
        {
            so.FindProperty("shieldStaminaScale").floatValue = staminaScale;
            so.FindProperty("shieldDamage").floatValue = damage;
        }

        /// <summary>Only the head cuts; the haft hits weakly.</summary>
        private static void SetAxeBlade(SerializedObject so, float scale, float radius)
        {
            so.FindProperty("bladeStart").floatValue = 0.1f;
            so.FindProperty("bladeEnd").floatValue = AxeHeadEnd * scale;
            so.FindProperty("bladeRadius").floatValue = radius;
            so.FindProperty("edgeStart").floatValue = AxeHeadStart * scale;
            so.FindProperty("shaftDamageScale").floatValue = 0.3f;
        }

        /// <summary>Sets a body flag on every run (the assets are otherwise left to the Inspector).</summary>
        private static void SetFlag(WeaponDefinition weapon, string property, bool value)
        {
            var so = new SerializedObject(weapon);
            so.FindProperty(property).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(weapon);
        }

        private static void SetName(WeaponDefinition weapon, string displayName)
        {
            var so = new SerializedObject(weapon);
            so.FindProperty("displayName").stringValue = displayName;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(weapon);
        }

        // The partisan and the banner lance, from the right hand's grip.
        private const float PartisanTip = 2.15f;
        private const float PartisanBladeStart = 1.45f;
        private const float BannerLanceTip = 2.45f;
        private const float BannerLanceHeadStart = 2.0f;

        /// <summary>
        /// Builds the partisan (two hands: a long broad blade that cuts as well as it thrusts) and
        /// the banner lance (two hands: a very long reach, thrusts only). Created once,
        /// then left to the Inspector; models and names are set on every run.
        /// </summary>
        public static void BuildPolearms(out WeaponDefinition partisan, out WeaponDefinition bannerLance)
        {
            partisan = LoadOrCreate(PartisanPath, ConfigurePartisan);
            bannerLance = LoadOrCreate(BannerLancePath, ConfigureBannerLance);
            Link(partisan, BuildModel("Partisan"), Vector3.zero, null);
            Link(bannerLance, BuildModel("BannerLance"), Vector3.zero, null);
            SetName(partisan, "闊刃長槍");
            SetName(bannerLance, "軍旗槍");
            SetFlag(partisan, "piercesOneHandBlock", true);
            SetFlag(bannerLance, "piercesOneHandBlock", true);
        }

        private static void ConfigurePartisan(SerializedObject so)
        {
            ConfigureTwoHand(so);
            so.FindProperty("bladeEnd").floatValue = PartisanTip;
            so.FindProperty("bladeRadius").floatValue = 0.05f;
            so.FindProperty("edgeStart").floatValue = PartisanBladeStart;
            SetSwing(so, windup: 0.46f, release: 0.28f, recovery: 0.55f, damage: 44f);
            SetThrust(so, windup: 0.38f, release: 0.17f, recovery: 0.46f, drawBack: 0f, extension: 0.6f, damage: 48f);
            so.FindProperty("thrustPreference").floatValue = 0.5f;
            so.FindProperty("blockStaminaScale").floatValue = 1.3f;
            SetAgainstShields(so, 1.3f, 12f);
        }

        private static void ConfigureBannerLance(SerializedObject so)
        {
            ConfigureTwoHand(so);
            so.FindProperty("bladeEnd").floatValue = BannerLanceTip;
            so.FindProperty("edgeStart").floatValue = BannerLanceHeadStart;
            SetThrust(so, windup: 0.42f, release: 0.18f, recovery: 0.52f, drawBack: 0f, extension: 0.6f, damage: 50f);
            // Three metres of pole with a flag on it is for thrusting.
            so.FindProperty("swings").boolValue = false;
            so.FindProperty("blockStaminaScale").floatValue = 1.4f;
            SetAgainstShields(so, 1.2f, 10f);
        }

        /// <summary>
        /// The knight's lance: both hands behind its guard, thrusts only. Made for the charge: held level at a
        /// gallop nothing hits harder; on foot it is a slow spear. Created once, then left to the Inspector.
        /// </summary>
        public static WeaponDefinition BuildHolyLance()
        {
            WeaponDefinition lance = LoadOrCreate(HolyLancePath, ConfigureHolyLance);
            Link(lance, BuildModel("HolyLance"), Vector3.zero, null);
            SetName(lance, "聖騎槍");
            return lance;
        }

        private static void ConfigureHolyLance(SerializedObject so)
        {
            ConfigureTwoHand(so);
            so.FindProperty("bladeEnd").floatValue = 2.55f;
            so.FindProperty("edgeStart").floatValue = 2.05f;
            so.FindProperty("supportGrip").floatValue = 0.4f; // the guard begins at 0.5
            SetThrust(so, windup: 0.5f, release: 0.18f, recovery: 0.62f, drawBack: 0f, extension: 0.6f, damage: 45f);
            so.FindProperty("lanceDamage").floatValue = 65f;
            so.FindProperty("swings").boolValue = false;
            so.FindProperty("blockStaminaScale").floatValue = 1.4f;
            SetAgainstShields(so, 1.2f, 10f);
        }

        /// <summary>
        /// The flanged mace: one hand, swings only. What a man with a shield takes against plate; on cloth a sword
        /// does more. Created once, then left to the Inspector.
        /// </summary>
        public static WeaponDefinition BuildMace()
        {
            WeaponDefinition mace = LoadOrCreate(MacePath, ConfigureMace);
            Link(mace, BuildModel("Mace"), Vector3.zero, null);
            SetName(mace, "釘頭錘");
            return mace;
        }

        private static void ConfigureMace(SerializedObject so)
        {
            so.FindProperty("handedness").enumValueIndex = (int)Handedness.OneHanded;
            so.FindProperty("bladeStart").floatValue = 0.1f;
            so.FindProperty("bladeEnd").floatValue = 0.6f;
            so.FindProperty("bladeRadius").floatValue = 0.055f;
            so.FindProperty("edgeStart").floatValue = 0.38f;
            so.FindProperty("shaftDamageScale").floatValue = 0.3f;
            SetSwing(so, windup: 0.36f, release: 0.22f, recovery: 0.46f, damage: 32f);
            so.FindProperty("maceHead").boolValue = true;
            so.FindProperty("windupAngle").floatValue = -100f;
            so.FindProperty("followThroughAngle").floatValue = 70f;
            so.FindProperty("reach").floatValue = 0.4f;
            so.FindProperty("referenceSpeed").floatValue = 12f;
            so.FindProperty("canThrust").boolValue = false;
            so.FindProperty("blockStaminaScale").floatValue = 1.3f;
            SetAgainstShields(so, 1.5f, 12f);
            so.FindProperty("risingSwings").boolValue = false;
        }

        /// <summary>
        /// Builds the weapons and shields that are not in the catalog yet, and puts them at the end of it; the weapons
        /// also at the end of what the player's prefab carries. Everything else stays as it is: a full rebuild would write every file anew.
        /// </summary>
        [MenuItem("Medieval Combat/Add New Weapons")]
        public static void AddNew()
        {
            WeaponCatalog catalog = LoadCatalog();
            WeaponDefinition[] added = new (string id, System.Func<WeaponDefinition> build)[] { ("W_HolyLance", BuildHolyLance), ("W_Mace", BuildMace) }
                .Where(w => catalog.Find(w.id) < 0).Select(w => w.build()).ToArray();
            if (catalog.FindShield("S_IronShield") == 0)
            {
                catalog.SetShields(catalog.Shields.Append(BuildIronShield()).ToArray());
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
                Debug.Log("[WeaponsBuilder] added: S_IronShield");
            }

            if (added.Length == 0)
            {
                Debug.Log("[WeaponsBuilder] no new weapons");
                return;
            }

            catalog.SetWeapons(catalog.Weapons.Concat(added).ToArray());
            EditorUtility.SetDirty(catalog);

            const string player = "Assets/_Project/Prefabs/Player.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(player);
            try
            {
                var input = new SerializedObject(root.GetComponentInChildren<PlayerCombatInput>(true));
                SerializedProperty loadout = input.FindProperty("loadout");
                foreach (WeaponDefinition weapon in added)
                {
                    loadout.arraySize++;
                    loadout.GetArrayElementAtIndex(loadout.arraySize - 1).objectReferenceValue = weapon;
                }

                input.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, player);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[WeaponsBuilder] added: " + string.Join(", ", added.Select(w => w.name)));
        }

        /// <summary>A model prefab WM_{name} from Models/Weapons/{name} at full size.</summary>
        public static GameObject BuildModel(string name)
        {
            M0ArenaBuilder.EnsureFolder(ModelPrefabsFolder);
            M0ArenaBuilder.EnsureFolder(MaterialsFolder);
            string folder = $"{Root}/Models/Weapons/{name}";
            return BuildScaledModel("WM_" + name, ImportMesh($"{folder}/{name}.obj"),
                BuildMaterial(folder, name, $"{MaterialsFolder}/M_{name}.mat"), 1f);
        }

        /// <summary>
        /// A prefab of an attachment-space mesh (long axis +Y, broad face XY, grip at the origin),
        /// turned so the long axis runs along +Z and the broad face along ±Y, like the sword.
        /// </summary>
        private static GameObject BuildScaledModel(string name, Mesh mesh, Material material, float scale)
        {
            var root = new GameObject(name);
            try
            {
                var visual = new GameObject("Mesh");
                visual.transform.SetParent(root.transform, false);
                visual.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.forward);
                visual.transform.localScale = Vector3.one * scale;
                visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                visual.AddComponent<MeshRenderer>().sharedMaterial = material;
                return PrefabUtility.SaveAsPrefabAsset(root, $"{ModelPrefabsFolder}/{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Builds the shields, in menu order. The tall ones cover more and are slower to bash with;
        /// the round ones are quick and cover less. Each definition is created once, then left to
        /// the Inspector; models and names are set on every run.
        /// </summary>
        public static ShieldDefinition[] BuildShields()
        {
            M0ArenaBuilder.EnsureFolder(WeaponsFolder);
            M0ArenaBuilder.EnsureFolder(ModelPrefabsFolder);
            M0ArenaBuilder.EnsureFolder(MaterialsFolder);
            return new[]
            {
                BuildShield("Shield", "鷹徽盾", null),
                BuildShield("PaladinShield", "聖騎士盾", so => TallShield(so, 0.95f)),
                BuildShield("EagleShield", "雙頭鷹盾", so => TallShield(so, 1f)),
                BuildShield("BerserkerShield", "狂戰士盾", RoundShield),
                BuildShield("DragonShield", "龍紋盾", RoundShield),
                BuildShield("LaurelShield", "月桂盾", KiteShield),
                BuildIronShield(),
            };
        }

        private static ShieldDefinition BuildIronShield() => BuildShield("IronShield", "鐵壁盾", IronShield);

        /// <summary>Iron all over: it outlasts every other, but tires whoever holds it, and is slow and hard to bash with.</summary>
        private static void IronShield(SerializedObject so)
        {
            TallShield(so, 0.95f);
            so.FindProperty("metal").boolValue = true;
            so.FindProperty("durability").floatValue = 230f;
            so.FindProperty("blockStaminaCost").floatValue = 14f;
            so.FindProperty("bashWindupTime").floatValue = 0.26f;
            so.FindProperty("bashRecoveryTime").floatValue = 0.68f;
            so.FindProperty("bashStaminaCost").floatValue = 25f;
            so.FindProperty("bashDamage").floatValue = 14f;
        }

        /// <summary>
        /// One shield from Models/Weapons/{name}: its material, a model prefab whose origin is the
        /// hand grip with a trigger collider marked as a <see cref="ShieldFace"/>, and S_{name}.
        /// </summary>
        private static ShieldDefinition BuildShield(string name, string displayName, System.Action<SerializedObject> configure)
        {
            GameObject model = BuildShieldModel(name);
            string path = $"{WeaponsFolder}/S_{name}.asset";
            var shield = AssetDatabase.LoadAssetAtPath<ShieldDefinition>(path);
            bool created = shield == null;
            if (created)
            {
                shield = ScriptableObject.CreateInstance<ShieldDefinition>();
                AssetDatabase.CreateAsset(shield, path);
            }

            var so = new SerializedObject(shield);
            if (created)
            {
                configure?.Invoke(so);
            }

            so.FindProperty("modelPrefab").objectReferenceValue = model;
            so.FindProperty("displayName").stringValue = displayName;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(shield);
            return shield;
        }

        /// <summary>Raised with its rim just below the eyes, whatever its height.</summary>
        private static void RaiseToTheEyes(SerializedObject so, float height)
        {
            foreach (string pose in new[] { "raisedPosition", "bashWindupPosition" })
            {
                SerializedProperty p = so.FindProperty(pose);
                p.vector3Value += Vector3.down * ((height - 0.9f) * 0.5f);
            }
        }

        private static void TallShield(SerializedObject so, float height)
        {
            RaiseToTheEyes(so, height);
            so.FindProperty("blockHalfAngle").floatValue = 85f;
            so.FindProperty("blockStaminaCost").floatValue = 11f;
            so.FindProperty("durability").floatValue = 140f;
            so.FindProperty("bashWindupTime").floatValue = 0.21f;
            so.FindProperty("bashRecoveryTime").floatValue = 0.55f;
        }

        /// <summary>Long and narrow: covers the thighs, but less to the sides.</summary>
        private static void KiteShield(SerializedObject so)
        {
            TallShield(so, 1.05f);
            so.FindProperty("blockHalfAngle").floatValue = 76f;
            so.FindProperty("blockStaminaCost").floatValue = 10f;
            so.FindProperty("durability").floatValue = 110f;
        }

        private static void RoundShield(SerializedObject so)
        {
            RaiseToTheEyes(so, 0.8f);
            so.FindProperty("blockHalfAngle").floatValue = 72f;
            so.FindProperty("blockStaminaCost").floatValue = 12f;
            so.FindProperty("durability").floatValue = 100f;
            so.FindProperty("bashWindupTime").floatValue = 0.15f;
            so.FindProperty("bashRecoveryTime").floatValue = 0.42f;
        }

        /// <summary>The weapons the duel menu offers, in order, and the shields (rewritten on every rebuild).</summary>
        public static WeaponCatalog BuildCatalog(ShieldDefinition[] shields, params WeaponDefinition[] weapons)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<WeaponCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.SetWeapons(weapons);
            catalog.SetShields(shields);
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        public static WeaponCatalog LoadCatalog() => AssetDatabase.LoadAssetAtPath<WeaponCatalog>(CatalogPath);

        /// <summary>Gives an existing weapon its model and display name (set on every rebuild).</summary>
        public static void SetModel(WeaponDefinition weapon, GameObject model, string displayName)
        {
            var so = new SerializedObject(weapon);
            so.FindProperty("modelPrefab").objectReferenceValue = model;
            so.FindProperty("displayName").stringValue = displayName;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(weapon);
        }

        // ------------------------------------------------------------------ definitions

        private static void ConfigureOneHand(SerializedObject so)
        {
            so.FindProperty("displayName").stringValue = "長矛（單手）";
            so.FindProperty("handedness").enumValueIndex = (int)Handedness.OneHanded;
            SetBlade(so, OneHandGrip);
            SetSwing(so, windup: 0.36f, release: 0.26f, recovery: 0.42f, damage: 16f);
            SetThrust(so, windup: 0.34f, release: 0.17f, recovery: 0.42f, drawBack: 0.05f, extension: 0.55f, damage: 38f);
            SetAgainstShields(so, 1f, 7f);
            SetGuard(so, new Vector3(0.26f, -0.32f, 0.22f), new Vector3(-0.05f, 0.1f, 1f));
            SetBodyGuard(so, new Vector3(0.27f, -0.76f, 0.08f), new Vector3(0f, 0.12f, 1f));
            // Held at mid-shaft, a swing sweeps the butt through the wielder's own head and chest.
            so.FindProperty("swings").boolValue = false;
            so.FindProperty("haftRoll").floatValue = 160f;
            so.FindProperty("piercesOneHandBlock").boolValue = true;
        }

        private static void ConfigureTwoHand(SerializedObject so)
        {
            so.FindProperty("displayName").stringValue = "長矛（雙手）";
            so.FindProperty("handedness").enumValueIndex = (int)Handedness.TwoHanded;
            so.FindProperty("supportGrip").floatValue = TwoHandSupport;
            SetBlade(so, TwoHandGrip);
            SetSwing(so, windup: 0.34f, release: 0.24f, recovery: 0.4f, damage: 22f);
            SetThrust(so, windup: 0.3f, release: 0.15f, recovery: 0.36f, drawBack: 0f, extension: 0.6f, damage: 46f);
            SetAgainstShields(so, 1.1f, 9f);
            SetGuard(so, new Vector3(0.2f, -0.36f, 0.02f), new Vector3(-0.12f, 0.12f, 1f));
            // The right hand hangs by the hip, a little behind it, and the shaft runs forward and
            // across the body (left side leading), as a spearman stands: so the left hand, 0.45 m
            // up the shaft, is within reach in front of the belly. Pointed straight ahead from
            // the hip, the left hand could not get there and the whole spear went up to the chest.
            SetBodyGuard(so, new Vector3(0.2f, -0.64f, -0.1f), new Vector3(-0.5f, 0.15f, 1f));
            // A round shaft: the hands turn round it as it swings across.
            so.FindProperty("haftRoll").floatValue = 160f;
            so.FindProperty("piercesOneHandBlock").boolValue = true;
        }

        /// <summary>The hit capsule runs from just ahead of the hand to the tip; only the head cuts.</summary>
        private static void SetBlade(SerializedObject so, float grip)
        {
            so.FindProperty("bladeStart").floatValue = 0.1f;
            so.FindProperty("bladeEnd").floatValue = SpearLength - grip;
            so.FindProperty("bladeRadius").floatValue = 0.04f;
            so.FindProperty("edgeStart").floatValue = SpearHeadStart - grip;
            so.FindProperty("shaftDamageScale").floatValue = 0.3f;
        }

        private static void SetSwing(SerializedObject so, float windup, float release, float recovery, float damage)
        {
            so.FindProperty("windupTime").floatValue = windup;
            so.FindProperty("releaseTime").floatValue = release;
            so.FindProperty("recoveryTime").floatValue = recovery;
            so.FindProperty("windupAngle").floatValue = -80f;
            so.FindProperty("followThroughAngle").floatValue = 60f;
            so.FindProperty("reach").floatValue = 0.3f;
            so.FindProperty("cutDamage").floatValue = damage;
        }

        private static void SetThrust(SerializedObject so, float windup, float release, float recovery, float drawBack,
            float extension, float damage)
        {
            so.FindProperty("canThrust").boolValue = true;
            so.FindProperty("thrustWindupTime").floatValue = windup;
            so.FindProperty("thrustReleaseTime").floatValue = release;
            so.FindProperty("thrustRecoveryTime").floatValue = recovery;
            so.FindProperty("thrustDrawBack").floatValue = drawBack;
            so.FindProperty("thrustExtension").floatValue = extension;
            so.FindProperty("thrustDamage").floatValue = damage;
            so.FindProperty("thrustPreference").floatValue = 0.7f;
            so.FindProperty("couchable").boolValue = true;
        }

        /// <summary>A visible body rests the spear in the right hand at the waist, point forward.</summary>
        private static void SetBodyGuard(SerializedObject so, Vector3 grip, Vector3 direction)
        {
            so.FindProperty("overrideBodyGuard").boolValue = true;
            so.FindProperty("bodyGuardGripPosition").vector3Value = grip;
            so.FindProperty("bodyGuardBladeDirection").vector3Value = direction;
        }

        private static void SetGuard(SerializedObject so, Vector3 grip, Vector3 direction)
        {
            so.FindProperty("overrideGuard").boolValue = true;
            so.FindProperty("guardGripPosition").vector3Value = grip;
            so.FindProperty("guardBladeDirection").vector3Value = direction;
        }

        private static WeaponDefinition LoadOrCreate(string path, System.Action<SerializedObject> configure)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
            if (weapon != null)
            {
                return weapon;
            }

            weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
            AssetDatabase.CreateAsset(weapon, path);
            var so = new SerializedObject(weapon);
            configure(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(weapon);
            return weapon;
        }

        private static void Link(WeaponDefinition weapon, GameObject model, Vector3 modelOffset, WeaponDefinition alternate)
        {
            var so = new SerializedObject(weapon);
            so.FindProperty("modelPrefab").objectReferenceValue = model;
            so.FindProperty("modelOffset").vector3Value = modelOffset;
            so.FindProperty("alternateGrip").objectReferenceValue = alternate;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(weapon);
        }

        // ------------------------------------------------------------------ model

        /// <summary>Model prefab with its origin at the butt and the shaft along +Z.</summary>
        private static GameObject BuildSpearModel()
        {
            string objPath = SpearModelFolder + "/Spear.obj";

            Mesh mesh = ImportMesh(objPath);
            Material material = BuildMaterial(SpearModelFolder, "Spear", MaterialsFolder + "/M_Spear.mat");
            var root = new GameObject("WM_Spear");
            try
            {
                var visual = new GameObject("Mesh");
                visual.transform.SetParent(root.transform, false);
                visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // model +Y (shaft) → +Z
                visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                visual.AddComponent<MeshRenderer>().sharedMaterial = material;
                return PrefabUtility.SaveAsPrefabAsset(root, SpearModelPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Model prefab with its origin at the hand grip and the face towards +Z.</summary>
        private static GameObject BuildShieldModel(string name)
        {
            string folder = $"{Root}/Models/Weapons/{name}";
            Mesh mesh = ImportMesh($"{folder}/{name}.obj", readable: true); // its back is measured, to be held off the body
            Material material = BuildMaterial(folder, name, $"{MaterialsFolder}/M_{name}.mat");
            var root = new GameObject("SM_" + name);
            try
            {
                var visual = new GameObject("Mesh");
                visual.transform.SetParent(root.transform, false);
                visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                visual.AddComponent<MeshRenderer>().sharedMaterial = material;

                // What blades strike: a box around the board, a little thicker than its curve.
                var face = new GameObject("Face");
                face.transform.SetParent(root.transform, false);
                var box = face.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = mesh.bounds.center;
                box.size = mesh.bounds.size + new Vector3(0.02f, 0.02f, 0.04f);
                face.AddComponent<ShieldFace>();
                return PrefabUtility.SaveAsPrefabAsset(root, $"{ModelPrefabsFolder}/SM_{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>The mesh of an OBJ imported without materials (the prefab gets its own).</summary>
        private static Mesh ImportMesh(string objPath, bool readable = false)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(objPath);
            if (importer != null && (importer.materialImportMode != ModelImporterMaterialImportMode.None || (readable && !importer.isReadable)))
            {
                importer.isReadable |= readable;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }

            SimplerMeshes.MakeFor(objPath);
            Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(objPath).OfType<Mesh>().FirstOrDefault();
            if (mesh == null)
            {
                throw new System.InvalidOperationException($"No mesh in {objPath}");
            }

            return mesh;
        }

        /// <summary>URP Lit from {name}_BaseColor / _Normal / _MetallicSmoothness PNGs in a folder.</summary>
        private static Material BuildMaterial(string folder, string name, string path)
        {
            Texture2D baseColor = ImportTexture($"{folder}/{name}_BaseColor.png", TextureImporterType.Default, sRGB: true);
            Texture2D normal = ImportTexture($"{folder}/{name}_Normal.png", TextureImporterType.NormalMap, sRGB: false);
            Texture2D metallic = ImportTexture($"{folder}/{name}_MetallicSmoothness.png", TextureImporterType.Default, sRGB: false);

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", baseColor);
            material.SetTexture("_BumpMap", normal);
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", metallic);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Smoothness", 1f); // scales the map's alpha
            material.SetFloat("_Cull", (float)CullMode.Off); // the source material is double-sided
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D ImportTexture(string path, TextureImporterType type, bool sRGB)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            int width = 0, height = 0;
            importer?.GetSourceTextureWidthAndHeight(out width, out height);
            int size = Mathf.Max(width, height) > 1024 ? 2048 : 1024; // an atlas of several maps keeps their size
            if (importer != null && (importer.textureType != type || importer.sRGBTexture != sRGB || importer.maxTextureSize != size))
            {
                importer.textureType = type;
                importer.sRGBTexture = sRGB;
                importer.maxTextureSize = size;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
