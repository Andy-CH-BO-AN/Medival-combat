using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Mounts;
using UnityEngine;
using L = MedievalCombat.Arena.FortressLayout;

namespace MedievalCombat.Arena
{
    /// <summary>Who lives here: sentries, archers on towers, walls, battlements and keep roof, cavalry and foot patrols, men at drill, smith, cook and grooms, who all keep the peace until struck; and the horses.</summary>
    public sealed partial class Fortress
    {
        private const float SmallestSeen = 0.018f;

        private void BuildGarrison()
        {
            if (kit.soldiers == null || kit.soldiers.Length == 0)
            {
                return;
            }

            if (forDuels)
            {
                BuildDuelGarrison();
            }
            else
            {
                BuildExploreGarrison();
            }
        }

        /// <summary>Light garrison for Duel_Fortress: 16 soldiers + 4 servants = 20.</summary>
        private void BuildDuelGarrison()
        {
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

            int knight = posts.Count; // one of the two before the keep's door
            foreach (float x in new[] { -3.1f, 1.1f })
            {
                Post(L.Keep.ToWorld(x, 0f, -9.3f), L.Forecourt.ToWorld(0f, 0f, -12f));
            }

            Post(L.Keep.ToWorld(-5.2f, KeepGround, -5.7f), L.Keep.ToWorld(-1f, 0f, -6f));
            Post(L.Keep.ToWorld(5.9f, KeepUpper, 5.8f), L.Keep.ToWorld(7f, 0f, 2f));
            Post(L.Keep.ToWorld(-6f, KeepRoof, 5f), L.Keep.ToWorld(-9f, 0f, 20f));
            Post(L.Training.ToWorld(0.2f, 0f, 1.5f), L.Training.ToWorld(0.8f, 0f, -1.3f));
            Post(L.Training.ToWorld(0.8f, 0f, -1.3f), L.Training.ToWorld(0.2f, 0f, 1.5f));
            Post(L.Barracks[1].ToWorld(1.6f, 0f, -5.4f), L.Barracks[1].ToWorld(-1f, 0f, -9f));
            Post(L.Barracks[0].ToWorld(-3.4f, BarracksFloor, -0.2f), L.Barracks[0].ToWorld(1f, 0f, -0.2f));

            Transform root = Group("Garrison");
            int total = posts.Count + 4;
            for (int i = 0; i < posts.Count; i++)
            {
                Arms arms = kit.arms != null && kit.arms.Length > 0 ? kit.arms[i % kit.arms.Length] : default;
                GameObject look = kit.soldiers[i % kit.soldiers.Length];
                if (i == knight)
                {
                    DressKnight(ref look, ref arms);
                }

                Man(root, look, posts[i], arms, arms.weapon != null, total);
            }

            SpawnServants(root, total);
        }

