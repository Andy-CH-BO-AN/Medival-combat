using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using MedievalCombat.Raids;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The generated medieval town: layout invariants, SagaBurst villagers, rotating waterwheel,
    /// walkable market square and stone bridge, and free-roam mode.
    /// </summary>
    public class MedievalTownTests
    {
        private const string DuelTownPath = "Assets/_Project/Scenes/Duel_MedievalTown.unity";
        private const string ExploreTownPath = "Assets/_Project/Scenes/MedievalTown.unity";

        [Test]
        public void Layout_PalisadeRiverAndTerrainAreValid()
        {
            // Market square is level ground for duels.
            Assert.That(MedievalTownLayout.TerrainHeight(0f, 0f), Is.EqualTo(0f).Within(1e-3f));
            Assert.That(MedievalTownLayout.TerrainHeight(0f, -8.2f), Is.EqualTo(0f).Within(1e-3f));
            Assert.That(MedievalTownLayout.TerrainHeight(0f, 8.2f), Is.EqualTo(0f).Within(1e-3f));

            // River carves below the water surface under the stone bridge.
            Vector3 bridge = MedievalTownLayout.BridgeCenter;
            Assert.That(MedievalTownLayout.TerrainHeight(bridge.x, bridge.z), Is.LessThan(MedievalTownLayout.WaterSurfaceY));

            // Countryside hills rise beyond the village.
            Assert.That(MedievalTownLayout.TerrainHeight(0f, 140f), Is.GreaterThan(4f));

            // Four gate openings on the palisade oval.
            Assert.That(MedievalTownLayout.Gates.Length, Is.EqualTo(4));
            foreach (MedievalTownLayout.GateSpec gate in MedievalTownLayout.Gates)
            {
                Assert.That(MedievalTownLayout.InGateGap(gate.AngleDeg * Mathf.Deg2Rad), Is.True, gate.Name);
            }
        }

        [UnityTest]
        public IEnumerator DuelTown_HasArchitectureVillagersBridgeAndWalkableGround()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(DuelTownPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            MedievalTown town = Object.FindAnyObjectByType<MedievalTown>();
            Assert.That(town, Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<DuelMatch>(), Is.Not.Null);

            // Generated meshes have finite bounds.
            Assert.That(town.Generated.childCount, Is.GreaterThan(15));
            foreach (MeshFilter mf in town.Generated.GetComponentsInChildren<MeshFilter>())
            {
                Assert.That(mf.sharedMesh, Is.Not.Null, mf.name);
                Vector3 size = mf.sharedMesh.bounds.size;
                Assert.That(float.IsNaN(size.x) || float.IsNaN(size.y) || float.IsNaN(size.z), Is.False, $"{mf.name} finite bounds");
            }

            // Realistic 3-LOD animated cows and sheep in the pen and countryside pastures.
            Assert.That(town.Livestock.Count, Is.GreaterThanOrEqualTo(18), "cows and sheep placed in pen and pastures");
            foreach (Transform animal in town.Livestock)
            {
                LODGroup lod = animal.GetComponent<LODGroup>();
                Assert.That(lod, Is.Not.Null, $"{animal.name} has LODGroup");
                Assert.That(lod.lodCount, Is.EqualTo(3), $"{animal.name} has LOD0/LOD1/LOD2");
                Assert.That(animal.GetComponentInChildren<Animator>(), Is.Not.Null, $"{animal.name} animated");
                AssertDrawnSolid(animal);
            }

            // Real SagaBurst character villagers (skinned meshes + animators + slashable hit zones & ragdoll!).
            Assert.That(town.Villagers.Count, Is.GreaterThanOrEqualTo(12));
            Assert.That(town.Guards.Count, Is.EqualTo(0), "duel medieval town spawns no guards");
            foreach (Transform villager in town.Villagers)
            {
                var smr = villager.GetComponentInChildren<SkinnedMeshRenderer>();
                Assert.That(smr, Is.Not.Null, $"{villager.name} uses a real skinned character model");
                Assert.That(smr.sharedMesh.vertexCount, Is.GreaterThan(1000), $"{villager.name} detailed mesh");
                Assert.That(villager.GetComponentInChildren<Animator>(), Is.Not.Null, $"{villager.name} animated");
                AssertDrawnSolid(villager);
                Assert.That(villager.GetComponent<Health>(), Is.Not.Null, $"{villager.name} has Health");
                Assert.That(villager.GetComponent<HitReactions>(), Is.Not.Null, $"{villager.name} has HitReactions");
                Assert.That(villager.GetComponentsInChildren<HitZone>().Length, Is.GreaterThanOrEqualTo(10), $"{villager.name} body hit zones");
            }

            // Slashing a villager's head kills them and turns them into a ragdoll.
            Transform targetVillager = town.Villagers[0];
            Health vHealth = targetVillager.GetComponent<Health>();
            Mannequin vMannequin = targetVillager.GetComponent<Mannequin>();
            vHealth.ApplyHit(new HitInfo(BodyZone.Head, 1000f, true, targetVillager.position + Vector3.up * 1.6f, Vector3.forward, 8f, null, null));
            yield return null;
            Assert.That(vHealth.IsDead, Is.True, "headshot kills villager");
            Assert.That(vMannequin.IsLimp, Is.True, "killed villager collapses into ragdoll");

            // River water uses our custom animated URP RiverWater shader.
            Transform water = town.Generated.Find("Water");
            Assert.That(water, Is.Not.Null, "river water mesh");
            Mesh waterMesh = water.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(waterMesh.tangents.Length, Is.EqualTo(waterMesh.vertexCount), "the ripples need tangents");
            Material waterMat = water.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(waterMat.shader.name, Is.EqualTo("MedievalCombat/RiverWater"));
            Assert.That(waterMat.GetTexture("_BumpMap"), Is.Not.Null);

            // Realistic branching 3-LOD oak trees & bushes using MedievalCombat/Vegetation.
            LODGroup[] treeLods = town.Generated.GetComponentsInChildren<LODGroup>().Where(g => g.name.StartsWith("TownTree_")).ToArray();
            Assert.That(treeLods.Length, Is.GreaterThan(80), "village oaks, bushes and hillside woods");
            Assert.That(treeLods[0].lodCount, Is.EqualTo(TownTreeMesh.Levels));
            Material leafMat = treeLods[0].GetLODs()[0].renderers[0].sharedMaterial;
            Assert.That(leafMat.shader.name, Is.EqualTo("MedievalCombat/Vegetation"));
            Assert.That(leafMat.GetTexture("_BaseMap"), Is.Not.Null, "oak leaf-spray atlas");

            // Waterwheel exists and turns in play mode.
            Assert.That(town.Waterwheel, Is.Not.Null);
            Quaternion wheelBefore = town.Waterwheel.localRotation;
            yield return new WaitForSeconds(0.25f);
            Assert.That(Quaternion.Angle(wheelBefore, town.Waterwheel.localRotation), Is.GreaterThan(0.5f), "waterwheel spins");

            // Packed-dirt ground in the market square, clear line of sight between duel spawns.
            Assert.That(Physics.Raycast(new Vector3(0f, 5f, 0f), Vector3.down, out RaycastHit floor, 10f), Is.True);
            Assert.That(floor.point.y, Is.EqualTo(0f).Within(0.05f));
            Assert.That(Surface.Of(floor.collider), Is.EqualTo(SurfaceKind.Dirt));

            // Stone bridge deck spans above the water surface.
            Vector3 bridge = MedievalTownLayout.BridgeCenter;
            RaycastHit[] bridgeHits = Physics.RaycastAll(bridge + Vector3.up * 8f, Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit deck = bridgeHits.OrderBy(h => h.distance).First();
            Assert.That(deck.point.y, Is.GreaterThan(MedievalTownLayout.WaterSurfaceY + 1.0f), "bridge rises over the river");
            Assert.That(Surface.Of(deck.collider), Is.EqualTo(SurfaceKind.Stone));

            // Rebuilding replaces cleanly without stacking.
            int villagerCount = town.Villagers.Count;
            town.Rebuild();
            yield return null;
            Assert.That(town.transform.childCount, Is.EqualTo(1));
            Assert.That(town.Villagers.Count, Is.EqualTo(villagerCount));
        }

        [UnityTest]
        public IEnumerator Town_ClosesItsGablesGrowsGrassAndTakesTheWeather()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ExploreTownPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            MedievalTown town = Object.FindAnyObjectByType<MedievalTown>();

            // Every gable triangle stands on its wall: plaster reaches up under the ridges.
            Mesh plaster = town.Generated.Find("Plaster").GetComponent<MeshFilter>().sharedMesh;
            Mesh thatch = town.Generated.Find("RoofThatch").GetComponent<MeshFilter>().sharedMesh;
            Assert.That(plaster.bounds.max.y, Is.GreaterThan(thatch.bounds.max.y * 0.6f), "gables rise into the roof");
            Assert.That(plaster.bounds.min.y, Is.GreaterThan(-0.5f), "and do not hang below the ground");

            // Real blades of grass in the fields.
            LODGroup[] meadow = town.Generated.Find("Meadow").GetComponentsInChildren<LODGroup>();
            Assert.That(meadow.Length, Is.GreaterThan(200));
            Assert.That(meadow[0].GetLODs()[0].renderers[0].sharedMaterial.IsKeywordEnabled("_FIELD_GRASS"), Is.True);

            // The weather finds what it wets and where the ground is.
            IWeatherScenery scenery = town;
            foreach (string part in scenery.GroundParts)
            {
                Assert.That(town.Generated.Find(part), Is.Not.Null, part);
            }

            Assert.That(scenery.GroundHeight(new Vector3(0f, 9f, 0f)), Is.EqualTo(0f).Within(0.01f));
            Assert.That(scenery.GroundHeight(new Vector3(0f, 9f, 140f)), Is.GreaterThan(4f));

            // From the road onto the bridge, over it and off again: no step, and nothing sticks up through the deck.
            Mesh masonry = town.Generated.Find("StoneWall").GetComponent<MeshFilter>().sharedMesh;
            var stones = new GameObject("masonry").AddComponent<MeshCollider>();
            stones.sharedMesh = masonry;
            Physics.SyncTransforms();
            float before = float.NaN;
            for (float along = -1.15f; along <= 1.3f; along += 0.01f)
            {
                Vector3 at = MedievalTownLayout.BridgeEnd(along);
                Assert.That(MedievalTownLayout.RoadGap(at.x, at.z) < 0f || Mathf.Abs(along) < 1f, Is.True, $"the road leads to the bridge at {along:0.00}");
                float floor = float.NegativeInfinity;
                foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * 2.4f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider != stones)
                    {
                        floor = Mathf.Max(floor, hit.point.y);
                    }
                }

                Assert.That(float.IsNaN(before) || Mathf.Abs(floor - before) < 0.06f, Is.True, $"step of {floor - before:0.00} m at {along:0.00}");
                before = floor;
                if (stones.Raycast(new Ray(at + Vector3.up * 2.4f, Vector3.down), out RaycastHit block, 6f))
                {
                    Assert.That(block.point.y, Is.LessThan(floor + 0.01f), $"masonry above the deck at {along:0.00}");
                }
            }

            Object.Destroy(stones.gameObject);

            // The edge of the world stops feet, but is no surface to hit.
            Assert.That(town.Generated.Find("Boundary").GetComponent<InvisibleWall>(), Is.Not.Null);
        }

        /// <summary>A pass that does not compile leaves people in fur without the shadow or depth cut to their tufts.</summary>
        [Test]
        public void PeopleInFur_CompileInEveryPass_OnMetal()
        {
#if UNITY_EDITOR
            var passes = UnityEditor.ShaderUtil.GetShaderData(Shader.Find("MedievalCombat/FolkLit")).GetSubshader(0);
            Assert.That(passes.PassCount, Is.GreaterThan(0));
            for (int i = 0; i < passes.PassCount; i++)
            {
                var pass = passes.GetPass(i);
                var made = pass.CompileVariant(UnityEditor.Rendering.ShaderType.Fragment, new[] { "_FUR" },
                    UnityEditor.Rendering.ShaderCompilerPlatform.Metal, UnityEditor.BuildTarget.StandaloneOSX);
                Assert.That(made.Success, Is.True, $"{pass.Name}: {string.Join("; ", System.Array.ConvertAll(made.Messages, m => m.message))}");
            }
#else
            Assert.Ignore("needs the editor's shader compiler");
#endif
        }

        [Test]
        public void WhoHasNoTools_DoesNotMimeHisWork_AndSaysThatTheSceneIsOld()
        {
            var man = new GameObject("Man of an old scene");
            var arms = man.AddComponent<RestingArms>();
            LogAssert.Expect(LogType.Warning, new Regex("Build All Scenes"));
            arms.Do(Chore.Chop, 0f);
            Assert.That(arms.Doing, Is.EqualTo(Chore.Wait));
            arms.Do(Chore.Sack, 0f);
            Assert.That(arms.Doing, Is.EqualTo(Chore.None));
            arms.Do(Chore.Talk, 0f);
            Assert.That(arms.Doing, Is.EqualTo(Chore.Talk), "that needs none");
            Object.DestroyImmediate(man);
        }

        [UnityTest]
        public IEnumerator TownVillagers_AreBusy_DropItInABrawl_AndCalmDownOnceTheirEnemyIsDead()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ExploreTownPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return new WaitForSeconds(0.5f);
            MedievalTown town = Object.FindAnyObjectByType<MedievalTown>();
            PlayerCombatInput player = Object.FindAnyObjectByType<PlayerCombatInput>();
            player.GetComponent<MedievalCombat.Characters.FirstPersonMotor>().Teleport(new Vector3(-7.5f, 0f, -1.5f), 0f); // the market
            TownVillagerBrain[] brains = NearTo(town, new Vector3(-7.5f, 0f, -1.5f));
            foreach (TownVillagerBrain brain in brains)
            {
                Townsperson one = Townsperson.Of(brain.gameObject);
                Assert.That(one != null && one.Tools != null, Is.True, $"{brain.name} has no tools: run Medieval Combat > Build All Scenes");
                Assert.That(brain.GetComponent<RestingArms>().IsBusy, Is.True, $"{brain.name} has something to do");
                Animator animator = brain.GetComponentInChildren<Animator>();
                foreach (HumanBodyBones hand in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                {
                    float aside = brain.transform.InverseTransformPoint(animator.GetBoneTransform(hand).position).x;
                    Assert.That(Mathf.Abs(aside), Is.LessThan(0.55f), $"{brain.name} holds an arm out"); // as the bare clips do
                }
            }

            brains[0].GetComponent<Health>().ApplyHit(new HitInfo(BodyZone.Head, 1000f, true, brains[0].transform.position + Vector3.up * 1.6f,
                Vector3.forward, 8f, player.gameObject, null));
            yield return null;
            Assert.That(brains[1].IsProvoked, Is.True);
            float drops = Time.time + 1f;
            while (brains.Skip(1).Any(b => b.GetComponent<RestingArms>().IsBusy))
            {
                Assert.That(Time.time, Is.LessThan(drops), "somebody works on in a brawl");
                yield return null;
            }

            player.GetComponent<Health>().ApplyHit(new HitInfo(BodyZone.Head, 10000f, true, player.transform.position + Vector3.up * 1.6f,
                Vector3.forward, 8f, brains[1].gameObject, null));
            float deadline = Time.time + 9f;
            while (Time.time < deadline && brains.Skip(1).Any(b => b.IsProvoked))
            {
                yield return null;
            }

            Assert.That(brains.Skip(1).Any(b => b.IsProvoked), Is.False, "the town settles once its enemy is down");
        }

        [UnityTest]
        public IEnumerator TownExplore_LoadsPlayerWithoutOpponent()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ExploreTownPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            Assert.That(Object.FindAnyObjectByType<MedievalTown>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<PlayerCombatInput>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<MenuLoadout>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<DuelMatch>(), Is.Null, "free-roam has no duel match");
            Assert.That(Object.FindAnyObjectByType<DuelistBrain>(), Is.Null, "free-roam has no hostile duellist");
        }

        [UnityTest]
        public IEnumerator TownVillagers_StartPeaceful_RetaliateBareHandedWhenOneIsHit_AndJoinInWhereverYouRun()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ExploreTownPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            MedievalTown town = Object.FindAnyObjectByType<MedievalTown>();
            PlayerCombatInput player = Object.FindAnyObjectByType<PlayerCombatInput>();
            Assert.That(town, Is.Not.Null);
            Assert.That(player, Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<DuelistBrain>(), Is.Null, "villagers must not use DuelistBrain");

            // Place player inside the market square near the villagers.
            var playerMotor = player.GetComponent<MedievalCombat.Characters.FirstPersonMotor>();
            playerMotor.Teleport(new Vector3(-7.5f, 0f, -1.5f), 0f);
            yield return null;

            TownVillagerBrain[] brains = NearTo(town, player.transform.position);
            Assert.That(brains.Length, Is.GreaterThanOrEqualTo(12));
            foreach (TownVillagerBrain brain in brains)
            {
                Assert.That(brain, Is.Not.Null);
                Assert.That(brain.IsProvoked, Is.False, $"{brain.name} starts peaceful");
                MeleeCombatant combatant = brain.GetComponent<MeleeCombatant>();
                Assert.That(combatant, Is.Not.Null, $"{brain.name} has MeleeCombatant");
                Assert.That(combatant.Weapon, Is.Not.Null, $"{brain.name} armed with fists");
                Assert.That(combatant.Weapon.IsBareHanded, Is.True, $"{brain.name} fights bare-handed");
            }

            // Record initial distances of other villagers to the player, then strike the nearest.
            TownVillagerBrain victim = brains[0];
            TownVillagerBrain[] others = brains.Skip(1).ToArray();
            float[] initialDistances = others
                .Select(b => Vector3.Distance(b.transform.position, player.transform.position))
                .ToArray();

            victim.GetComponent<Health>().ApplyHit(new HitInfo(
                BodyZone.Head, 1000f, true,
                victim.transform.position + Vector3.up * 1.6f, Vector3.forward, 8f,
                player.gameObject, null));
            yield return null;

            Assert.That(victim.GetComponent<Health>().IsDead, Is.True, "victim killed");
            int provokedOthers = others.Count(b => b.IsProvoked && b.Target == player.transform);
            Assert.That(provokedOthers, Is.EqualTo(others.Length), "all other living villagers are provoked");

            // Wait up to 4 seconds for nearby villagers to close in and throw bare-handed attacks.
            float deadline = Time.time + 4f;
            while (Time.time < deadline && others.All(b => b.AttacksStarted == 0))
            {
                yield return null;
            }

            int movedCloser = 0;
            for (int i = 0; i < others.Length; i++)
            {
                float now = Vector3.Distance(others[i].transform.position, player.transform.position);
                if (now < initialDistances[i] - 0.5f)
                {
                    movedCloser++;
                }
            }

            Assert.That(movedCloser, Is.GreaterThanOrEqualTo(3), "multiple villagers closed in on the player");
            Assert.That(others.Sum(b => b.AttacksStarted), Is.GreaterThan(0), "at least one villager threw a bare-handed attack");
            foreach (TownVillagerBrain other in others)
            {
                Health h = other.GetComponent<Health>();
                Assert.That(h.Current, Is.EqualTo(h.Max), $"{other.name} must not take friendly fire from fellow villagers");
            }

            // Those too far off to have joined do so once he turns up near them.
            TownVillagerBrain far = town.Villagers.Select(v => v.GetComponent<TownVillagerBrain>()).Where(b => !brains.Contains(b))
                .OrderByDescending(b => Vector3.Distance(b.transform.position, player.transform.position)).First();
            Assert.That(far.IsProvoked, Is.False, $"{far.name} is out of reach of it all");
            playerMotor.Teleport(far.transform.position + far.transform.forward * 3f, 0f);
            float joins = Time.time + 1f;
            while (!far.IsProvoked)
            {
                Assert.That(Time.time, Is.LessThan(joins), $"{far.name} does not mind him");
                yield return null;
            }

            Assert.That(far.Target, Is.EqualTo(player.transform));
        }

        /// <summary>
        /// The guards on their round are heard to walk, and the villagers who come at him to swing, and they
        /// leave footprints. Waits for one guard's step and for the first villager to get to him.
        /// </summary>
        [UnityTest]
        public IEnumerator Townspeople_AreHeard_AndLeaveFootprints()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ExploreTownPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            MedievalTown town = Object.FindAnyObjectByType<MedievalTown>();
            PlayerCombatInput player = Object.FindAnyObjectByType<PlayerCombatInput>();
            player.GetComponent<MedievalCombat.Characters.FirstPersonMotor>().Teleport(new Vector3(-7.5f, 0f, -1.5f), 0f);
            yield return null;

            // He stands still and strikes nobody: what is heard away from him is theirs.
            int steps = 0, swings = 0;
            Object.FindAnyObjectByType<CombatAudio>().Played += (id, at) =>
            {
                bool his = Vector3.ProjectOnPlane(at - player.transform.position, Vector3.up).magnitude < 0.3f;
                steps += !his && (id == SoundId.StepSand || id == SoundId.StepStone) ? 1 : 0;
                swings += !his && id == SoundId.Whoosh ? 1 : 0;
            };
            float end = Time.time + 5f;
            while (steps == 0)
            {
                Assert.That(Time.time, Is.LessThan(end), "no guard on his round is heard");
                yield return null;
            }

            var marks = Object.FindAnyObjectByType<SandMarks>();
            int before = marks.FootprintCount;
            Transform victim = town.Villagers[0];
            victim.GetComponent<Health>().ApplyHit(new HitInfo(BodyZone.Head, 1000f, true, victim.position + Vector3.up * 1.6f,
                Vector3.forward, 8f, player.gameObject, null));
            end = Time.time + 6f;
            while (swings == 0 || marks.FootprintCount < before + 5) // more than he leaves himself, pushed about
            {
                Assert.That(Time.time, Is.LessThan(end), $"{swings} swings heard, {marks.FootprintCount - before} footprints");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ExploreTown_HasThirtyGuards_WithCavalryAndWatchtowerArchers()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ExploreTownPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            MedievalTown town = Object.FindAnyObjectByType<MedievalTown>();
            Assert.That(town, Is.Not.Null);
            Assert.That(town.Villagers.Count, Is.EqualTo(27), "16 bare-handed villagers in the streets and 11 in the houses");
            Assert.That(town.Guards.Count, Is.EqualTo(30), "explore medieval town spawns 30 guards");

            TownVillagerBrain[] guards = town.Guards.Select(g => g.GetComponent<TownVillagerBrain>()).ToArray();
            Assert.That(guards.All(b => b != null && b.IsArmed && !b.IsProvoked), Is.True, "all 30 guards start armed and peaceful");
            Assert.That(guards.Count(b => b.GetComponent<MeleeCombatant>().HasBow && b.HoldsPost), Is.EqualTo(7), "3 watchtower + 4 gatehouse archers");
            Assert.That(guards.Count(b => b.GetComponent<MeleeCombatant>().Ride != null), Is.EqualTo(4), "4 mounted cavalry patrols");
            Assert.That(guards.Count(b => b.name.EndsWith(TownBook.Knight.Look)), Is.EqualTo(1), "the knight watches over the town");
        }

        /// <summary>Patrols go straight from point to point, and guards are called to the gates: a house in the way holds them for good.</summary>
        [UnityTest]
        public IEnumerator ExploreTown_NoGuardIsShutIn_PatrolsHaveAClearWay_AndEveryGateCanBeHeld()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ExploreTownPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            MedievalTown town = Object.FindAnyObjectByType<MedievalTown>();
            RaidPlan plan = RaidPlan.Of(town.gameObject);
            NavGround ground = NavGround.Build(plan.Ground);
            var wrong = new List<string>();
            foreach (Entrance gate in plan.Entrances)
            {
                if (!ground.TryPlace(gate.Inside, false, out Vector3 place, 0.5f) || !ground.IsReachable(place, plan.Middle, false))
                {
                    wrong.Add($"nobody gets to {gate.Inside} to hold the gate at {gate.Gate}");
                }
            }

            int patrols = 0;
            foreach (Transform guard in town.Guards)
            {
                if (guard.GetComponent<TownVillagerBrain>().HoldsPost)
                {
                    continue; // up on a tower
                }

                Mount mount = guard.GetComponent<MeleeCombatant>().Ride;
                bool riding = mount != null;
                Vector3 at = riding ? mount.transform.position : guard.position;
                if (!ground.TryPlace(at, riding, out _, 0.5f)) // one who leans on a wall is nearly that far from where the ground begins
                {
                    wrong.Add($"{guard.name} stands in something at {at}");
                }

                wrong.AddRange(plan.Entrances.Where(gate => !ground.IsReachable(at, gate.Gate + gate.Outward * 10f, riding))
                    .Select(gate => $"{guard.name} at {at} does not get to the gate at {gate.Gate}"));

                if (guard.TryGetComponent(out TownPatrol patrol))
                {
                    patrols++;
                    for (int i = 0; i < patrol.Waypoints.Count - (patrol.IsLoop ? 0 : 1); i++)
                    {
                        Vector3 from = patrol.Waypoints[i], to = patrol.Waypoints[(i + 1) % patrol.Waypoints.Count];
                        if (!ground.TryPlace(from, riding, out _, 0.5f) || !ground.IsStraight(from, to, riding, out _))
                        {
                            wrong.Add($"{guard.name} does not get from {from} straight to {to}");
                        }
                    }
                }
            }

            Assert.That(patrols, Is.EqualTo(6), "two patrols on foot and four riders");
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
        }

        [UnityTest]
        public IEnumerator ExploreTown_ItsRoomsAreOpenToWhoWalks_AndNotToWhoRides()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ExploreTownPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            MedievalTown town = Object.FindAnyObjectByType<MedievalTown>();
            RaidPlan plan = RaidPlan.Of(town.gameObject);
            NavGround ground = NavGround.Build(plan.Ground);
            var rooms = town.Villagers.Where(v => town.Sheltered(v.position)).Select(v => (name: v.name, at: v.position)).ToList();
            Assert.That(rooms.Count, Is.EqualTo(11), "somebody is in each of the six houses");
            rooms.Add(("up the merchant's stairs", new Vector3(-10.5f, 2.9f, 14f)));
            var wrong = new List<string>();
            foreach ((string name, Vector3 at) in rooms)
            {
                if (!ground.TryPlace(at, false, out _, 0.5f) || !ground.IsReachable(plan.Middle, at, false))
                {
                    wrong.Add($"nobody gets from the market to {name} at {at}");
                }

                if (ground.TryPlace(at, true, out _, 0.5f))
                {
                    wrong.Add($"one can ride indoors, at {name} at {at}");
                }
            }

            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
        }

        /// <summary>He used to push against the wall. Out by the door and round the house he has some twenty metres to go.</summary>
        [UnityTest]
        public IEnumerator TavernGuest_ComesOutByTheDoor_ForWhoStandsBehindHisHouse()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ExploreTownPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            MedievalTown town = Object.FindAnyObjectByType<MedievalTown>();
            Object.DestroyImmediate(town.GetComponent<TownRaids>()); // it would work out the ground anew meanwhile
            NavGround.Build(RaidPlan.Of(town.gameObject).Ground);
            TestClock.Fast();
            PlayerCombatInput player = Object.FindAnyObjectByType<PlayerCombatInput>();
            player.GetComponent<MedievalCombat.Characters.FirstPersonMotor>().Teleport(new Vector3(15.0f, 0f, -7.3f), 0f);
            yield return null;

            TownVillagerBrain guest = town.Villagers.Where(v => town.Sheltered(v.position))
                .OrderBy(v => Vector3.Distance(v.position, player.transform.position)).First().GetComponent<TownVillagerBrain>();
            guest.Provoke(player.transform);
            float end = Time.time + 12f;
            while (town.Sheltered(guest.transform.position) || Vector3.Distance(guest.transform.position, player.transform.position) > 2.5f)
            {
                Assert.That(Time.time, Is.LessThan(end), $"he is at {guest.transform.position}");
                yield return null;
            }
        }

        /// <summary>Everybody who goes for somebody here once he has struck one of them, the nearest first: not the miller, who is across the river.</summary>
        private static TownVillagerBrain[] NearTo(MedievalTown town, Vector3 here) =>
            town.Villagers.Where(v => Vector3.Distance(v.position, here) < TownVillagerBrain.JoinsWithin - 0.5f)
                .OrderBy(v => Vector3.Distance(v.position, here)).Select(v => v.GetComponent<TownVillagerBrain>()).ToArray();

        /// <summary>A property block on a skinned mesh with an instanced material draws it see-through.</summary>
        private static void AssertDrawnSolid(Transform who)
        {
            foreach (SkinnedMeshRenderer r in who.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Assert.That(r.HasPropertyBlock() && r.sharedMaterial.enableInstancing, Is.False, $"{who.name} {r.name} see-through");
            }
        }

        [UnityTearDown]
        public IEnumerator UnloadScenes()
        {
            TestClock.Restore();
            NavGround.Clear();
            foreach (string path in new[] { DuelTownPath, ExploreTownPath })
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                if (scene.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(scene);
                }
            }
        }
    }
}
