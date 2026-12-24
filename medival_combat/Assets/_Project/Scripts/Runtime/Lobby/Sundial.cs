using System;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>The sundial by where you start: it turns the weather, and after the last kind leaves it to chance.</summary>
    public sealed class Sundial : Spot
    {
        public override Vector3 Point => transform.position + Vector3.up * 1f;
        public override float Size => 0.4f;
        public override float Reach => 5f;
        public override float NameHeight => 0.6f;
        public override string Title => "天氣：" + (WeatherSettings.Random ? "隨機" : WeatherSettings.Label(WeatherSettings.Selected));
        public override string Trait => WeatherSettings.Random ? "每場都換" : "日晷";
        public override string MineVerb => "下一種";
        public override string TheirVerb => "上一種";

        public override void UseMine() => Turn(1);
        public override void UseTheirs() => Turn(-1);

        private static void Turn(int way)
        {
            WeatherKind[] all = WeatherSettings.All;
            int count = all.Length + 1; // the last one is chance
            int now = WeatherSettings.Random ? all.Length : Array.IndexOf(all, WeatherSettings.Selected);
            int next = ((now + way) % count + count) % count;
            if (next < all.Length)
            {
                WeatherSettings.Selected = all[next];
            }
            else
            {
                WeatherSettings.Random = true;
            }
        }

        public void Build(PropMaterials materials)
        {
            var stone = new MeshBuilder();
            stone.Box(new Vector3(0f, 0.06f, 0f), new Vector3(0.6f, 0.12f, 0.6f));
            stone.Cylinder(new Vector3(0f, 0.12f, 0f), Vector3.up, 0.2f, 0.16f, 0.72f, 16);
            stone.Cylinder(new Vector3(0f, 0.84f, 0f), Vector3.up, 0.24f, 0.38f, 0.1f, 28);
            GameObject pillar = Props.Piece(transform, "Pillar", stone, materials.Stone);
            Props.Solid(pillar, new Vector3(0f, 0.47f, 0f), new Vector3(0.6f, 0.94f, 0.6f), SurfaceKind.Stone);

            var bronze = new MeshBuilder();
            bronze.Cylinder(new Vector3(0f, 0.94f, 0f), Vector3.up, 0.31f, 0.31f, 0.012f, 28);
            // The gnomon: a thin wedge that points to the pole.
            Vector3 low = new Vector3(0f, 0.95f, -0.2f), foot = new Vector3(0f, 0.95f, 0.12f), tip = new Vector3(0f, 1.17f, 0.12f);
            var half = new Vector3(0.008f, 0f, 0f);
            bronze.Triangle(low + half, tip + half, foot + half, Vector3.right);
            bronze.Triangle(low - half, foot - half, tip - half, Vector3.left);
            bronze.Box((foot + tip) * 0.5f, new Vector3(0.016f, 0.22f, 0.016f));
            bronze.Box((low + tip) * 0.5f, new Vector3(0.016f, 0.016f, (tip - low).magnitude), Quaternion.LookRotation(tip - low));
            Props.Piece(transform, "Dial", bronze, materials.Bronze);
        }
    }
}
