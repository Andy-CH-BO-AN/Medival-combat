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
        public const string ShieldPath = WeaponsFolder + "/S_Shield.asset";
        public const string ShieldModelPrefabPath = ModelPrefabsFolder + "/SM_Shield.prefab";
        private const string ShieldModelFolder = Root + "/Models/Weapons/Shield";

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
            return oneHand;
        }

        // The axe mesh (grip at the origin, 1.6 m overall, head from 0.70 m to 1.36 m) at two sizes.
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
            Link(greatAxe, BuildScaledModel("WM_GreatAxe", mesh, material, GreatAxeScale), Vector3.zero, null);
            SetName(handAxe, "手斧");
            SetName(greatAxe, "大斧");
            SetFlag(greatAxe, "rightHandOnSupportGrip", true);
            // Too heavy for the arms alone: a body raises it overhead and drops its weight with it.
            SetFlag(greatAxe, "wholeBodySwing", true);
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
            so.FindProperty("parryWindowScale").floatValue = 1.5f;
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
            so.FindProperty("headHitKills").boolValue = false;
            so.FindProperty("defendStaminaScale").floatValue = 1.6f;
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

        private static void ConfigureHandAxe(SerializedObject so)
        {
            so.FindProperty("handedness").enumValueIndex = (int)Handedness.OneHanded;
            SetAxeBlade(so, HandAxeScale, radius: 0.05f);
            SetSwing(so, windup: 0.3f, release: 0.2f, recovery: 0.42f, damage: 38f);
            so.FindProperty("windupAngle").floatValue = -100f;
            so.FindProperty("followThroughAngle").floatValue = 70f;
            so.FindProperty("reach").floatValue = 0.4f;
            so.FindProperty("referenceSpeed").floatValue = 12f;
            so.FindProperty("canThrust").boolValue = false;
            so.FindProperty("blockStaminaScale").floatValue = 1.2f;
            so.FindProperty("shieldStaminaScale").floatValue = 2f;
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
            so.FindProperty("windupAngle").floatValue = -120f;
            so.FindProperty("followThroughAngle").floatValue = 80f;
            so.FindProperty("reach").floatValue = 0.3f;
            so.FindProperty("referenceSpeed").floatValue = 16f;
            so.FindProperty("speedFactorRange").vector2Value = new Vector2(0.75f, 1.3f);
            so.FindProperty("canThrust").boolValue = false;
            so.FindProperty("blockStaminaScale").floatValue = 1.8f;
            so.FindProperty("shieldStaminaScale").floatValue = 1.8f;
            SetGuard(so, new Vector3(0.26f, -0.52f, 0.32f), new Vector3(0.2f, 0.8f, 0.55f));
            so.FindProperty("risingSwings").boolValue = false;
            // The long haft turns in the hands as it swings.
            so.FindProperty("haftRoll").floatValue = 120f;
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
        /// Builds the shield: its material, a model prefab whose origin is the hand grip with a
        /// trigger collider marked as a <see cref="ShieldFace"/>, and the definition (created once,
        /// then left to the Inspector; the model and name are set on every run).
        /// </summary>
        public static ShieldDefinition BuildShield()
        {
            M0ArenaBuilder.EnsureFolder(WeaponsFolder);
            M0ArenaBuilder.EnsureFolder(ModelPrefabsFolder);
            M0ArenaBuilder.EnsureFolder(MaterialsFolder);

            GameObject model = BuildShieldModel();
            var shield = AssetDatabase.LoadAssetAtPath<ShieldDefinition>(ShieldPath);
            if (shield == null)
            {
                shield = ScriptableObject.CreateInstance<ShieldDefinition>();
                AssetDatabase.CreateAsset(shield, ShieldPath);
            }

            var so = new SerializedObject(shield);
            so.FindProperty("modelPrefab").objectReferenceValue = model;
            so.FindProperty("displayName").stringValue = "盾牌";
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(shield);
            return shield;
        }

        /// <summary>The weapons the duel menu offers, in order, and the shield (rewritten on every rebuild).</summary>
        public static WeaponCatalog BuildCatalog(ShieldDefinition shield, params WeaponDefinition[] weapons)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<WeaponCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.SetWeapons(weapons);
            catalog.SetShield(shield);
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
            SetGuard(so, new Vector3(0.26f, -0.32f, 0.22f), new Vector3(-0.05f, 0.1f, 1f));
            SetBodyGuard(so, new Vector3(0.27f, -0.76f, 0.08f), new Vector3(0f, 0.12f, 1f));
            // Held at mid-shaft, a swing sweeps the butt through the wielder's own head and chest.
            so.FindProperty("swings").boolValue = false;
            so.FindProperty("haftRoll").floatValue = 160f;
        }

        private static void ConfigureTwoHand(SerializedObject so)
        {
            so.FindProperty("displayName").stringValue = "長矛（雙手）";
            so.FindProperty("handedness").enumValueIndex = (int)Handedness.TwoHanded;
            so.FindProperty("supportGrip").floatValue = TwoHandSupport;
            SetBlade(so, TwoHandGrip);
            SetSwing(so, windup: 0.34f, release: 0.24f, recovery: 0.4f, damage: 22f);
            SetThrust(so, windup: 0.3f, release: 0.15f, recovery: 0.36f, drawBack: 0f, extension: 0.6f, damage: 46f);
            SetGuard(so, new Vector3(0.2f, -0.36f, 0.02f), new Vector3(-0.12f, 0.12f, 1f));
            // The right hand hangs by the hip, a little behind it, and the shaft runs forward and
            // across the body (left side leading), as a spearman stands: so the left hand, 0.45 m
            // up the shaft, is within reach in front of the belly. Pointed straight ahead from
            // the hip, the left hand could not get there and the whole spear went up to the chest.
            SetBodyGuard(so, new Vector3(0.2f, -0.64f, -0.1f), new Vector3(-0.5f, 0.15f, 1f));
            // A round shaft: the hands turn round it as it swings across.
            so.FindProperty("haftRoll").floatValue = 160f;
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
        private static GameObject BuildShieldModel()
        {
            Mesh mesh = ImportMesh(ShieldModelFolder + "/Shield.obj");
            Material material = BuildMaterial(ShieldModelFolder, "Shield", MaterialsFolder + "/M_Shield.mat");
            var root = new GameObject("SM_Shield");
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
                return PrefabUtility.SaveAsPrefabAsset(root, ShieldModelPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>The mesh of an OBJ imported without materials (the prefab gets its own).</summary>
        private static Mesh ImportMesh(string objPath)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(objPath);
            if (importer != null && importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }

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
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D ImportTexture(string path, TextureImporterType type, bool sRGB)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null && (importer.textureType != type || importer.sRGBTexture != sRGB || importer.maxTextureSize != 1024))
            {
                importer.textureType = type;
                importer.sRGBTexture = sRGB;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
