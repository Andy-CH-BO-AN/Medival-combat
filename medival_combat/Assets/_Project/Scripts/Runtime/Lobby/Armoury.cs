using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// Builds what is taken by hand before a fight, round the place where the player starts and
    /// facing it, so that he sees it at once: the weapon rack ahead to the left, the shields ahead
    /// to the right, the stable farther off. The gates are to be seen past them. Each thing gets as
    /// much room as its model needs, so another in the catalog finds its own place.
    /// </summary>
    public static class Armoury
    {
        /// <summary>From the start: which way (degrees, to the right) and how far (m). The gates stand at ±73°.</summary>
        private const float WeaponsWay = -48.7f, ShieldsWay = 55f, ShieldsDistance = 6.5f;
        /// <summary>The weapons fill the room between the gate to the training ground and the first man of the line: with more of either, the rack has to stand farther off.</summary>
        private const float WeaponsDistance = 8.3f;
        /// <summary>On the straight way from the start to the gate to the grassland, which goes through its middle.</summary>
        private static readonly Vector3 StablePlace = new Vector3(13.5f, 0f, -4.95f);
        private const float StableWay = 3.4f, StallWidth = 1.9f;
        /// <summary>Where a weapon's name stands and the eye goes (m).</summary>
        private const float WeaponsHeight = 1.4f;

        /// <summary>A place this way and this far from where the player starts.</summary>
        public static Vector3 FromStart(float degrees, float distance) =>
            ArenaLobby.StartPlace + Quaternion.Euler(0f, degrees, 0f) * Vector3.forward * distance;

        public static void Build(Transform parent, Picks picks, PropMaterials materials)
        {
            Weapons(parent, picks, materials);
            Shields(parent, picks, materials);
            Stable(parent, picks, materials);
        }

        // ------------------------------------------------------------------ the weapons

        private static void Weapons(Transform parent, Picks picks, PropMaterials materials)
        {
            Transform rack = Stand(parent, "Weapon rack", FromStart(WeaponsWay, WeaponsDistance));
            List<List<int>> kinds = Kinds(picks.Weapons);
            var models = new List<GameObject>();
            var turned = new List<Quaternion>();
            var boxes = new List<Bounds>();
            var widths = new List<float>();
            foreach (List<int> grips in kinds)
            {
                WeaponDefinition weapon = picks.Weapons.Get(grips[0]);
                GameObject model = weapon.IsBareHanded || weapon.ModelPrefab == null ? null : Display.Copy(weapon.ModelPrefab, rack);
                Bounds box = model != null ? Display.BoundsOf(model) : new Bounds(Vector3.zero, new Vector3(0.05f, 0.3f, 0.5f));
                bool flat = box.size.y >= box.size.x; // its broad side to whoever stands before it
                models.Add(model);
                boxes.Add(box);
                turned.Add(Quaternion.LookRotation(Vector3.up, flat ? Vector3.right : Vector3.forward)); // the point (+Z) up
                widths.Add(Mathf.Max(0.42f, Mathf.Max(box.size.x, box.size.y) + 0.18f));
            }

            float[] places = InARow(widths, out float width);
            var wood = new MeshBuilder();
            var cloth = new MeshBuilder();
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
                    // Bare hands: the bandages for them.
                    cloth.Box(new Vector3(places[i] - 0.05f, WeaponsHeight - 0.02f, 0.05f), new Vector3(0.06f, 0.5f, 0.03f));
                    cloth.Box(new Vector3(places[i] + 0.05f, WeaponsHeight - 0.1f, 0.05f), new Vector3(0.06f, 0.66f, 0.03f));
                }

                foreach (float side in new[] { -0.07f, 0.07f }) // a pair of pegs
                {
                    wood.Box(new Vector3(places[i] + side, WeaponsHeight + 0.12f, 0.05f), new Vector3(0.025f, 0.025f, 0.14f));
                }

                var slot = Place<WeaponSlot>(rack, picks.Weapons.Get(kinds[i][0]).DisplayName);
                slot.Configure(picks, kinds[i], models[i], rack.TransformPoint(new Vector3(places[i], WeaponsHeight, 0.1f)));
            }

            foreach (float height in new[] { 0.7f, WeaponsHeight + 0.12f })
            {
                wood.Box(new Vector3(0f, height, -0.06f), new Vector3(width + 0.3f, 0.12f, 0.07f));
            }

            wood.Box(new Vector3(0f, 0.07f, 0.08f), new Vector3(width + 0.3f, 0.1f, 0.42f)); // what the long ones stand on
            Posts(wood, width, 1.85f);
            Finish(rack, wood, materials.Wood, new Vector3(width + 0.3f, 1.8f, 0.36f));
            Props.Piece(rack, "Bandages", cloth, materials.Cloth);
            Crate(rack, picks, materials, new Vector3(-width * 0.5f - 0.85f, 0f, 0.1f));
        }

        /// <summary>The catalog's weapons, the grips of one weapon together.</summary>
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

        private static void Crate(Transform rack, Picks picks, PropMaterials materials, Vector3 at)
        {
            var crate = Place<CoveredCrate>(rack, "Crate");
            crate.transform.localPosition = at;
            crate.Configure(picks);
            var wood = new MeshBuilder();
            wood.Box(new Vector3(0f, 0.27f, 0f), new Vector3(0.8f, 0.54f, 0.56f));
            GameObject box = Props.Piece(crate.transform, "Box", wood, materials.Wood);
            Props.Solid(box, new Vector3(0f, 0.3f, 0f), new Vector3(0.82f, 0.6f, 0.6f), SurfaceKind.Wood);
            var cloth = new MeshBuilder();
            cloth.Box(new Vector3(0f, 0.555f, 0f), new Vector3(0.86f, 0.03f, 0.62f));
            foreach (float side in new[] { -1f, 1f })
            {
                cloth.Box(new Vector3(0f, 0.44f, side * 0.295f), new Vector3(0.86f, 0.23f, 0.025f));
                cloth.Box(new Vector3(side * 0.415f, 0.42f, 0f), new Vector3(0.025f, 0.27f, 0.6f));
            }

            Props.Piece(crate.transform, "Cloth", cloth, materials.Cloth);
        }

        // ------------------------------------------------------------------ the shields

        private static void Shields(Transform parent, Picks picks, PropMaterials materials)
        {
            Transform rack = Stand(parent, "Shield rack", FromStart(ShieldsWay, ShieldsDistance));
            int count = picks.Weapons.Shields.Count, columns = (count + 1) / 2; // in two rows
            var models = new GameObject[count];
            var boxes = new Bounds[count];
            var widths = new float[columns];
            float tallest = 0f;
            for (int i = 0; i < count; i++)
            {
                GameObject prefab = picks.Weapons.Shields[i].ModelPrefab;
                models[i] = prefab != null ? Display.Copy(prefab, rack) : null;
                boxes[i] = models[i] != null ? Display.BoundsOf(models[i]) : new Bounds(Vector3.zero, Vector3.one * 0.6f);
                widths[i % columns] = Mathf.Max(widths[i % columns], boxes[i].size.x + 0.14f);
                tallest = Mathf.Max(tallest, boxes[i].size.y);
            }

            float[] places = InARow(widths, out float width);
            var wood = new MeshBuilder();
            for (int row = 0; row < 2; row++)
            {
                float height = 0.2f + (1.5f - row) * (tallest + 0.1f); // the first ones on top
                wood.Box(new Vector3(0f, height, -0.06f), new Vector3(width + 0.3f, 0.12f, 0.07f));
                for (int i = row * columns; i < Mathf.Min(count, (row + 1) * columns); i++)
                {
                    float x = places[i % columns];
                    if (models[i] != null) // its face (+Z) to whoever stands before it
                    {
                        Bounds box = boxes[i];
                        models[i].transform.localPosition = new Vector3(x - box.center.x, height - box.center.y, 0.02f - box.min.z);
                    }

                    var slot = Place<ShieldSlot>(rack, picks.Weapons.Shields[i].DisplayName);
                    slot.Configure(picks, i + 1, models[i], rack.TransformPoint(new Vector3(x, height, 0.1f)));
                }
            }

            float top = 0.3f + 2f * (tallest + 0.1f);
            Posts(wood, width, top);
            Finish(rack, wood, materials.Wood, new Vector3(width + 0.3f, top, 0.3f));
        }

        // ------------------------------------------------------------------ the stable

        private static void Stable(Transform parent, Picks picks, PropMaterials materials)
        {
            Transform stable = Stand(parent, "Stable", StablePlace);
            int count = picks.Mounts.Count, half = count / 2;
            for (int side = 0; side < 2; side++)
            {
                int first = side == 0 ? 0 : half, stalls = side == 0 ? half : count - half;
                float way = side == 0 ? -1f : 1f; // the first half to the right of the way (−X here)
                var wood = new MeshBuilder();
                for (int i = 0; i < stalls; i++)
                {
                    float x = way * (StableWay * 0.5f + (i + 0.5f) * StallWidth);
                    Stall(stable, picks, first + i + 1, x);
                }

                // The rail they are tied to, out in front of them.
                float length = stalls * StallWidth, middle = way * (StableWay * 0.5f + length * 0.5f);
                wood.Box(new Vector3(middle, 0.95f, 1.75f), new Vector3(length, 0.1f, 0.1f));
                for (int post = 0; post <= stalls; post++)
                {
                    wood.Box(new Vector3(way * (StableWay * 0.5f + post * StallWidth), 0.52f, 1.75f), new Vector3(0.13f, 1.04f, 0.13f));
                }

                GameObject rail = Props.Piece(stable, "Rail", wood, materials.Wood);
                Props.Solid(rail, new Vector3(middle, 0.5f, 1.75f), new Vector3(length, 1f, 0.16f), SurfaceKind.Wood);
            }
        }

        private static void Stall(Transform stable, Picks picks, int number, float x)
        {
            Mount prefab = picks.Mounts.Prefab(number);
            var stall = Place<MountStall>(stable, picks.Mounts.Name(number));
            stall.transform.localPosition = new Vector3(x, 0f, 0f);
            float height = Figure(prefab, stall.transform, out GameObject model);
            stall.Configure(picks, number, model, stall.transform.TransformPoint(new Vector3(0f, height * 0.72f, 0.3f)));
        }

        /// <summary>A mount to be looked at, with something to bump into. How tall it is.</summary>
        internal static float Figure(Mount prefab, Transform parent) => Figure(prefab, parent, out _);

        private static float Figure(Mount prefab, Transform parent, out GameObject model)
        {
            model = null;
            if (prefab == null)
            {
                return 1.4f;
            }

            MountDefinition shape = prefab.GetComponent<MountMotor>().Definition;
            model = new GameObject(prefab.name);
            model.transform.SetParent(parent, false);
            Transform tilt = prefab.GetComponent<MountBody>().Tilt;
            GameObject body = Display.Copy(tilt.gameObject, model.transform);
            Display.CopyLevels(prefab.GetComponent<LODGroup>(), tilt, body, model);
            foreach (Animator animator in body.GetComponentsInChildren<Animator>())
            {
                animator.keepAnimatorStateOnDisable = true; // it is hidden while you ride it
                animator.cullingMode = AnimatorCullingMode.CullCompletely;
                animator.SetFloat(MountBody.RateId, 1f); // standing, it breathes and looks about
            }

            Props.Solid(model, new Vector3(0f, shape.Height * 0.5f, 0f), new Vector3(shape.Width, shape.Height, shape.Length * 0.9f), SurfaceKind.Straw);
            return shape.Height;
        }

        // ------------------------------------------------------------------ shared

        /// <summary>A place facing where the player starts; its X runs along the row, to his left.</summary>
        private static Transform Stand(Transform parent, string name, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(ArenaLobby.StartPlace - at));
            return go.transform;
        }

        private static T Place<T>(Transform parent, string name) where T : Spot
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        /// <summary>The middle of each of a row of things this wide, the row's own middle at 0.</summary>
        public static float[] InARow(IReadOnlyList<float> widths, out float width)
        {
            width = 0f;
            foreach (float each in widths)
            {
                width += each;
            }

            var places = new float[widths.Count];
            float at = -width * 0.5f;
            for (int i = 0; i < places.Length; i++)
            {
                places[i] = at + widths[i] * 0.5f;
                at += widths[i];
            }

            return places;
        }

        private static void Posts(MeshBuilder wood, float width, float height)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (width * 0.5f + 0.12f);
                wood.Box(new Vector3(x, height * 0.5f, -0.06f), new Vector3(0.12f, height, 0.12f));
                wood.Box(new Vector3(x, 0.05f, 0f), new Vector3(0.16f, 0.1f, 0.8f));
            }
        }

        private static void Finish(Transform rack, MeshBuilder wood, Material material, Vector3 solid)
        {
            GameObject frame = Props.Piece(rack, "Frame", wood, material);
            Props.Solid(frame, new Vector3(0f, solid.y * 0.5f, 0f), solid, SurfaceKind.Wood);
        }
    }
}