        /// <summary>
        /// Full 100-man garrison for Explore_Fortress (+ 4 servants = 104 total):
        /// 10 gate + 16 corner tower archers + 8 keep roof archers + 16 curtain wall archers +
        /// 8 gatehouse battlement archers + 12 keep/forecourt guards + 6 wall melee guards +
        /// 8 barracks & training + 4 facility guards + 4 yard foot patrol + 8 mounted cavalry patrol.
        /// </summary>
        private void BuildExploreGarrison()
        {
            Transform root = Group("Garrison");
            const int total = 104;
            int meleeIdx = 0, bowIdx = 0, cavIdx = 0;

            Arms NextMelee() => kit.arms != null && kit.arms.Length > 0 ? kit.arms[meleeIdx++ % kit.arms.Length] : default;
            Arms NextBow() => kit.bows != null && kit.bows.Length > 0
                ? new Arms { weapon = kit.bows[bowIdx++ % kit.bows.Length] }
                : NextMelee();
            Arms NextCavalry() => kit.cavalryArms != null && kit.cavalryArms.Length > 0
                ? kit.cavalryArms[cavIdx++ % kit.cavalryArms.Length]
                : NextMelee();
            GameObject NextSoldier() => kit.soldiers[_garrison.Count % kit.soldiers.Length];

            Transform Soldier(Vector3 at, Vector3 to, Arms arms, bool holdPost = false, bool knight = false)
            {
                GameObject look = NextSoldier();
                if (knight)
                {
                    DressKnight(ref look, ref arms);
                }

                return Man(root, look, (at, to), arms, arms.weapon != null, total, holdPost);
            }

            Vector3 OnGround(Vector3 p) => new Vector3(p.x, Ground(p.x, p.z), p.z);

            // 1. Gate guards (10): MainGate (2 inside + 2 outside + 2 bridgehead) + EastGate (2 inside + 2 outside).
            foreach (L.Gate gate in L.Gates)
            {
                L.Side side = L.Sides[gate.Side];
                Vector3 right = gate.Rotation * Vector3.right;
                Vector3 outDir = gate.Rotation * Vector3.forward;
                foreach (float x in new[] { -1f, 1f })
                {
                    Vector3 inside = side.At(gate.Along + x * (gate.ClearHalf + 0.75f), -L.WallThick - L.WalkWide - 0.9f);
                    Soldier(inside, inside + outDir * 6f, NextMelee());

                    Vector3 onBridge = gate.Position + gate.Rotation * new Vector3(x * (gate.ClearHalf - 0.45f), 0.08f, 3.25f);
                    Soldier(onBridge, onBridge + outDir * 8f, NextMelee());
                }
            }

            {
                Vector3 right = L.MainGate.Rotation * Vector3.right;
                Vector3 outDir = L.MainGate.Rotation * Vector3.forward;
                foreach (float x in new[] { -1f, 1f })
                {
                    Vector3 bridgeHead = OnGround(L.MainGate.Out(14.5f) + right * (x * 2.4f));
                    Soldier(bridgeHead, bridgeHead + outDir * 8f, NextMelee());
                }
            }

            // 2. Archers (48): corner towers, keep roof, curtain wall and gatehouse battlements.
            foreach ((Vector3 at, Vector3 facing) in ArcherPosts())
            {
                Soldier(at, at + facing * 20f, NextBow(), holdPost: true);
            }

            // 3. Keep & forecourt castle guards (12): 4 forecourt + 2 keep door + 3 ground floor + 3 upper floor.
            Soldier(L.Forecourt.ToWorld(-2.6f, 0f, -6.2f), L.Forecourt.ToWorld(-2.6f, 0f, -14f), NextMelee());
            Soldier(L.Forecourt.ToWorld(2.6f, 0f, -6.2f), L.Forecourt.ToWorld(2.6f, 0f, -14f), NextMelee());
            Soldier(L.Forecourt.ToWorld(-5.5f, 0f, 0.6f), L.Forecourt.ToWorld(0f, 0f, -2f), NextMelee());
            Soldier(L.Forecourt.ToWorld(5.5f, 0f, 0.6f), L.Forecourt.ToWorld(0f, 0f, -2f), NextMelee());
            foreach (float x in new[] { -3.1f, 1.1f })
            {
                Soldier(L.Keep.ToWorld(x, 0f, -9.3f), L.Forecourt.ToWorld(0f, 0f, -12f), NextMelee(), knight: x < 0f);
            }

            Soldier(L.Keep.ToWorld(-5.2f, KeepGround, -5.7f), L.Keep.ToWorld(-1f, KeepGround, -6f), NextMelee());
            Soldier(L.Keep.ToWorld(2.8f, KeepGround, -2.8f), L.Keep.ToWorld(-1f, KeepGround, -4f), NextMelee());
            Soldier(L.Keep.ToWorld(3.6f, KeepGround, 4.2f), L.Keep.ToWorld(1f, KeepGround, 2f), NextMelee());
            Soldier(L.Keep.ToWorld(5.9f, KeepUpper, 5.8f), L.Keep.ToWorld(7f, KeepUpper, 2f), NextMelee());
            Soldier(L.Keep.ToWorld(-5.2f, KeepUpper, -2.5f), L.Keep.ToWorld(0f, KeepUpper, -2.5f), NextMelee());
            Soldier(L.Keep.ToWorld(2.4f, KeepUpper, 1.4f), L.Keep.ToWorld(-1f, KeepUpper, 1.4f), NextMelee());

            // 4. Curtain wall melee defenders (6): guarding wall-walk stairs and gate approaches.
            foreach ((int s, float along) in new[] { (10, 7.5f), (10, 31.5f), (2, 4.5f), (2, 22f), (5, 11.2f), (3, 11.2f) })
            {
                L.Side side = L.Sides[s];
                Soldier(side.At(along, -L.WallThick - 0.35f, L.WallTop), side.At(along, 20f, L.WallTop), NextMelee(), holdPost: true);
            }

            // 5. Barracks & training yard soldiers (8): 4 at barracks + 4 drilling in training yard.
            Soldier(L.Barracks[0].ToWorld(-3.4f, BarracksFloor, -0.2f), L.Barracks[0].ToWorld(1f, BarracksFloor, -0.2f), NextMelee());
            Soldier(L.Barracks[0].ToWorld(1.6f, 0f, -5.2f), L.Barracks[0].ToWorld(0f, 0f, -10f), NextMelee());
            Soldier(L.Barracks[1].ToWorld(1.6f, 0f, -5.4f), L.Barracks[1].ToWorld(-1f, 0f, -9f), NextMelee());
            Soldier(L.Barracks[2].ToWorld(1.6f, 0f, -5.2f), L.Barracks[2].ToWorld(0f, 0f, -10f), NextMelee());
            Soldier(L.Training.ToWorld(0.2f, 0f, 1.5f), L.Training.ToWorld(0.8f, 0f, -1.3f), NextMelee());
            Soldier(L.Training.ToWorld(0.8f, 0f, -1.3f), L.Training.ToWorld(0.2f, 0f, 1.5f), NextMelee());
            Soldier(L.Training.ToWorld(-2.6f, 0f, 1.8f), L.Training.ToWorld(-2.2f, 0f, -1.6f), NextMelee());
            Soldier(L.Training.ToWorld(-2.2f, 0f, -1.6f), L.Training.ToWorld(-2.6f, 0f, 1.8f), NextMelee());

            // 6. Facility guards (4): paddock/stable, smithy, storehouse, well/shed.
            Soldier(L.Paddock.ToWorld(-3.4f, 0f, -4.4f), L.Paddock.ToWorld(-3.4f, 0f, -12f), NextMelee());
            Soldier(L.Smithy.ToWorld(-3.2f, 0f, -2.5f), L.Smithy.ToWorld(-10f, 0f, -2.5f), NextMelee());
            Soldier(L.Store.ToWorld(0f, 0f, -4.6f), L.Store.ToWorld(0f, 0f, -12f), NextMelee());
            Soldier(L.Well + new Vector3(-2.6f, 0f, -1.8f), Vector3.zero, NextMelee());

            // 7. Inner yard foot patrol (4): walking a closed patrol loop around the bailey.
            Vector3[] yardLoop =
            {
                new Vector3(-16f, 0f, -8f), new Vector3(-16f, 0f, 12f), new Vector3(-2f, 0f, 10f),
                new Vector3(18f, 0f, 8f), new Vector3(23f, 0f, -8f), new Vector3(6f, 0f, -20f),
                new Vector3(-10f, 0f, -18f),
            };
            for (int i = 0; i < 4; i++)
            {
                int start = (i * yardLoop.Length) / 4;
                int next = (start + 1) % yardLoop.Length;
                Transform g = Soldier(yardLoop[start], yardLoop[next], NextMelee());
                if (g != null && Application.isPlaying)
                {
                    g.gameObject.AddComponent<TownPatrol>().Configure(yardLoop, start, loop: true, pace: 1.5f);
                }
            }

            // 8. Mounted cavalry patrols (8): 4 outer perimeter + 2 gate road patrols + 2 inner yard patrol.
            GameObject mountPrefab = kit.armouredHorse != null ? kit.armouredHorse : kit.horse;

            var outerLoop = new Vector3[L.Corners.Length];
            for (int i = 0; i < L.Corners.Length; i++)
            {
                Vector2 c = L.Corners[i].At;
                Vector2 outV = c.normalized * (c.magnitude + 20f);
                outerLoop[i] = new Vector3(outV.x, Ground(outV.x, outV.y), outV.y);
            }

            for (int i = 0; i < 4; i++)
            {
                int start = (i * outerLoop.Length) / 4;
                int next = (start + 1) % outerLoop.Length;
                SpawnCavalry(root, outerLoop, start, loop: true, NextSoldier(), NextCavalry(), mountPrefab, total);
            }

            Vector3[] mainRoadPatrol =
            {
                OnGround(L.MainGate.Out(18f)), OnGround(new Vector3(-26f, 0f, -66f)),
                OnGround(new Vector3(-34f, 0f, -84f)), OnGround(new Vector3(-37f, 0f, -108f)),
            };
            SpawnCavalry(root, mainRoadPatrol, 0, loop: false, NextSoldier(), NextCavalry(), kit.horse != null ? kit.horse : mountPrefab, total);

            Vector3[] eastRoadPatrol =
            {
                OnGround(L.EastGate.Out(18f)), OnGround(new Vector3(78f, 0f, 2f)),
                OnGround(new Vector3(92f, 0f, 6f)), OnGround(new Vector3(114f, 0f, 14f)),
            };
            SpawnCavalry(root, eastRoadPatrol, 0, loop: false, NextSoldier(), NextCavalry(), kit.horse != null ? kit.horse : mountPrefab, total);

            var innerRing = new Vector3[8];
            for (int i = 0; i < innerRing.Length; i++)
            {
                float a = i * Mathf.PI * 2f / innerRing.Length;
                innerRing[i] = new Vector3(Mathf.Cos(a) * 11.5f, 0f, Mathf.Sin(a) * 11.5f);
            }

            foreach (int start in new[] { 0, 4 })
            {
                SpawnCavalry(root, innerRing, start, loop: true, NextSoldier(), NextCavalry(), mountPrefab, total);
            }

            SpawnServants(root, total);
        }

