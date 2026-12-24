using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;
using L = MedievalCombat.Arena.FortressLayout;

namespace MedievalCombat.Arena
{
    /// <summary>Who lives here: sentries, men at drill, smith, cook and grooms, who all keep the peace until struck; and the horses.</summary>
    public sealed partial class Fortress
    {
        private const float SmallestSeen = 0.018f;

        private void BuildGarrison()
        {
            if (kit.soldiers == null || kit.soldiers.Length == 0)
            {
                return;
            }

            // Those who carry arms, and where they look.
            var posts = new List<(Vector3 at, Vector3 to)>();
            void Post(Vector3 at, Vector3 to) => posts.Add((at, to));

            foreach (L.Gate gate in L.Gates)
            {
                L.Side side = L.Sides[gate.Side];
                foreach (float x in new[] { -1f, 1f })
                {
                    Vector3 at = side.At(gate.Along + x * (gate.ClearHalf + 0.75f), -L.WallThick - L.WalkWide - 0.9f);
                    Post(at, L.Gates[0].Side == gate.Side || x > 0f ? Vector3.zero : at - side.At(gate.Along, 6f) + at);
                }
            }

            foreach ((int on, float along) in new[] { (0, 9f), (4, 13f), (8, 12f) })
            {
                L.Side side = L.Sides[on];
                Post(side.At(along, -L.WallThick - 0.6f, L.WallTop), side.At(along, 30f));
            }

            foreach (float x in new[] { -3.1f, 1.1f })
            {
                Post(L.Keep.ToWorld(x, 0f, -9.3f), L.Forecourt.ToWorld(0f, 0f, -12f));
            }

            Post(L.Keep.ToWorld(-5.2f, KeepGround, -5.7f), L.Keep.ToWorld(-1f, 0f, -6f));     // the hall
            Post(L.Keep.ToWorld(5.9f, KeepUpper, 5.8f), L.Keep.ToWorld(7f, 0f, 2f));          // the stairs
            Post(L.Keep.ToWorld(-6f, KeepRoof, 5f), L.Keep.ToWorld(-9f, 0f, 20f));            // the roof
            Post(L.Training.ToWorld(0.2f, 0f, 1.5f), L.Training.ToWorld(0.8f, 0f, -1.3f));    // two at drill
            Post(L.Training.ToWorld(0.8f, 0f, -1.3f), L.Training.ToWorld(0.2f, 0f, 1.5f));
            Post(L.Barracks[1].ToWorld(1.6f, 0f, -5.4f), L.Barracks[1].ToWorld(-1f, 0f, -9f));
            Post(L.Barracks[0].ToWorld(-3.4f, BarracksFloor, -0.2f), L.Barracks[0].ToWorld(1f, 0f, -0.2f));

            // Those who do not.
            var trades = new List<(Vector3 at, Vector3 to)>
            {
                (L.Smithy.ToWorld(0.5f, 0f, -0.95f), L.Smithy.ToWorld(0.6f, 0f, 3f)),
                (L.Kitchen.ToWorld(-1.9f, 0f, 2.6f), L.Kitchen.ToWorld(-1.9f, 0f, 0f)),
                (L.Paddock.ToWorld(-3.4f, 0f, 1.6f), L.Paddock.ToWorld(0f, 0f, 0f)),
                (L.Keep.ToWorld(-6.6f, KeepGround, 4.4f), L.Keep.ToWorld(-9f, 0f, 4.7f)),
            };

            Transform root = Group("Garrison");
            int total = posts.Count + trades.Count;
            for (int i = 0; i < posts.Count; i++)
            {
                Arms arms = kit.arms != null && kit.arms.Length > 0 ? kit.arms[i % kit.arms.Length] : default;
                Man(root, kit.soldiers[i % kit.soldiers.Length], posts[i], arms, arms.weapon != null, total);
            }

            for (int i = 0; i < trades.Count && kit.servants != null && kit.servants.Length > 0; i++)
            {
                Man(root, kit.servants[i % kit.servants.Length], trades[i], new Arms { weapon = kit.fists }, false, total);
            }
        }

        private void Man(Transform root, GameObject look, (Vector3 at, Vector3 to) post, Arms arms, bool armed, int total)
        {
            if (look == null)
            {
                return;
            }

            Vector3 facing = post.to - post.at;
            facing.y = 0f;
            Quaternion turn = Quaternion.LookRotation(facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.forward);
            if (!Application.isPlaying || arms.weapon == null)
            {
                // The editor only shows how he stands.
                GameObject shown = Instantiate(look, root);
                shown.transform.SetLocalPositionAndRotation(post.at, turn);
                MarkDontSave(shown);
                _garrison.Add(shown.transform);
                return;
            }

            var go = new GameObject($"Garrison {_garrison.Count} {look.name}");
            go.transform.SetParent(root, false);
            go.transform.SetLocalPositionAndRotation(post.at + Vector3.up * 0.03f, turn);
            TownVillagerBrain brain = TownFighter.Build(go, look, arms.weapon, arms.shield);
            brain.Configure(root, _garrison.Count, total, 97 * (_garrison.Count + 1));
            if (armed)
            {
                brain.StandGuard();
            }
            else
            {
                go.AddComponent<RestingArms>();
            }

            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(SmallestSeen, go.GetComponent<SoldierBody>().Model.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
            _garrison.Add(go.transform);
        }

        private void BuildHorses()
        {
            if (kit.horse == null || !kit.horse.TryGetComponent(out MountBody body) || body.Tilt == null)
            {
                return;
            }

            Transform root = Group("Horses");
            float quarter = L.Stable.Width * 0.25f;
            Horse(L.Stable.ToWorld(-quarter * 1.5f, 0f, 0.1f), L.Stable.Yaw + 4f);
            Horse(L.Stable.ToWorld(-quarter * 0.5f, 0f, 0f), L.Stable.Yaw - 3f);
            Horse(L.Stable.ToWorld(quarter * 1.5f, 0f, 0.15f), L.Stable.Yaw + 2f);
            Horse(L.Paddock.ToWorld(0.6f, 0f, 1.2f), 38f);
            Horse(L.Paddock.ToWorld(-1.6f, 0f, -1.7f), 205f);
            MarkDontSave(root.gameObject);

            void Horse(Vector3 at, float yaw)
            {
                // In play these are real mounts with nobody on them, so anyone can walk up and ride.
                if (Application.isPlaying && kit.horse.TryGetComponent(out Mount prefab))
                {
                    Mount mount = Instantiate(prefab, root);
                    mount.transform.SetPositionAndRotation(at + Vector3.up * 0.02f, Quaternion.Euler(0f, yaw, 0f));
                    mount.name = "Horse";
                    return;
                }

                var go = new GameObject("Horse");
                go.transform.SetParent(root, false);
                go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                GameObject copy = Lobby.Display.Copy(body.Tilt.gameObject, go.transform);
                var solid = go.AddComponent<BoxCollider>();
                solid.center = new Vector3(0f, 1.05f, 0f);
                solid.size = new Vector3(0.6f, 1.3f, 2f);
                Lobby.Display.CopyLevels(kit.horse.GetComponent<LODGroup>(), body.Tilt, copy, go);
            }
        }
    }
}
