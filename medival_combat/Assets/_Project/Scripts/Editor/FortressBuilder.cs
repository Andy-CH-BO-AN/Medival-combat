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
        private const string VillagersFolder = "Assets/_Project/Prefabs/Villagers";
        private const string WeaponsFolder = "Assets/_Project/Data/Weapons";

        private static readonly string[] Soldiers = { "VarangianCaptain", "NordicWarrior", "DragonOathguard", "VikingInfantry", "ByzantineCataphract" };
        private static readonly string[] Servants = { "VillagerMan", "VillagerMan_B", "VillagerWoman_B" };
        private static readonly (string weapon, string shield)[] Arms =
        {
            ("W_Partisan", null), ("W_ArmingSword", "S_Shield"), ("W_Partisan", null), ("W_Spear_OneHand", "S_Shield"), ("W_ArmingSword", "S_PaladinShield"),
        };

        public static Fortress Build(Transform root)
        {
            var kit = new Fortress.Kit
            {
                boughs = MedievalTownBuilder.SpruceBoughs(),
                fire = Load<Material>(FirePath),
                horse = Load<GameObject>(HorsePath),
                soldiers = Array.ConvertAll(Soldiers, name => Load<GameObject>($"{SoldiersBuilder.PrefabsFolder}/Soldier_{name}.prefab")),
                arms = Array.ConvertAll(Arms, pair => new Fortress.Arms
                {
                    weapon = Load<WeaponDefinition>($"{WeaponsFolder}/{pair.weapon}.asset"),
                    shield = pair.shield != null ? Load<ShieldDefinition>($"{WeaponsFolder}/{pair.shield}.asset") : null,
                }),
                servants = Array.ConvertAll(Servants, name => Load<GameObject>($"{VillagersFolder}/{name}.prefab")),
                fists = Load<WeaponDefinition>($"{WeaponsFolder}/W_Fists.asset"),
            };

            var fortress = root.gameObject.AddComponent<Fortress>();
            fortress.Configure(MedievalTownBuilder.Parts(), MedievalTownBuilder.PlantMaterials(), MedievalTownBuilder.Smoke(), kit);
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
