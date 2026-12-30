using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>Riding: how a mount moves, that the rider sits on it, and getting on and off.</summary>
    public class MountTests
    {
        private const string FieldPath = "Assets/_Project/Scenes/Duel_Grassland.unity";
        private const string VikingPath = "Assets/_Project/Scenes/Duel_VikingTown.unity";
        private const string FortressPath = "Assets/_Project/Scenes/Duel_Fortress.unity";
        private const string TownPath = "Assets/_Project/Scenes/Duel_MedievalTown.unity";
        private const string TrainingPath = "Assets/_Project/Scenes/Training_Grassland.unity";
        private const string HintsKey = "MedievalCombat.HintsSeen";

        private MountTestWorld _world;
        private (int mine, int theirs, DuelField field) _saved;
        private int _lessons;
        private int _hints;
        private string _loaded;

        [SetUp]
        public void SetUp()
        {
            _saved = (DuelSettings.PlayerMount, DuelSettings.OpponentMount, DuelSettings.Field);
            _lessons = PlayerPrefs.GetInt(TrainingLessons.PrefsKey, 0);
            _hints = PlayerPrefs.GetInt(HintsKey, 0); // a master who names a key marks its hint as seen
            _world = new MountTestWorld();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestClock.Restore();
            Morale.Reset();
            (DuelSettings.PlayerMount, DuelSettings.OpponentMount, DuelSettings.Field) = _saved;
            PlayerPrefs.SetInt(TrainingLessons.PrefsKey, _lessons);
            PlayerPrefs.SetInt(HintsKey, _hints);
            PlayerPrefs.Save();
            _world.Clear();
            GamePause.Reset();
            if (_loaded != null)
            {
                yield return SceneManager.UnloadSceneAsync(_loaded);
                _loaded = null;
            }
        }

        private IEnumerator Load(string path)
        {
            _world.Clear(); // the field, and its clock with it
            TestClock.Fast();
            _loaded = path;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
        }

        /// <summary>All of them in the scene. Not FindObjectsByType: that leaves out what the places mark DontSave, which is nearly all they build.</summary>
        private IEnumerable<T> InScene<T>() where T : Component =>
            SceneManager.GetSceneByPath(_loaded).GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>());

        // ------------------------------------------------------------------ the mounts themselves

        [Test]
        public void EveryMount_HasItsPartsAndLevels_AndFacesForward()
        {
            Assert.That(_world.Mounts.Count, Is.GreaterThanOrEqualTo(2));
            for (int i = 1; i <= _world.Mounts.Count; i++)
            {
                string name = _world.Mounts.Name(i);
                Mount mount = _world.Mount(i, new Vector3(i * 6f, 0f, 0f));
                Assert.That(mount.Health.Max, Is.EqualTo(mount.Definition.Health), name);
                Assert.That(mount.Bulk, Is.Not.Null, name);
                LOD[] levels = mount.GetComponent<LODGroup>().GetLODs();
                Assert.That(levels.Length, Is.EqualTo(3), name);
                int before = int.MaxValue;
                foreach (LOD level in levels)
                {
                    Mesh mesh = ((SkinnedMeshRenderer)level.renderers[0]).sharedMesh;
                    int triangles = 0;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        triangles += (int)mesh.GetIndexCount(s) / 3;
                    }

                    Assert.That(triangles, Is.LessThan(before), name + ": each level lighter than the last");
                    before = triangles;
                }

                HitZone head = null;
                int legs = 0;
                foreach (HitZone zone in mount.GetComponentsInChildren<HitZone>())
                {
                    Assert.That(zone.IsLethal, Is.False, name + ": no hit kills it outright");
                    Assert.That(zone.GetComponent<Collider>().isTrigger, Is.True, name);
                    head = zone.Zone == BodyZone.Head ? zone : head;
                    legs += zone.Zone == BodyZone.Leg ? 1 : 0;
                }

                Assert.That(head, Is.Not.Null, name);
                Assert.That(head.Multiplier, Is.EqualTo(2f), name);
                Assert.That(legs, Is.EqualTo(4), name);
                Assert.That(mount.transform.InverseTransformPoint(head.transform.position).z, Is.GreaterThan(0.4f), name + ": its nose is ahead");
            }
        }

        /// <summary>Seen from afar the two are posed only four times a second, each on its own.</summary>
        [UnityTest]
        public IEnumerator SparedAtAGallop_HeStaysInTheSaddle()
        {
            MeleeCombatant rider = _world.Fighter(Vector3.zero, 0f, mount: 1);
            Mount mount = rider.Ride;
            SoldierBody body = rider.GetComponent<SoldierBody>();
            yield return MountTestWorld.Drive(mount, 2f);
            Transform hips = body.Model.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Hips);
            Vector3 seat = mount.transform.InverseTransformPoint(hips.position);
            body.PoseEvery = mount.Body.PoseEvery = 0.25f;
            bool heRests = false, itRests = false;
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                yield return MountTestWorld.Drive(mount, 0.001f);
                (heRests, itRests) = (heRests || body.KeepsPose, itRests || mount.Body.KeepsPose);
                Assert.That(Vector3.Distance(mount.transform.InverseTransformPoint(hips.position), seat), Is.LessThan(0.35f), "his hips are out of the saddle");
            }

            Assert.That(heRests && itRests, Is.True, "they are posed every frame all the same");
        }

        /// <summary>As those out of sight do in a battle, next to one who moves on every frame.</summary>
        [UnityTest]
        public IEnumerator MovingOnEveryThirdFrame_HeRidesAsFar_AndStaysInTheSaddle()
        {
            MeleeCombatant[] riders = { _world.Fighter(Vector3.zero, 0f, mount: 1), _world.Fighter(new Vector3(8f, 0f, 0f), 0f, mount: 1) };
            riders[1].Beat.Every = 3;
            Transform hips = riders[1].GetComponent<SoldierBody>().Model.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Hips);
            Vector3 seat = Vector3.zero;
            float most = 0f;
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                foreach (MeleeCombatant rider in riders)
                {
                    rider.Ride.Motor.Steer(1f, 0f, true);
                }

                yield return null;
                Vector3 now = riders[1].Ride.transform.InverseTransformPoint(hips.position);
                seat = t < 0.5f ? now : seat; // he sits by then
                most = Mathf.Max(most, Vector3.Distance(now, seat));
            }

            float far = riders[0].Ride.transform.position.z, his = riders[1].Ride.transform.position.z;
            Assert.That(far, Is.GreaterThan(10f), "nobody rode anywhere");
            Assert.That(his, Is.EqualTo(far).Within(1.5f), "he falls behind or runs ahead"); // two frames at a gallop, and what it loses gathering speed
            Assert.That(most, Is.LessThan(0.35f), "his hips are out of the saddle");
        }

        [UnityTest]
        public IEnumerator ItGathersSpeed_PullsUp_AndGoesSlowlyBack()
        {
            Mount mount = _world.Mount(1, Vector3.zero);
            yield return MountTestWorld.Drive(mount, 0.5f);
            Assert.That(mount.Motor.Speed, Is.InRange(1f, 5f), "it has weight");
            yield return MountTestWorld.Drive(mount, 4f);
            Assert.That(mount.Motor.Speed, Is.EqualTo(mount.Definition.TopSpeed).Within(0.1f));

            Vector3 at = mount.transform.position;
            yield return MountTestWorld.Drive(mount, 0.2f, drive: -1f);
            Assert.That(mount.Motor.Speed, Is.GreaterThan(5f), "it does not stop dead");
            while (mount.Motor.Speed > 0.05f)
            {
                yield return MountTestWorld.Drive(mount, 0.02f, drive: -1f);
            }

            Assert.That(Vector3.Distance(at, mount.transform.position), Is.InRange(3f, 14f), "metres to pull up from a gallop");
            yield return MountTestWorld.Drive(mount, 1.5f, drive: -1f);
            Assert.That(mount.Motor.Speed, Is.InRange(-2.5f, -0.5f), "then backwards at a walk");
        }

        [UnityTest]
        public IEnumerator InHighSpirits_HeRunsAndRidesATenthFaster_AndThenAsBefore()
        {
            MeleeCombatant rider = _world.Fighter(Vector3.zero, 0f, mount: 1), runner = _world.Fighter(new Vector3(8f, 0f, 0f), 0f);
            rider.Side = runner.Side = Sides.First;
            var legs = runner.GetComponent<FirstPersonMotor>();
            IEnumerator Go(float seconds)
            {
                for (float t = 0f; t < seconds; t += Time.deltaTime)
                {
                    rider.Ride.Motor.Steer(1f, 0f, false);
                    legs.SetMoveInput(Vector2.up, true);
                    yield return null;
                }
            }

            float Runs() => new Vector2(legs.Velocity.x, legs.Velocity.z).magnitude;
            yield return Go(2.5f);
            float ran = Runs(), rode = rider.Ride.Motor.Speed;
            Assert.That(ran, Is.GreaterThan(2f));
            Assert.That(rode, Is.GreaterThan(2f));
            Morale.Raise(Sides.First, 1.5f);
            yield return Go(1.4f);
            Assert.That(Runs() / ran, Is.EqualTo(Morale.High).Within(0.02f), "on foot");
            Assert.That(rider.Ride.Motor.Speed / rode, Is.EqualTo(Morale.High).Within(0.02f), "his horse");
            yield return Go(1.5f);
            Assert.That(Runs(), Is.EqualTo(ran).Within(0.05f), "on foot he is as fast as before");
            Assert.That(rider.Ride.Motor.Speed, Is.EqualTo(rode).Within(0.05f), "and so is his horse");
        }

        /// <summary>Three stand one behind the other in a passage no broader than they need, right before its nose.</summary>
        [UnityTest]
        public IEnumerator FromAStandstill_ItShovesItsWayThroughMenOnFoot()
        {
            foreach (float side in new[] { -1f, 1f })
            {
                _world.Box("Wall", new Vector3(side * 1.6f, 1.5f, 3f), new Vector3(1f, 3f, 12f));
            }

            MeleeCombatant rider = _world.Fighter(Vector3.zero, 0f, mount: 1);
            rider.Side = Sides.Second;
            for (int i = 0; i < 3; i++)
            {
                _world.Fighter(new Vector3(0f, 0f, 1.8f + i * 0.8f), 180f).Side = Sides.First;
            }

            float end = Time.time + 8f;
            while (rider.Ride.transform.position.z < 6f)
            {
                Assert.That(Time.time, Is.LessThan(end), $"it got no further than {rider.Ride.transform.position.z:0.0} m, held by {rider.Ride.Motor.HeldBy}");
                rider.Ride.Shoves = true;
                rider.Ride.Motor.Steer(1f, 0f, false);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TheFasterItGoes_TheWiderItTurns()
        {
            Mount slow = _world.Mount(1, new Vector3(-60f, 0f, 0f));
            Mount fast = _world.Mount(1, new Vector3(60f, 0f, 0f));
            for (float t = 0f; t < 4f; t += Time.deltaTime)
            {
                slow.Motor.Steer(0.4f, 1f, false);
                fast.Motor.Steer(1f, 1f, true);
                yield return null;
            }

            float Radius(Mount m) => m.Motor.Speed / (m.Motor.TurnRate * Mathf.Deg2Rad);
            Assert.That(Radius(slow), Is.LessThan(4f));
            Assert.That(Radius(fast), Is.InRange(6f, 25f));
        }

        [UnityTest]
        public IEnumerator AtFullGallop_NoWallLetsItThrough()
        {
            _world.Box("Wall", new Vector3(0f, 1.5f, 40f), new Vector3(30f, 3f, 0.4f));
            _world.Box("Slanting", new Vector3(40f, 1.5f, 40f), new Vector3(30f, 3f, 0.4f)).transform.rotation = Quaternion.Euler(0f, 40f, 0f);
            Mount straight = _world.Mount(1, Vector3.zero);
            Mount slanting = _world.Mount(1, new Vector3(40f, 0f, 0f));
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                straight.Motor.Steer(1f, 0f, true);
                slanting.Motor.Steer(1f, 0f, true);
                Assert.That(straight.transform.position.z + straight.Definition.Length * 0.5f, Is.LessThan(40.1f), "its nose stays this side");
                yield return null;
            }

            Assert.That(straight.Motor.Speed, Is.LessThan(0.5f), "it does not run on the spot");
            Assert.That(slanting.transform.position.z, Is.LessThan(41f));
        }

        /// <summary>Nothing solid keeps it out of the water or off a pier: it refuses by itself, and can be turned away again.</summary>
        [UnityTest]
        public IEnumerator AtFullGallop_ItStopsOnTheShore()
        {
            _world.Box("Shore", new Vector3(0f, 0.5f, 0f), new Vector3(60f, 1f, 60f));
            var limits = new GameObject("Limits").AddComponent<RidingLimits>();
            try
            {
                limits.Water(0.7f); // over the ground beyond the shore
                limits.Close(new Vector3(20f, 1f, 24f), Quaternion.identity, new Vector3(6f, 2f, 10f));
                Mount atWater = _world.Mount(1, new Vector3(0f, 1f, -10f));
                Mount atPier = _world.Mount(1, new Vector3(20f, 1f, -10f));
                for (float t = 0f; t < 6f; t += Time.deltaTime)
                {
                    atWater.Motor.Steer(1f, 0f, true);
                    atPier.Motor.Steer(1f, 0f, true);
                    yield return null;
                }

                Assert.That(atWater.transform.position.z, Is.InRange(20f, 30f), "at the water, still ashore");
                Assert.That(atWater.transform.position.y, Is.GreaterThan(0.9f), "and dry");
                Assert.That(atPier.transform.position.z, Is.InRange(9f, 19f), "before the closed place");
                yield return MountTestWorld.Drive(atWater, 2f, drive: -1f, full: false);
                Assert.That(atWater.Motor.Speed, Is.LessThan(-0.5f), "it backs away from it");
            }
            finally
            {
                Object.Destroy(limits.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator ItJumps_AndComesDownRunning()
        {
            Mount mount = _world.Mount(1, Vector3.zero);
            yield return MountTestWorld.Drive(mount, 3f);
            mount.Motor.RequestJump();
            float highest = 0f;
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                mount.Motor.Steer(1f, 0f, true);
                highest = Mathf.Max(highest, mount.transform.position.y);
                yield return null;
            }

            Assert.That(highest, Is.EqualTo(mount.Definition.JumpHeight).Within(0.2f));
            Assert.That(mount.Motor.IsGrounded, Is.True);
            Assert.That(mount.Motor.Speed, Is.GreaterThan(10f));
        }

        /// <summary>A frame may be longer than the time a jump asked for stays good.</summary>
        [UnityTest]
        public IEnumerator WithFourFramesASecond_ItStillJumps()
        {
            Mount mount = _world.Mount(1, Vector3.zero);
            yield return new WaitForSeconds(0.5f);
            TestClock.Fast(4);
            yield return null;
            bool jumped = false;
            mount.Motor.Jumped += () => jumped = true;
            mount.Motor.RequestJump();
            yield return null;
            yield return null;
            Assert.That(jumped, Is.True);
        }

        // ------------------------------------------------------------------ the rider

        [UnityTest]
        public IEnumerator TheRiderSits_WithALegOnEitherSide_AtEveryGait()
        {
            // Every mount at once, side by side.
            var riders = new List<(Mount mount, SoldierBody body, string name)>();
            for (int i = 1; i <= _world.Mounts.Count; i++)
            {
                MeleeCombatant man = _world.Fighter(new Vector3(i * 12f, 0f, -150f), 0f, mount: i);
                riders.Add((man.Ride, man.GetComponent<SoldierBody>(), _world.Mounts.Name(i)));
            }

            yield return new WaitForSeconds(0.4f);
            foreach (float drive in new[] { 0f, 0.4f, 1f })
            {
                for (float t = 0f; t < 1.5f; t += Time.deltaTime)
                {
                    riders.ForEach(r => r.mount.Motor.Steer(drive, 0f, drive >= 1f));
                    yield return null;
                    foreach ((Mount mount, SoldierBody body, string name) in riders)
                    {
                        Pose saddle = mount.Saddle;
                        Vector3 In(HumanBodyBones b) => Quaternion.Inverse(mount.transform.rotation) * (body.Bone(b).position - saddle.position);
                        string when = $"{name}, {mount.Motor.Speed:0.0} m/s";
                        Assert.That(In(HumanBodyBones.Hips).magnitude, Is.LessThan(0.45f), when + ": his hips are at the saddle");
                        Assert.That(In(HumanBodyBones.RightFoot).x, Is.GreaterThan(0.2f), when + ": right foot on the right");
                        Assert.That(In(HumanBodyBones.LeftFoot).x, Is.LessThan(-0.2f), when + ": left foot on the left");
                        Assert.That(In(HumanBodyBones.LeftFoot).y, Is.LessThan(-0.35f), when + ": his feet hang down");
                        Assert.That(body.Bone(HumanBodyBones.Head).position.y - body.Bone(HumanBodyBones.Hips).position.y, Is.GreaterThan(0.45f), when + ": upright");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator HeLooksAround_AndTurnsWithTheMount()
        {
            MeleeCombatant man = _world.Fighter(Vector3.zero, 0f, mount: 1);
            var rider = man.GetComponent<Rider>();
            yield return null;
            man.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            yield return MountTestWorld.Drive(man.Ride, 1f, 0.5f, 1f, false);
            Assert.That(man.Ride.transform.eulerAngles.y, Is.GreaterThan(20f));
            Assert.That(rider.Twist, Is.EqualTo(90f).Within(2f), "still to its right");

            man.transform.rotation = Quaternion.Euler(0f, man.Ride.transform.eulerAngles.y + 179f, 0f);
            yield return null;
            yield return null;
            Assert.That(rider.Twist, Is.EqualTo(Rider.LookLimit).Within(1f), "not right round");
            var body = man.GetComponent<SoldierBody>();
            yield return null;
            Vector3 hips = man.Ride.transform.InverseTransformDirection(Vector3.Cross(body.Bone(HumanBodyBones.RightUpperLeg).position - body.Bone(HumanBodyBones.LeftUpperLeg).position, Vector3.up));
            Assert.That(Mathf.Abs(Mathf.Atan2(hips.x, hips.z) * Mathf.Rad2Deg), Is.LessThan(60f), "his hips stay with the saddle");
        }

        [UnityTest]
        public IEnumerator GettingOnAndOff()
        {
            Mount mount = _world.Mount(1, Vector3.zero);
            MeleeCombatant man = _world.Fighter(new Vector3(1.3f, 0f, 0f), -90f);
            Rider rider = Rider.Of(man);
            yield return null;
            Assert.That(rider.FindMount(), Is.EqualTo(mount));
            Assert.That(rider.Mount(mount), Is.True);
            yield return new WaitForSeconds(1.2f);
            Assert.That(rider.IsRiding, Is.True);
            Assert.That(man.transform.position.y, Is.GreaterThan(0.5f));
            Assert.That(man.CanKick, Is.False, "no kicks from the saddle");

            yield return MountTestWorld.Drive(mount, 2f);
            Assert.That(rider.TryDismount(), Is.False, "not at a gallop");
            while (mount.Motor.Speed > 0.1f)
            {
                yield return MountTestWorld.Drive(mount, 0.05f, -1f);
            }

            Assert.That(rider.TryDismount(), Is.True);
            yield return new WaitForSeconds(1.2f);
            Assert.That(man.Ride, Is.Null);
            Assert.That(man.GetComponent<CharacterController>().enabled, Is.True);
            Assert.That(man.transform.position.y, Is.LessThan(0.15f), "on the ground");
            Assert.That(Vector3.Distance(man.transform.position, mount.transform.position), Is.InRange(0.6f, 2.5f), "beside it");
            Assert.That(rider.FindMount(), Is.EqualTo(mount), "and can get on again");
        }

        // ------------------------------------------------------------------ picked in the menu

        [Test]
        public void SomeoneMounted_StaysOnTheFieldPicked()
        {
            DuelSettings.Field = DuelField.Colosseum;
            DuelSettings.PlayerMount = DuelSettings.OpponentMount = 0;
            Assert.That(DuelSettings.Scene, Is.EqualTo(GameScenes.Duel));
            Assert.That(DuelSettings.TrainingScene, Is.EqualTo(GameScenes.FieldTraining));
            DuelSettings.OpponentMount = 1;
            Assert.That(DuelSettings.Scene, Is.EqualTo(GameScenes.Duel));
            Assert.That(DuelSettings.TrainingScene, Is.EqualTo(GameScenes.FieldTraining), "training does not split by mount");
            DuelSettings.PlayerMount = 2;
            Assert.That(DuelSettings.TrainingScene, Is.EqualTo(GameScenes.FieldTraining));
        }

        /// <summary>On the open field, in the towns and in the fortress, where they start further apart, the ropes of the ring are gone and nobody stands in the way.</summary>
        [UnityTest]
        public IEnumerator ADuel_StartsBothInTheSaddle_WithRoomToCharge([Values(FieldPath, TownPath, VikingPath, FortressPath)] string path)
        {
            DuelSettings.PlayerMount = 1;
            DuelSettings.OpponentMount = 2;
            yield return Load(path);
            yield return null;
            yield return null;
            var match = Object.FindAnyObjectByType<DuelMatch>();
            Mount mine = match.Player.GetComponent<MeleeCombatant>().Ride;
            Mount theirs = match.Opponent.GetComponent<MeleeCombatant>().Ride;
            Assert.That(mine.name, Is.EqualTo("Horse"));
            Assert.That(theirs.name, Is.EqualTo("ArmouredHorse"));
            Assert.That(mine.Motor.IsGrounded, Is.True);
            Assert.That(match.Player.GetComponent<FirstPersonMotor>().IsCarried, Is.True);
            Assert.That(Vector3.Distance(mine.transform.position, theirs.transform.position), Is.GreaterThan(35f), "room to charge");
            Assert.That(InScene<InvisibleWall>().Any(w => w.name == "Ring"), Is.False, "no ropes round them");
            Assert.That(InScene<TownVillagerBrain>().Select(v => v.name), Is.Empty, "ridden down, they would all join in");
        }

        /// <summary>The grassland training ground the player walks into: the stone where the range begins, the far targets, every mount, the instructors, and a finished lesson that stays finished.</summary>
        [UnityTest]
        public IEnumerator TrainingGround_HasTheRangeMountsAndInstructors_AndAFinishedLessonIsRemembered()
        {
            DuelSettings.PlayerMount = 0;
            TrainingLessons.Forget();
            yield return Load(TrainingPath);
            yield return null;
            yield return null;

            Assert.That(Spot.All.Any(spot => spot is LookSpot && spot.Title == "箭道起點"), Is.True, "the stone where the range begins");
            Assert.That(Object.FindObjectsByType<TrainingDummy>().Any(dummy => dummy.name.StartsWith("Target_10m_")), Is.True, "a 10 m target");
            Assert.That(Object.FindObjectsByType<TrainingDummy>().Any(dummy => dummy.name.StartsWith("Target_100m_")), Is.True, "a 100 m target");
            Assert.That(Object.FindObjectsByType<TrainingMountHome>().Length, Is.EqualTo(9), "nine paddock mounts");

            TrainingInstructor[] instructors = Object.FindObjectsByType<TrainingInstructor>();
            Assert.That(instructors.Length, Is.EqualTo(3), "three instructors");
            foreach (TrainingInstructor instructor in instructors)
            {
                Assert.That(instructor.Trait, Does.Contain("菁英").Or.Contain("英雄"), instructor.Title);
            }

            TrainingLessons lessons = Object.FindAnyObjectByType<TrainingLessons>();
            Assert.That(lessons, Is.Not.Null);
            lessons.Begin(0);
            MeleeCombatant player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            GameObject post = GameObject.Find("MeleePost_1");
            Assert.That(post, Is.Not.Null);
            post.GetComponent<Health>().ApplyHit(new HitInfo(BodyZone.Torso, 999f, true, post.transform.position + Vector3.up,
                Vector3.forward, 8f, player.gameObject, player.Weapon));
            yield return null;
            Assert.That(TrainingLessons.IsDone(0), Is.True, "melee is remembered");

            yield return SceneManager.UnloadSceneAsync(_loaded);
            _loaded = null;
            yield return Load(TrainingPath);
            yield return null;
            Assert.That(TrainingLessons.IsDone(0), Is.True, "still remembered after coming back");
        }

        /// <summary>No board tells a newcomer what to do: the first master speaks to him, walks over to the post and hacks at it.</summary>
        [UnityTest]
        public IEnumerator TrainingGround_TheFirstMasterCallsANewcomer_AndShowsHimTheDrill()
        {
            DuelSettings.PlayerMount = 0;
            TrainingLessons.Forget();
            yield return Load(TrainingPath);
            yield return null;
            yield return null;
            Assert.That(InScene<TextMesh>(), Is.Empty, "no writing stands about");
            Assert.That(Object.FindObjectsByType<DrillMaster>().Select(master => master.MineVerb), Is.EqualTo(new[] { "受教", "受教", "受教" }));

            var lessons = Object.FindAnyObjectByType<TrainingLessons>();
            Health post = GameObject.Find("MeleePost_1").GetComponent<Health>();
            GameObject striker = null;
            post.Damaged += (_, hit) => striker = hit.Attacker;
            string first = null;
            for (float until = Time.time + 15f; striker == null && Time.time < until;)
            {
                first ??= lessons.Line;
                yield return null;
            }

            Assert.That(first, Does.StartWith("百夫長"), "he speaks first");
            Assert.That(striker, Is.Not.Null, "he strikes the post");
            Assert.That(striker.GetComponent<PlayerCombatInput>(), Is.Null);
        }

        [UnityTest]
        public IEnumerator TrainingOnHorseback_HasDummies_AndAFreshMountAfterDying()
        {
            DuelSettings.PlayerMount = 1;
            yield return Load(TrainingPath);
            yield return null;
            yield return null;
            var player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            Assert.That(player.Ride, Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<Grassland>(), Is.Not.Null);
            Mount first = player.Ride;
            player.GetComponent<PlayerVitals>().RespawnDelay = 0.5f;
            player.GetComponent<Health>().ApplyHit(new HitInfo(BodyZone.Head, float.PositiveInfinity, true, player.transform.position, Vector3.back, 5f, null, null));
            Assert.That(player.Ride, Is.Null, "the dead do not ride");
            yield return new WaitForSeconds(1f);
            Assert.That(player.Ride, Is.Not.Null);
            Assert.That(player.Ride, Is.Not.EqualTo(first));
            AssertUpright(player);
        }

        [UnityTest]
        public IEnumerator ThrownAndBackInTheSaddle_HisViewIsUprightAgain()
        {
            DuelSettings.PlayerMount = 1;
            yield return Load(TrainingPath);
            yield return null;
            yield return null;
            var player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            var rider = player.GetComponent<Rider>();
            var reactions = player.GetComponent<HitReactions>();
            Mount mount = player.Ride;

            reactions.React(HitReactionTier.Knockdown, new HitInfo(BodyZone.Torso, 1f, false, player.transform.position, Vector3.right, 15f, null, null));
            Assert.That(player.Ride, Is.Null, "thrown");
            Assert.That(rider.Mount(mount, true), Is.False, "not while he is down");
            yield return new WaitForSeconds(reactions.DownSeconds + reactions.GetUpSeconds + 0.3f);

            Assert.That(rider.Mount(mount, true), Is.True);
            yield return null;
            AssertUpright(player);
        }

        private static void AssertUpright(MeleeCombatant player)
        {
            var motor = player.GetComponent<FirstPersonMotor>();
            Assert.That(Quaternion.Angle(motor.CameraAnchor.localRotation, Quaternion.Euler(motor.Pitch, 0f, 0f)), Is.LessThan(0.5f));
        }
    }
}
