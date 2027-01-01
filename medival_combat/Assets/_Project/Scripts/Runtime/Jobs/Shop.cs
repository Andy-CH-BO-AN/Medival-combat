using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using MedievalCombat.Mounts;
using UnityEngine;
using Display = MedievalCombat.Lobby.Display;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A row of goods set out in the open and a merchant beside it. Goods of one kind stand together: arms on a
    /// rack, men in a line, mounts at a rail. The row faces its +Z, where the customers come from.
    /// </summary>
    public sealed class Shop
    {
        public string Name;
        /// <summary>The scene it is in, and where.</summary>
        public string Scene;
        public Vector3 At;
        public float Yaw;
        /// <summary>The merchant's body.</summary>
        public string Keeper = CareerData.FirstSoldier;
        public Goods Kind;
        /// <summary>Weapons, shields and arrows go together on one rack, known by their names.</summary>
        public string[] Ids;

        private const float ArmsHeight = 1.4f, TableHeight = 0.86f, KeeperRoom = 1.1f;

        private float Depth => Kind == Goods.Mount ? 2.6f : 0.9f;

        /// <summary>Where a customer stands to see all of it, in the shop's own space.</summary>
        public Vector3 Front => new Vector3(0f, 0f, Depth * 0.5f + 1.3f);

        private static float Room(Goods kind) => kind switch { Goods.Soldier => 0.95f, Goods.Mount => 2f, Goods.Shield => 0.85f, Goods.Arrow => 0.3f, Goods.Food => 0.5f, _ => 0.5f };

        public Goods KindOf(string id) => Kind != Goods.Weapon ? Kind : id.StartsWith("S_") ? Goods.Shield : id.StartsWith("A_") ? Goods.Arrow : Kind;

        /// <summary>Puts it up as near to its place as there is room. Null, and nothing built, when there is none.</summary>
        public Transform Build(Transform parent, Stock stock)
        {
            var widths = new List<float>();
            foreach (string id in Ids)
            {
                widths.Add(Room(KindOf(id)));
            }

            float[] places = Armoury.InARow(widths, out float width);
            Quaternion turn = Quaternion.Euler(0f, Yaw, 0f);
            var half = new Vector3(width * 0.5f + KeeperRoom, 0.8f, Depth * 0.5f);
            if (!FreeSpot.Find(At, turn, half, out Vector3 at, Rounds.Here()))
            {
                Debug.LogWarning($"[Shop] no room for {Name}");
                return null;
            }

            var shop = new GameObject("Shop " + Name).transform;
            shop.SetParent(parent, false);
            shop.SetPositionAndRotation(at, turn);
            var wood = new MeshBuilder();
            for (int i = 0; i < Ids.Length; i++)
            {
                Set(shop, stock, KindOf(Ids[i]), Ids[i], places[i], i);
            }

            if (Kind == Goods.Weapon)
            {
                foreach (float height in new[] { 0.7f, ArmsHeight + 0.12f })
                {
                    wood.Box(new Vector3(0f, height, -0.06f), new Vector3(width + 0.3f, 0.12f, 0.07f));
                }

                wood.Box(new Vector3(0f, 0.07f, 0.08f), new Vector3(width + 0.3f, 0.1f, 0.42f));
                foreach (float side in new[] { -1f, 1f })
                {
                    wood.Box(new Vector3(side * (width * 0.5f + 0.12f), 0.92f, -0.06f), new Vector3(0.12f, 1.85f, 0.12f));
                }

                GameObject rack = Props.Piece(shop, "Rack", wood, stock.Materials.Wood);
                Props.Solid(rack, new Vector3(0f, 0.9f, 0f), new Vector3(width + 0.3f, 1.8f, 0.36f), SurfaceKind.Wood);
            }
            else if (Kind == Goods.Food)
            {
                // A table, with a cloth over it.
                wood.Box(new Vector3(0f, TableHeight - 0.03f, 0f), new Vector3(width + 0.3f, 0.06f, 0.62f));
                foreach (float side in new[] { -1f, 1f })
                {
                    foreach (float deep in new[] { -0.24f, 0.24f })
                    {
                        wood.Box(new Vector3(side * (width * 0.5f + 0.06f), TableHeight * 0.5f - 0.03f, deep), new Vector3(0.08f, TableHeight - 0.06f, 0.08f));
                    }
                }

                GameObject table = Props.Piece(shop, "Table", wood, stock.Materials.Wood);
                Props.Solid(table, new Vector3(0f, TableHeight * 0.5f, 0f), new Vector3(width + 0.3f, TableHeight, 0.62f), SurfaceKind.Wood);
                var cloth = new MeshBuilder { Vary = new System.Random(7), Tint = new Color(0.55f, 0.24f, 0.18f) };
                cloth.Box(new Vector3(0f, TableHeight + 0.004f, 0f), new Vector3(width + 0.1f, 0.008f, 0.64f));
                cloth.Box(new Vector3(0f, TableHeight - 0.13f, 0.318f), new Vector3(width + 0.1f, 0.27f, 0.008f));
                Props.Piece(shop, "Cloth", cloth, stock.Materials.Cloth);
            }
            else if (Kind == Goods.Mount)
            {
                wood.Box(new Vector3(0f, 0.95f, 1.2f), new Vector3(width, 0.1f, 0.1f));
                for (int post = 0; post <= Ids.Length; post++)
                {
                    wood.Box(new Vector3(-width * 0.5f + post * width / Ids.Length, 0.52f, 1.2f), new Vector3(0.13f, 1.04f, 0.13f));
                }

                GameObject rail = Props.Piece(shop, "Rail", wood, stock.Materials.Wood);
                Props.Solid(rail, new Vector3(0f, 0.5f, 1.2f), new Vector3(width, 1f, 0.16f), SurfaceKind.Wood);
            }

            var keeper = new GameObject("Merchant").AddComponent<Merchant>();
            keeper.transform.SetParent(shop, false);
            keeper.transform.localPosition = new Vector3(width * 0.5f + KeeperRoom * 0.6f, 0f, 0.15f);
            keeper.Name = Name;
            Opponents.Figure(stock.Soldiers, stock.Soldiers.Find(Keeper), keeper.transform, null, Ids.Length);
            return shop;
        }

        private static void Set(Transform shop, Stock stock, Goods kind, string id, float x, int number)
        {
            int index = Outfit.Number(kind, id);
            if (index < 0 || (index == 0 && kind is Goods.Shield or Goods.Mount))
            {
                Debug.LogError($"[Shop] there is no {id}");
                return;
            }

            var ware = new GameObject(id).AddComponent<Ware>();
            ware.transform.SetParent(shop, false);
            ware.transform.localPosition = new Vector3(x, 0f, 0f);
            float height = ArmsHeight, size = 0.3f;
            switch (kind)
            {
                case Goods.Weapon:
                {
                    GameObject model = Display.Copy(stock.Weapons.Get(index).ModelPrefab, ware.transform);
                    Bounds box = Display.BoundsOf(model);
                    // The point (+Z) up, the broad side to the customer.
                    Quaternion turn = Quaternion.LookRotation(Vector3.up, box.size.y >= box.size.x ? Vector3.right : Vector3.forward);
                    float middle = Mathf.Max(0.14f + box.size.z * 0.5f, ArmsHeight - 0.05f), thick = Mathf.Min(box.size.x, box.size.y) * 0.5f;
                    model.transform.SetLocalPositionAndRotation(new Vector3(0f, middle, thick + 0.03f) - turn * box.center, turn);
                    break;
                }

                case Goods.Shield:
                {
                    GameObject model = Display.Copy(stock.Weapons.Shield(index).ModelPrefab, ware.transform);
                    Bounds box = Display.BoundsOf(model);
                    model.transform.localPosition = new Vector3(-box.center.x, 1.15f - box.center.y, 0.02f - box.min.z);
                    height = 1.15f;
                    break;
                }

                case Goods.Arrow:
                    Bundle(ware.transform, stock, (ArrowKind)index);
                    height = 0.95f;
                    size = 0.2f;
                    break;
                case Goods.Food:
                    for (int i = 0; i < 3; i++)
                    {
                        // Three of them, each a little turned.
                        Victuals one = Victuals.Make((Food)index, ware.transform, stock.Materials);
                        one.transform.localPosition = new Vector3(i == 2 ? 0.02f : (i - 0.5f) * 0.22f, TableHeight + 0.01f, i == 2 ? 0.16f : -0.08f);
                        one.transform.localRotation = Quaternion.Euler(0f, (number * 53 + i * 71) % 60 - 30, 0f);
                    }

                    height = TableHeight + 0.1f;
                    size = 0.22f;
                    break;
                case Goods.Soldier:
                    Opponents.Figure(stock.Soldiers, index, ware.transform, null, number);
                    height = 1.3f;
                    size = 0.4f;
                    break;
                default:
                    height = Armoury.Figure(stock.Mounts.Prefab(index), ware.transform) * 0.72f;
                    size = 0.8f;
                    break;
            }

            ware.Offer(kind, id, ware.transform.TransformPoint(new Vector3(0f, height, 0.1f)), size);
        }

        /// <summary>A handful of arrows on their feathers, points up: one sees which kind it is.</summary>
        private static void Bundle(Transform ware, Stock stock, ArrowKind kind)
        {
            Arrow arrow = null;
            for (int i = 0; i < stock.Weapons.Count && arrow == null; i++)
            {
                arrow = stock.Weapons.Get(i).ArrowPrefab;
            }

            for (int i = 0; arrow != null && i < 7; i++)
            {
                GameObject one = Display.Copy(arrow.gameObject, ware);
                foreach (TrailRenderer trail in one.GetComponentsInChildren<TrailRenderer>(true))
                {
                    trail.enabled = false;
                }

                if (one.TryGetComponent(out MeshFilter model))
                {
                    model.sharedMesh = ArrowRules.Model(model.sharedMesh, kind, arrow.Length);
                }

                Vector3 around = i == 0 ? Vector3.zero : Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward;
                Vector3 way = (Vector3.up + around * 0.06f).normalized;
                one.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.16f, 0.12f) + around * 0.025f + way * arrow.Length, Quaternion.LookRotation(way, Vector3.forward));
            }
        }

        /// <summary>Who stands beside his goods, and says what they are.</summary>
        private sealed class Merchant : Spot
        {
            public string Name;

            public override Vector3 Point => transform.position + Vector3.up * 1.4f;
            public override float Size => 0.35f;
            public override float Reach => 6f;
            public override float NameHeight => 0.7f;
            public override bool NeedsSight => true;
            public override string Title => Name;
            public override string Trait => $"看著貨架上的東西就能買，你有 {PlayerCareer.Current.Money} 枚";
        }
    }
}