        /// <summary>Makes this guard the knight who watches over the fortress; he stays who he is while there is no such knight.</summary>
        private static void DressKnight(ref GameObject look, ref Arms arms)
        {
            if (Stock.TryDress(TownBook.Knight, out GameObject knight, out WeaponDefinition weapon, out ShieldDefinition shield))
            {
                look = knight;
                arms = new Arms { weapon = weapon, shield = shield };
            }
        }

        /// <summary>
        /// Where archers stand, and the way they look: 16 on the corner towers, 8 on the keep's roof, 16 along the
        /// curtain wall and 8 on the gatehouses.
        /// </summary>
        public IEnumerable<(Vector3 at, Vector3 facing)> ArcherPosts()
        {
            // Watchtower / corner tower archers (16): 2 on each of the 8 corner towers (7 Roofed + 1 Square).
            for (int i = 0; i < L.Corners.Length; i++)
            {
                L.Corner corner = L.Corners[i];
                if (corner.Tower == L.Tower.None)
                {
                    continue;
                }

                Quaternion a = L.Sides[i].Rotation, b = L.Sides[(i + L.Sides.Length - 1) % L.Sides.Length].Rotation;
                Quaternion turn = Quaternion.Slerp(a, b, 0.5f);
                bool square = corner.Tower == L.Tower.Square;
                Vector3 center = new Vector3(corner.At.x, 0f, corner.At.y) + turn * Vector3.forward * (square ? SquareOut : RoundOut);
                float floorY = square ? 9.64f : 8.4f + i % 3 * 0.55f + 0.22f;
                float r = 2.55f;
                foreach (float deg in new[] { -36f, 36f })
                {
                    Vector3 dir = turn * Quaternion.Euler(0f, deg, 0f) * Vector3.forward;
                    Vector3 at = center + dir * r + Vector3.up * floorY;
                    yield return (at, dir);
                }
            }

            // Keep roof archers (8): 2 along each of the 4 parapets of the keep roof.
            (float x, float z, float fx, float fz)[] roofArchers =
            {
                (-5.5f, -6.2f, -5.5f, -24f), (3.5f, -6.2f, 3.5f, -24f),
                (-5.5f, 6.2f, -5.5f, 24f), (3.5f, 6.2f, 3.5f, 24f),
                (-8.2f, -2.5f, -24f, -2.5f), (-8.2f, 3.0f, -24f, 3.0f),
                (8.2f, -2.5f, 24f, -2.5f), (8.2f, 3.0f, 24f, 3.0f),
            };
            foreach (var r in roofArchers)
            {
                yield return (L.Keep.ToWorld(r.x, KeepRoof, r.z), (L.Keep.ToWorld(r.fx, 0f, r.fz) - L.Keep.ToWorld(r.x, 0f, r.z)).normalized);
            }

            // Curtain wall archers (16): evenly distributed along the 9 non-gate wall walks.
            int[] doubleSides = { 0, 1, 3, 5, 6, 7, 8 };
            foreach (int s in doubleSides)
            {
                L.Side side = L.Sides[s];
                int next = (s + 1) % L.Corners.Length;
                float lo = side.Start(-L.WallThick) + ClearOfTower(next) + 1.5f;
                float hi = side.End(-L.WallThick) - ClearOfTower(s) - 1.5f;
                foreach (float t in new[] { 0.30f, 0.70f })
                {
                    float along = Mathf.Lerp(lo, hi, t);
                    yield return (side.At(along, -L.WallThick - 0.32f, L.WallTop), side.Rotation * Vector3.forward);
                }
            }

            foreach (int s in new[] { 4, 9 })
            {
                L.Side side = L.Sides[s];
                int next = (s + 1) % L.Corners.Length;
                float lo = side.Start(-L.WallThick) + ClearOfTower(next) + 1.5f;
                float hi = side.End(-L.WallThick) - ClearOfTower(s) - 1.5f;
                float along = (lo + hi) * 0.5f;
                yield return (side.At(along, -L.WallThick - 0.32f, L.WallTop), side.Rotation * Vector3.forward);
            }

            // Gatehouse battlement archers (8): 2 along the front parapet of each of the 4 gatehouse flanking towers.
            const float gateMiddle = (-L.WallThick + 2.9f) * 0.5f;
            foreach (L.Gate gate in L.Gates)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    float cx = side * (gate.ClearHalf + gate.TowerHalf);
                    foreach (float ox in new[] { -0.85f, 0.85f })
                    {
                        Vector3 at = gate.Position + gate.Rotation * new Vector3(cx + ox, gate.TowerTop + 0.04f, gateMiddle + 1.65f);
                        yield return (at, gate.Rotation * Vector3.forward);
                    }
                }
            }
        }

        /// <summary>
        /// High-ground archer posts on the two gates' flanking towers and the corner watchtowers beside those two
        /// walls, for a siege: 3 along the front parapet of each gatehouse tower, then 3 on each flanking corner tower.
        /// </summary>
        public IEnumerable<(Vector3 at, Vector3 facing, int side)> GateTowerArcherPosts()
        {
            const float gateMiddle = (-L.WallThick + 2.9f) * 0.5f;
            foreach (L.Gate gate in L.Gates)
            {
                float spread = gate.TowerHalf > 2.1f ? 1.1f : 0.95f;
                foreach (float side in new[] { -1f, 1f })
                {
                    float cx = side * (gate.ClearHalf + gate.TowerHalf);
                    foreach (float ox in new[] { 0f, -spread, spread })
                    {
                        Vector3 at = gate.Position + gate.Rotation * new Vector3(cx + ox, gate.TowerTop + 0.04f, gateMiddle + 1.65f);
                        yield return (at, gate.Rotation * Vector3.forward, gate.Side);
                    }
                }
            }

            var seenCorners = new HashSet<int>();
            foreach (L.Gate gate in L.Gates)
            {
                int[] corners = { gate.Side, (gate.Side + 1) % L.Corners.Length };
                foreach (int i in corners)
                {
                    L.Corner corner = L.Corners[i];
                    if (corner.Tower == L.Tower.None || !seenCorners.Add(i))
                    {
                        continue;
                    }

                    Quaternion a = L.Sides[i].Rotation, b = L.Sides[(i + L.Sides.Length - 1) % L.Sides.Length].Rotation;
                    Quaternion turn = Quaternion.Slerp(a, b, 0.5f);
                    bool square = corner.Tower == L.Tower.Square;
                    Vector3 center = new Vector3(corner.At.x, 0f, corner.At.y) + turn * Vector3.forward * (square ? SquareOut : RoundOut);
                    float floorY = square ? 9.64f : 8.4f + i % 3 * 0.55f + 0.22f;
                    const float r = 2.55f;
                    foreach (float deg in new[] { 0f, -38f, 38f })
                    {
                        Vector3 dir = turn * Quaternion.Euler(0f, deg, 0f) * Vector3.forward;
                        yield return (center + dir * r + Vector3.up * floorY, dir, gate.Side);
                    }
                }
            }
        }

        private void SpawnCavalry(Transform root, Vector3[] route, int start, bool loop, GameObject look, Arms arms, GameObject mountPrefab, int total)
        {
            int next = loop ? (start + 1) % route.Length : Mathf.Min(start + 1, route.Length - 1);
            Transform g = Man(root, look, (route[start], route[next]), arms, arms.weapon != null, total);
            if (g != null && Application.isPlaying)
            {
                if (mountPrefab != null)
                {
                    TownFighter.Mount(g.GetComponent<MeleeCombatant>(), mountPrefab, root, g.position, g.rotation);
                }

                g.gameObject.AddComponent<TownPatrol>().Configure(route, start, loop, pace: 3.6f);
            }
        }

        private void SpawnServants(Transform root, int total)
        {
            if (kit.servants == null || kit.servants.Length == 0)
            {
                return;
            }

            // At the anvil, at the pot over the fire, at the hay in the paddock, and in the keep's kitchen.
            Vector3 hay = L.Paddock.ToWorld(L.Paddock.Width * 0.5f - 1.5f, 0f, -L.Paddock.Depth * 0.5f + 1.5f);
            var trades = new (Vector3 at, Vector3 to, Chore chore)[]
            {
                (L.Smithy.ToWorld(0.5f, 0f, -0.95f), L.Smithy.ToWorld(0.5f, 0f, 3f), Chore.Hammer),
                (L.Kitchen.ToWorld(-1.9f, 0f, 2.55f), L.Kitchen.ToWorld(-1.9f, 0f, 0f), Chore.Stir),
                (hay + (L.Paddock.Position - hay).normalized * 2.05f, hay, Chore.Fork),
                (L.Keep.ToWorld(-6.6f, KeepGround, 4.4f), L.Keep.ToWorld(-9f, 0f, 4.7f), Chore.Sweep),
            };

            for (int i = 0; i < trades.Length; i++)
            {
                Transform one = Man(root, kit.servants[i % kit.servants.Length], (trades[i].at, trades[i].to), new Arms { weapon = kit.fists }, false, total);
                if (one == null)
                {
                    continue;
                }

                Townsperson.Dress(one.gameObject, i + 1);
                if (one.TryGetComponent(out RestingArms arms))
                {
                    arms.Do(trades[i].chore, i);
                }
            }
        }

        private Transform Man(Transform root, GameObject look, (Vector3 at, Vector3 to) post, Arms arms, bool armed, int total, bool holdPost = false)
        {
            if (look == null)
            {
                return null;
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
                return shown.transform;
            }

            var go = new GameObject($"Garrison {_garrison.Count} {look.name}");
            go.transform.SetParent(root, false);
            go.transform.SetLocalPositionAndRotation(post.at + Vector3.up * 0.03f, turn);
            TownVillagerBrain brain = TownFighter.Build(go, look, arms.weapon, arms.shield);
            brain.Configure(root, _garrison.Count, total, 97 * (_garrison.Count + 1));
            if (armed)
            {
                brain.StandGuard(holdPost);
            }
            else
            {
                go.AddComponent<RestingArms>();
            }

            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(SmallestSeen, go.GetComponent<SoldierBody>().Model.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
            _garrison.Add(go.transform);
            return go.transform;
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
                    Mount mount = Instantiate(prefab, root.TransformPoint(at + Vector3.up * 0.02f), root.rotation * Quaternion.Euler(0f, yaw, 0f), root);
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
