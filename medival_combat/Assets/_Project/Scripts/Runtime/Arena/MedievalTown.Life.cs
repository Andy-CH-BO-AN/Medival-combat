using System;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>Gardens, fences and livestock.</summary>
    public sealed partial class MedievalTown
    {
        private void BuildFarmsAndPastures()
        {
            Garden(new Vector3(-25.5f, 0f, -24.5f), 20f, 7.2f, 4.8f);
            Garden(new Vector3(31.5f, 0f, -1.2f), 12f, 5.4f, 4.4f);
            Garden(new Vector3(-33.5f, 0f, 18.5f), -22f, 5.8f, 4.2f);

            // The sheep pen inside the south-east palisade.
            Vector3 a = new Vector3(11.5f, 0f, -33.5f), b = new Vector3(23.5f, 0f, -32.2f), c = new Vector3(24.8f, 0f, -24.5f), d = new Vector3(12.2f, 0f, -25.2f);
            BuildFenceRun(a, b);
            BuildFenceRun(b, c);
            BuildFenceRun(c, d);
            BuildFenceRun(d, a);
            for (int i = 0; i < 9; i++)
            {
                float sx = 13.6f + i % 3 * 3.6f + Next(-0.9f, 0.9f);
                float sz = -31.6f + i / 3 * 2.4f + Next(-0.6f, 0.6f);
                PlaceSheep(new Vector3(sx, Ground(sx, sz), sz), Next(0f, 360f));
            }

            BuildFenceRun(new Vector3(-28f, 0f, -43f), new Vector3(-56f, 0f, -78f));
            BuildFenceRun(new Vector3(34f, 0f, -40f), new Vector3(64f, 0f, -76f));
            BuildFenceRun(new Vector3(-52f, 0f, -20f), new Vector3(-56f, 0f, 16f));

            var cattle = new (float x, float z, float yaw)[]
            {
                (66f, -32f, 40f), (72f, -27f, -25f), (75f, -38f, 120f), (62f, -44f, 80f),
                (74f, 26f, -40f), (80f, 30f, 15f), (76f, 36f, 110f), (85f, 24f, -85f),
            };
            foreach ((float x, float z, float yaw) in cattle)
            {
                if (L.RiverDistance(x, z) > L.RiverHalfWidth + L.BankWidth + 1.5f)
                {
                    PlaceCow(new Vector3(x, Ground(x, z), z), yaw);
                }
            }

            for (int i = 0; i < 9; i++)
            {
                float x = Next(-84f, -62f), z = Next(28f, 52f);
                if (L.RoadGap(x, z) > 1f)
                {
                    PlaceSheep(new Vector3(x, Ground(x, z), z), Next(0f, 360f));
                }
            }
        }

        private void PlaceSheep(Vector3 at, float yaw)
        {
            if (sheepPrefab != null)
            {
                _pastureSpots.Add((false, at, yaw));
            }
            else
            {
                Sheep(at, yaw);
            }
        }

        private void PlaceCow(Vector3 at, float yaw)
        {
            if (cowPrefab != null)
            {
                _pastureSpots.Add((true, at, yaw));
            }
            else
            {
                Cow(at, yaw);
            }
        }

        private void BuildLivestock(System.Random random)
        {
            if (_pastureSpots.Count == 0)
            {
                return;
            }

            Color[] cowTints =
            {
                new Color(0.96f, 0.94f, 0.90f, 1f),
                new Color(0.92f, 0.87f, 0.80f, 1f),
                new Color(0.88f, 0.83f, 0.77f, 1f),
                new Color(0.95f, 0.92f, 0.87f, 1f),
            };
            Color[] sheepTints =
            {
                new Color(0.98f, 0.96f, 0.92f, 1f),
                new Color(0.93f, 0.90f, 0.84f, 1f),
                new Color(0.88f, 0.85f, 0.79f, 1f),
                new Color(0.95f, 0.94f, 0.90f, 1f),
                new Color(0.84f, 0.81f, 0.76f, 1f),
            };

            Transform root = Group("Livestock");
            var block = new MaterialPropertyBlock();
            int cowIndex = 0, sheepIndex = 0;

            foreach ((bool cow, Vector3 at, float yaw) in _pastureSpots)
            {
                GameObject prefab = cow ? cowPrefab : sheepPrefab;
                if (prefab == null)
                {
                    continue;
                }

                GameObject go = Instantiate(prefab, root);
                go.name = cow ? $"Cow_{++cowIndex:00}" : $"Sheep_{++sheepIndex:00}";
                MarkDontSave(go);

                Vector3 normal = GroundSlope(at.x, at.z);
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, yaw, 0f);
                float scale = cow ? 0.94f + (float)random.NextDouble() * 0.12f : 0.90f + (float)random.NextDouble() * 0.18f;
                go.transform.SetLocalPositionAndRotation(at, rot);
                go.transform.localScale = Vector3.one * scale;

                var box = go.AddComponent<BoxCollider>();
                if (cow)
                {
                    box.center = new Vector3(0f, 0.78f, 0f);
                    box.size = new Vector3(0.68f, 1.45f, 2.2f);
                }
                else
                {
                    box.center = new Vector3(0f, 0.48f, 0f);
                    box.size = new Vector3(0.42f, 0.88f, 1.15f);
                }

                go.AddComponent<Surface>().Kind = SurfaceKind.Straw;

                Animator animator = go.GetComponentInChildren<Animator>();
                if (animator != null)
                {
                    animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    animator.speed = 0.82f + (float)random.NextDouble() * 0.36f;
                    string state = cow ? (cowIndex % 2 == 0 ? "idle2" : "idle1") : "idle";
                    animator.Play(state, 0, (float)random.NextDouble());
                    animator.Update(0f);
                }

                Color tint = cow ? cowTints[cowIndex % cowTints.Length] : sheepTints[sheepIndex % sheepTints.Length];
                foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    r.GetPropertyBlock(block, 0);
                    block.SetColor("_BaseColor", tint);
                    r.SetPropertyBlock(block, 0);
                }

                _livestock.Add(go.transform);
            }
        }

        private Vector3 GroundSlope(float x, float z)
        {
            const float step = 0.6f;
            float hx = Ground(x + step, z) - Ground(x - step, z);
            float hz = Ground(x, z + step) - Ground(x, z - step);
            Vector3 normal = new Vector3(-hx, 2f * step, -hz).normalized;
            return Vector3.RotateTowards(Vector3.up, normal, 12f * Mathf.Deg2Rad, 0f);
        }
    }
}
