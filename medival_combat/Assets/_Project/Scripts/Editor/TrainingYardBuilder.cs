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
    /// Places the weapon and shield racks beside the 0 m stone, and the wooden paddock with
    /// every mount, from <see cref="TrainingLayout"/>. Play then takes gear the way the lobby
    /// armoury does.
    /// </summary>
    public static class TrainingYardBuilder
    {
        private const float WeaponsHeight = 1.4f;

        public static void Build(Scene scene)
        {
            WeaponCatalog weapons = WeaponsBuilder.LoadCatalog();
            MountRoster roster = MountsBuilder.LoadRoster();
            Material wood = Load<Material>("Assets/_Project/Materials/M_Wood.mat");
            Material cloth = Load<Material>("Assets/_Project/Materials/Colosseum/M_Col_RedCloth.mat");

            var root = new GameObject("Yard").transform;
            BuildWeapons(root, weapons, wood, cloth);
            BuildShields(root, weapons, wood);
            BuildPaddock(root, scene, roster, wood);
        }

        private static void BuildWeapons(Transform parent, WeaponCatalog weapons, Material wood, Material cloth)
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
                else
                {
                    Solid(PrimitiveType.Cube, "Bandage", rack, new Vector3(places[i] - 0.05f, WeaponsHeight - 0.02f, 0.05f),
                        new Vector3(0.06f, 0.5f, 0.03f), cloth);
                    Solid(PrimitiveType.Cube, "Bandage", rack, new Vector3(places[i] + 0.05f, WeaponsHeight - 0.1f, 0.05f),
                        new Vector3(0.06f, 0.66f, 0.03f), cloth);
                }

                foreach (float side in new[] { -0.07f, 0.07f })
                {
                    Solid(PrimitiveType.Cube, "Peg", rack, new Vector3(places[i] + side, WeaponsHeight + 0.12f, 0.05f),
                        new Vector3(0.025f, 0.025f, 0.14f), wood);
                }

                BindWeapon(rack, weapons.Get(kinds[i][0]).DisplayName, kinds[i], models[i],
                    rack.TransformPoint(new Vector3(places[i], WeaponsHeight, 0.1f)));
            }

            foreach (float height in new[] { 0.7f, WeaponsHeight + 0.12f })
            {
                Solid(PrimitiveType.Cube, "Bar", rack, new Vector3(0f, height, -0.06f), new Vector3(width + 0.3f, 0.12f, 0.07f), wood);
            }

            Solid(PrimitiveType.Cube, "Sill", rack, new Vector3(0f, 0.07f, 0.08f), new Vector3(width + 0.3f, 0.1f, 0.42f), wood);
            Posts(rack, wood, width, 1.85f);
            Solid(PrimitiveType.Cube, "Frame", rack, new Vector3(0f, 0.9f, 0f), new Vector3(width + 0.3f, 1.8f, 0.36f), wood)
                .GetComponent<MeshRenderer>().enabled = false;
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
                Solid(PrimitiveType.Cube, "Bar", rack, new Vector3(0f, height, -0.06f), new Vector3(width + 0.3f, 0.12f, 0.07f), wood);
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

            float top = 0.3f + 2f * (tallest + 0.1f);
            Posts(rack, wood, width, top);
            Solid(PrimitiveType.Cube, "Frame", rack, new Vector3(0f, top * 0.5f, 0f), new Vector3(width + 0.3f, top, 0.3f), wood)
                .GetComponent<MeshRenderer>().enabled = false;
        }

        private static void BuildPaddock(Transform parent, Scene scene, MountRoster roster, Material wood)
        {
            var paddock = new GameObject("Paddock").transform;
            paddock.SetParent(parent, false);
            int count = Mathf.Min(TrainingLayout.MountCount, roster.Count);
            if (count < TrainingLayout.MountCount)
            {
                throw new System.InvalidOperationException($"[TrainingYardBuilder] roster has {roster.Count} mounts, need {TrainingLayout.MountCount}");
            }

            float half = (count - 1) * 0.5f * TrainingLayout.StallWidth;
            float length = count * TrainingLayout.StallWidth;
            float midZ = TrainingLayout.MountStalls.z;
            float stallX = TrainingLayout.MountStalls.x;
            float railX = stallX + TrainingLayout.PaddockRail;
            float backX = stallX - TrainingLayout.PaddockBack;
            float z0 = midZ - half - TrainingLayout.PaddockSide;
            float z1 = midZ + half + TrainingLayout.PaddockSide;

            Fence(paddock, wood, backX, z0, backX, z1);
            Fence(paddock, wood, backX, z0, railX, z0);
            Fence(paddock, wood, backX, z1, railX, z1);
            // Tying rail on the spawn side, with a gap in the middle so a rider can lead a mount out.
            float gap = 2.4f;
            Fence(paddock, wood, railX, z0, railX, midZ - gap * 0.5f);
            Fence(paddock, wood, railX, midZ + gap * 0.5f, railX, z1);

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

                Vector3 post = TrainingLayout.OnGround(railX, stall.z);
                Solid(PrimitiveType.Cube, "StallPost", paddock, post + Vector3.up * 0.52f, new Vector3(0.13f, 1.04f, 0.13f), wood);
            }

            Vector3 railMid = TrainingLayout.OnGround(railX, midZ);
            Solid(PrimitiveType.Cube, "TieRailLow", paddock, railMid + Vector3.up * 0.55f, new Vector3(0.1f, 0.1f, length), wood);
            Solid(PrimitiveType.Cube, "TieRailHigh", paddock, railMid + Vector3.up * 0.95f, new Vector3(0.1f, 0.1f, length), wood);
        }

        private static void Fence(Transform parent, Material wood, float x0, float z0, float x1, float z1)
        {
            Vector3 a = TrainingLayout.OnGround(x0, z0);
            Vector3 b = TrainingLayout.OnGround(x1, z1);
            Vector3 mid = (a + b) * 0.5f;
            Vector3 delta = b - a;
            float length = new Vector2(delta.x, delta.z).magnitude;
            if (length < 0.05f)
            {
                return;
            }

            Quaternion turn = Quaternion.LookRotation(new Vector3(delta.x, 0f, delta.z));
            int posts = Mathf.Max(1, Mathf.RoundToInt(length / 2.05f));
            for (int i = 0; i <= posts; i++)
            {
                Vector3 at = Vector3.Lerp(a, b, i / (float)posts);
                Solid(PrimitiveType.Cube, "Post", parent, at + Vector3.up * 0.55f, new Vector3(0.12f, 1.1f, 0.12f), wood);
            }

            GameObject low = Solid(PrimitiveType.Cube, "BarLow", parent, mid + Vector3.up * 0.42f, new Vector3(0.08f, 0.08f, length), wood);
            low.transform.rotation = turn;
            GameObject high = Solid(PrimitiveType.Cube, "BarHigh", parent, mid + Vector3.up * 0.92f, new Vector3(0.08f, 0.08f, length), wood);
            high.transform.rotation = turn;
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

        private static void Posts(Transform rack, Material wood, float width, float height)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (width * 0.5f + 0.12f);
                Solid(PrimitiveType.Cube, "Post", rack, new Vector3(x, height * 0.5f, -0.06f), new Vector3(0.12f, height, 0.12f), wood);
                Solid(PrimitiveType.Cube, "Foot", rack, new Vector3(x, 0.05f, 0f), new Vector3(0.16f, 0.1f, 0.8f), wood);
            }
        }

        private static GameObject Solid(PrimitiveType type, string name, Transform parent, Vector3 local, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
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
