using System;
using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Invasions;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// The stone beside the senator on which it is cut how long the player has held each place of the city. Its lines
    /// are only scratches; look at it and E reads it.
    /// </summary>
    public sealed class HonourStone : Spot
    {
        private const float Wide = 0.86f, Tall = 1.55f, Deep = 0.2f, Foot = 0.26f;

        private Giver.Page _show;
        private Action _close;

        public static void Build(Transform parent, Vector3 wanted, Quaternion facing, PropMaterials materials, Giver.Page show, Action close)
        {
            if (!FreeSpot.Find(wanted, facing, new Vector3(0.6f, 0.9f, 0.35f), out Vector3 at, Rounds.Here()))
            {
                Debug.LogWarning("[HonourStone] no room for it");
                return;
            }

            var stone = new GameObject("Honour Stone").AddComponent<HonourStone>();
            stone.transform.SetParent(parent, false);
            stone.transform.SetPositionAndRotation(at, facing);
            (stone._show, stone._close) = (show, close);
            stone.Cut(materials);
        }

        private void Cut(PropMaterials materials)
        {
            var slab = new MeshBuilder { Vary = new System.Random(13), Tint = new Color(0.93f, 0.90f, 0.84f) };
            slab.Box(new Vector3(0f, Foot * 0.5f, 0f), new Vector3(Wide + 0.34f, Foot, Deep + 0.34f));
            slab.Box(new Vector3(0f, Foot + 0.04f, 0f), new Vector3(Wide + 0.18f, 0.08f, Deep + 0.18f));
            slab.Box(new Vector3(0f, Foot + Tall * 0.5f, 0f), new Vector3(Wide, Tall, Deep));
            slab.Box(new Vector3(0f, Foot + Tall + 0.05f, 0f), new Vector3(Wide + 0.14f, 0.1f, Deep + 0.12f));
            // A low gable on top, and a raised rim round the writing.
            float eaves = Foot + Tall + 0.1f, half = Wide * 0.5f + 0.07f, front = Deep * 0.5f + 0.03f;
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            slab.Triangle(P(-half, eaves, front), P(0f, eaves + 0.2f, front), P(half, eaves, front), Vector3.forward);
            slab.Triangle(P(half, eaves, -front), P(0f, eaves + 0.2f, -front), P(-half, eaves, -front), Vector3.back);
            slab.Quad(P(-half, eaves, front), P(-half, eaves, -front), P(0f, eaves + 0.2f, -front), P(0f, eaves + 0.2f, front), new Vector3(-0.35f, 1f, 0f).normalized);
            slab.Quad(P(half, eaves, -front), P(half, eaves, front), P(0f, eaves + 0.2f, front), P(0f, eaves + 0.2f, -front), new Vector3(0.35f, 1f, 0f).normalized);
            foreach (float s in new[] { -1f, 1f })
            {
                slab.Box(new Vector3(s * (Wide * 0.5f - 0.05f), Foot + Tall * 0.52f, Deep * 0.5f), new Vector3(0.06f, Tall * 0.86f, 0.04f));
                slab.Box(new Vector3(0f, Foot + Tall * (0.52f + s * 0.43f), Deep * 0.5f), new Vector3(Wide - 0.04f, 0.06f, 0.04f));
            }

            // Rows of cut letters, seen as what they are from two steps away: short dark strokes of uneven length.
            var random = new System.Random(17);
            slab.Tint = new Color(0.36f, 0.32f, 0.28f);
            for (int row = 0; row < 10; row++)
            {
                float y = Foot + Tall * 0.87f - row * 0.128f;
                for (float x = -Wide * 0.5f + 0.13f; x < Wide * 0.5f - 0.14f;)
                {
                    float word = 0.05f + 0.09f * (float)random.NextDouble();
                    for (float end = Mathf.Min(x + word, Wide * 0.5f - 0.12f); x < end; x += 0.024f)
                    {
                        float tall = 0.042f + 0.012f * random.Next(2), lean = random.Next(3) * 14f - 14f;
                        slab.Box(new Vector3(x, y, Deep * 0.5f + 0.001f), new Vector3(0.007f, tall, 0.003f), Quaternion.Euler(0f, 0f, lean));
                    }

                    x += 0.03f;
                }
            }

            GameObject piece = Props.Piece(transform, "Slab", slab, materials.Stone);
            Props.Solid(piece, new Vector3(0f, (Foot + Tall) * 0.5f, 0f), new Vector3(Wide + 0.2f, Foot + Tall, Deep + 0.24f), SurfaceKind.Stone);
        }

        public override Vector3 Point => transform.position + Vector3.up * 1.15f;
        public override float Size => 0.45f;
        public override float Reach => 4f;
        public override string Title => "守城石碑";
        public override string MineVerb => "看紀錄";

        public override void UseMine() => _show("守城石碑", Lines(), new MenuList().Add(MenuRow.Do("離開", _close)));

        private static string[] Lines()
        {
            var lines = new List<string>();
            foreach (Post post in Posts.All)
            {
                HeldPost best = PlayerCareer.Current.BestAt(post.Id);
                if (best != null)
                {
                    lines.Add($"{post.Name}　最久 {InvasionHud.Clock(best.seconds)}，元老 {best.senators} 分，殺敵 {best.kills} 人");
                }
            }

            return lines.Count > 0 ? lines.ToArray() : new[] { "上面還沒有你的名字。" };
        }
    }
}
