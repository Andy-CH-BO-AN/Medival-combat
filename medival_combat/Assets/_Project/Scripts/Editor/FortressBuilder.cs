using System;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEditor;
using UnityEngine;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Puts the fortress (<see cref="Fortress"/>) into the open scene, with the materials of the
    /// medieval town, spruce boughs of its own, and the garrison's looks and arms.
    /// </summary>
    public static class FortressBuilder
    {
        private const string FirePath = "Assets/_Project/Materials/M_FX_Additive.mat";
        private const string HorsePath = "Assets/_Project/Prefabs/Mounts/Horse.prefab";
        private const string ArmouredHorsePath = "Assets/_Project/Prefabs/Mounts/ArmouredHorse.prefab";
        private const string VillagersFolder = "Assets/_Project/Prefabs/Villagers";
        private const string WeaponsFolder = "Assets/_Project/Data/Weapons";
        private const string WeaponPrefabsFolder = "Assets/_Project/Prefabs/Weapons";

        private static readonly string[] Soldiers = { "VarangianCaptain", "NordicWarrior", "DragonOathguard", "VikingInfantry", "ByzantineCataphract" };
        private static readonly string[] Servants = { "VillagerMan", "VillagerMan_B", "VillagerWoman_B" };
        private static readonly string[] WallShields = { "SM_Shield", "SM_PaladinShield", "SM_EagleShield", "SM_LaurelShield", "SM_DragonShield", "SM_BerserkerShield" };
        private static readonly string[] RackSwords = { "WM_ArmingSword", "WM_HandAxe", "WM_Longsword", "WM_GreatAxe" };
        private static readonly string[] RackSpears = { "WM_Spear", "WM_Partisan" };
        private static readonly (string weapon, string shield)[] Arms =
        {
            ("W_Partisan", null), ("W_ArmingSword", "S_Shield"), ("W_Partisan", null), ("W_Spear_OneHand", "S_Shield"), ("W_ArmingSword", "S_PaladinShield"),
        };
        private static readonly (string weapon, string shield)[] CavalryArms =
        {
            ("W_BannerLance", "S_PaladinShield"), ("W_ArmingSword", "S_Shield"), ("W_Spear_OneHand", "S_PaladinShield"),
        };

        public static Fortress Build(Transform root, bool forDuels = false)
        {
            var kit = new Fortress.Kit
            {
                boughs = MedievalTownBuilder.SpruceBoughs(),
                fire = Load<Material>(FirePath),
                horse = Load<GameObject>(HorsePath),
                armouredHorse = Load<GameObject>(ArmouredHorsePath),
                soldiers = Array.ConvertAll(Soldiers, name => Load<GameObject>($"{SoldiersBuilder.PrefabsFolder}/Soldier_{name}.prefab")),
                arms = Array.ConvertAll(Arms, pair => new Fortress.Arms
                {
                    weapon = Load<WeaponDefinition>($"{WeaponsFolder}/{pair.weapon}.asset"),
                    shield = pair.shield != null ? Load<ShieldDefinition>($"{WeaponsFolder}/{pair.shield}.asset") : null,
                }),
                bows = new[]
                {
                    Load<WeaponDefinition>($"{WeaponsFolder}/W_Bow.asset"),
                    Load<WeaponDefinition>($"{WeaponsFolder}/W_HuntingBow.asset"),
                },
                cavalryArms = Array.ConvertAll(CavalryArms, pair => new Fortress.Arms
                {
                    weapon = Load<WeaponDefinition>($"{WeaponsFolder}/{pair.weapon}.asset"),
                    shield = pair.shield != null ? Load<ShieldDefinition>($"{WeaponsFolder}/{pair.shield}.asset") : null,
                }),
                servants = Array.ConvertAll(Servants, name => Load<GameObject>($"{VillagersFolder}/{name}.prefab")),
                fists = Load<WeaponDefinition>($"{WeaponsFolder}/W_Fists.asset"),
                wallShields = Array.ConvertAll(WallShields, name => Load<GameObject>($"{WeaponPrefabsFolder}/{name}.prefab")),
                rackSwords = Array.ConvertAll(RackSwords, name => Load<GameObject>($"{WeaponPrefabsFolder}/{name}.prefab")),
                rackSpears = Array.ConvertAll(RackSpears, name => Load<GameObject>($"{WeaponPrefabsFolder}/{name}.prefab")),
                arrow = Load<GameObject>($"{WeaponPrefabsFolder}/Arrow.prefab"),
            };

            var fortress = root.gameObject.AddComponent<Fortress>();
            fortress.Configure(MedievalTownBuilder.Parts(), MedievalTownBuilder.PlantMaterials(), MedievalTownBuilder.Smoke(), kit, forDuels);
            AssetDatabase.SaveAssets();
            return fortress;
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new InvalidOperationException($"[FortressBuilder] missing {path} (git lfs pull, or Build All Scenes first)");
        }
    }
}
