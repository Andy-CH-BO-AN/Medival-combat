using System.Collections.Generic;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using MedievalCombat.Mounts;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Hangs the weapons and shields beside the milestone and puts every mount in the stable, from
    /// <see cref="TrainingLayout"/>. The timbers they hang and stand in are <see cref="TrainingGround"/>'s.
    /// Play then takes gear the way the lobby armoury does.
    /// </summary>
    public static class TrainingYardBuilder
    {
        private const float WeaponsHeight = 1.4f;

        public static void Build(Scene scene)
        {
            WeaponCatalog weapons = WeaponsBuilder.LoadCatalog();
            MountRoster roster = MountsBuilder.LoadRoster();
            Material wood = Load<Material>("Assets/_Project/Materials/M_Wood.mat");

            var root = new GameObject("Yard").transform;
            BuildWeapons(root, weapons, wood);
            BuildShields(root, weapons, wood);
            BuildMounts(root, scene, roster);
        }

        private static void BuildWeapons(Transform parent, WeaponCatalog weapons, Material wood)
        {
            Vector3 at = TrainingLayout.WeaponRackAt;
            Transform rack = Stand(parent, "Weapon rack", at);
            List<List<int>> kinds = Kinds(weapons);
            var models = new List<GameObject>();
            var turned = new List<Quaternion>();
            var boxes = new List<Bounds>();
            var widths = new List<float>();
            foreach (List<int> grips in kinds)
            {
                WeaponDefinition weapon = weapons.Get(grips[0]);
                GameObject model = weapon.IsBareHanded || weapon.ModelPrefab == null ? null : Lobby.Display.Copy(weapon.ModelPrefab, rack);
                Bounds box = model != null ? Lobby.Display.BoundsOf(model) : new Bounds(Vector3.zero, new Vector3(0.05f, 0.3f, 0.5f));
                bool flat = box.size.y >= box.size.x;
                models.Add(model);
                boxes.Add(box);
                turned.Add(Quaternion.LookRotation(Vector3.up, flat ? Vector3.right : Vector3.forward));
                widths.Add(Mathf.Max(0.42f, Mathf.Max(box.size.x, box.size.y) + 0.18f));
            }

            float[] places = Armoury.InARow(widths, out float width);
            for (int i = 0; i < kinds.Count; i++)
            {
                float length = boxes[i].size.z;
                float middle = Mathf.Max(0.14f + length * 0.5f, WeaponsHeight - 0.05f);
                if (models[i] != null)
                {
                    float depth = Mathf.Min(boxes[i].size.x, boxes[i].size.y) * 0.5f;
                    models[i].transform.SetLocalPositionAndRotation(
                        new Vector3(places[i], middle, depth + 0.03f) - turned[i] * boxes[i].center, turned[i]);
                }

                BindWeapon(rack, weapons.Get(kinds[i][0]).DisplayName, kinds[i], models[i],
                    rack.TransformPoint(new Vector3(places[i], WeaponsHeight, 0.1f)));
            }

            Frame(rack, new Vector3(width + 0.3f, 1.8f, 0.36f), wood);
        }

        private static void BuildShields(Transform parent, WeaponCatalog weapons, Material wood)
        {
            Vector3 at = TrainingLayout.ShieldRackAt;
            Transform rack = Stand(parent, "Shield rack", at);
            int count = weapons.Shields.Count, columns = (count + 1) / 2;
            var models = new GameObject[count];
            var boxes = new Bounds[count];
            var widths = new float[columns];
            float tallest = 0f;
            for (int i = 0; i < count; i++)
            {
                GameObject prefab = weapons.Shields[i].ModelPrefab;
                models[i] = prefab != null ? Lobby.Display.Copy(prefab, rack) : null;
                boxes[i] = models[i] != null ? Lobby.Display.BoundsOf(models[i]) : new Bounds(Vector3.zero, Vector3.one * 0.6f);
                widths[i % columns] = Mathf.Max(widths[i % columns], boxes[i].size.x + 0.14f);
                tallest = Mathf.Max(tallest, boxes[i].size.y);
            }

            float[] places = Armoury.InARow(widths, out float width);
            for (int row = 0; row < 2; row++)
            {
                float height = 0.2f + (1.5f - row) * (tallest + 0.1f);
                for (int i = row * columns; i < Mathf.Min(count, (row + 1) * columns); i++)
                {
                    float x = places[i % columns];
                    if (models[i] != null)
                    {
                        Bounds box = boxes[i];
                        models[i].transform.localPosition = new Vector3(x - box.center.x, height - box.center.y, 0.02f - box.min.z);
                    }

                    BindShield(rack, weapons.Shields[i].DisplayName, i + 1, models[i],
                        rack.TransformPoint(new Vector3(x, height, 0.1f)));
                }
            }

            Frame(rack, new Vector3(width + 0.3f, 0.3f + 2f * (tallest + 0.1f), 0.3f), wood);
        }

        private static void BuildMounts(Transform parent, Scene scene, MountRoster roster)
        {
            var paddock = new GameObject("Paddock").transform;
            paddock.SetParent(parent, false);
            int count = Mathf.Min(TrainingLayout.MountCount, roster.Count);
            if (count < TrainingLayout.MountCount)
            {
                throw new System.InvalidOperationException($"[TrainingYardBuilder] roster has {roster.Count} mounts, need {TrainingLayout.MountCount}");
            }

            for (int i = 0; i < count; i++)
            {
                Vector3 stall = TrainingLayout.MountStallAt(i, count);
                Mount prefab = roster.Prefab(i + 1);
                if (prefab == null)
                {
                    throw new System.InvalidOperationException($"[TrainingYardBuilder] missing mount {i + 1}");
                }

                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, scene);
                go.name = roster.Name(i + 1);
                go.transform.SetParent(paddock, true);
                go.transform.SetPositionAndRotation(stall, Quaternion.Euler(0f, TrainingLayout.MountStallYaw, 0f));
                var home = go.AddComponent<TrainingMountHome>();
                home.Configure(stall, TrainingLayout.MountStallYaw);
            }
        }

        private static List<List<int>> Kinds(WeaponCatalog weapons)
        {
            var kinds = new List<List<int>>();
            var done = new HashSet<int>();
            for (int i = 0; i < weapons.Count; i++)
            {
                if (!done.Add(i))
                {
                    continue;
                }

                var grips = new List<int> { i };
                WeaponDefinition other = weapons.Get(i).AlternateGrip;
                int at = other != null ? weapons.IndexOf(other) : -1;
                if (at >= 0 && done.Add(at))
                {
                    grips.Add(at);
                }

                kinds.Add(grips);
            }

            return kinds;
        }

        private static Transform Stand(Transform parent, string name, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, TrainingLayout.FaceSpawn(at));
            return go.transform;
        }

        private static void BindWeapon(Transform rack, string name, List<int> grips, GameObject model, Vector3 point)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rack, false);
            go.AddComponent<WeaponSlot>();
            var bind = go.AddComponent<TrainingSlotBind>();
            bind.shield = false;
            bind.grips = grips.ToArray();
            bind.model = model;
            bind.point = point;
        }

        private static void BindShield(Transform rack, string name, int number, GameObject model, Vector3 point)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rack, false);
            go.AddComponent<ShieldSlot>();
            var bind = go.AddComponent<TrainingSlotBind>();
            bind.shield = true;
            bind.shieldNumber = number;
            bind.model = model;
            bind.point = point;
        }

        /// <summary>A rack's size, solid and unseen: <see cref="TrainingGround"/> builds the timbers to it.</summary>
        private static void Frame(Transform rack, Vector3 size, Material wood)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Frame";
            go.transform.SetParent(rack, false);
            go.transform.localPosition = Vector3.up * (size.y * 0.5f);
            go.transform.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = wood;
            renderer.enabled = false;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new System.InvalidOperationException($"[TrainingYardBuilder] missing {path}");
            }

            return asset;
        }
    }
}
