using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The bow: drawing, holding and loosing; what an arrow does to a body, a shield, a post and thin
    /// air; and duelists with a bow or facing one, on the real Duelist prefab.
    /// </summary>
    public class BowTests
    {
        private const string Weapons = "Assets/_Project/Data/Weapons/";
        private const string Soldiers = "Assets/_Project/Prefabs/Soldiers/";
        private const string DuelistPath = "Assets/_Project/Prefabs/Duelist.prefab";

        private readonly List<Object> _spawned = new List<Object>();
        private readonly List<HitInfo> _hits = new List<HitInfo>();
        private readonly List<CombatContact> _contacts = new List<CombatContact>();
        private readonly List<Arrow> _arrows = new List<Arrow>();
        private WeaponDefinition _bow;

        [SetUp]
        public void SetUp()
        {
            TestClock.Fast();
            _bow = Load<WeaponDefinition>(Weapons + "W_Bow.asset");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(80f, 1f, 80f);
            _spawned.Add(floor);
            MeleeCombatant.AnyHitLanded += OnHit;
            MeleeCombatant.AnyContact += OnContact;
            MeleeCombatant.AnyShot += OnShot;
        }

        [TearDown]
        public void TearDown()
        {
            FarSight.Close();
            MeleeCombatant.AnyHitLanded -= OnHit;
            MeleeCombatant.AnyContact -= OnContact;
            MeleeCombatant.AnyShot -= OnShot;
            foreach (Arrow arrow in _arrows)
            {
                if (arrow != null)
                {
                    Object.Destroy(arrow.gameObject);
                }
            }

            foreach (Object o in _spawned)
            {
                Object.Destroy(o);
            }

            _spawned.Clear();
            _hits.Clear();
            _contacts.Clear();
            _arrows.Clear();
            TestClock.Restore();
        }

        private void OnHit(MeleeCombatant attacker, HitInfo hit, HitZone zone) => _hits.Add(hit);

        private void OnContact(CombatContact contact) => _contacts.Add(contact);

        private void OnShot(MeleeCombatant shooter, Arrow arrow) => _arrows.Add(arrow);

        // ------------------------------------------------------------------ the draw

        [UnityTest]
        public IEnumerator LetGoTooEarly_ShootsNothing_AndTheBowIsReadyAgain()
        {
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            Assert.That(archer.TryStartAttack(SwingDirection.Left), Is.True, "any attack draws a bow");
            Assert.That(archer.IsDrawing, Is.True);
            yield return new WaitForSeconds(_bow.DrawTime * _bow.MinimumDraw * 0.5f);
            Assert.That(archer.CanLoose, Is.False);
            Assert.That(archer.ReleaseShot(), Is.False);
            Assert.That(_arrows, Is.Empty);
            Assert.That(archer.TryStartDraw(), Is.True, "draws again at once");
        }

        [UnityTest]
        public IEnumerator TheFurtherDrawn_TheFasterTheArrow()
        {
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            archer.TryStartDraw();
            yield return new WaitUntil(() => archer.CanLoose);
            Assert.That(archer.ReleaseShot(), Is.True);
            float half = _arrows[0].Velocity.magnitude;
            yield return new WaitUntil(() => archer.CanAttack);
            yield return Shoot(archer);
            Assert.That(half, Is.LessThan(_bow.ArrowSpeedRange.x + 5f));
            Assert.That(_arrows[1].Velocity.magnitude, Is.GreaterThan(_bow.ArrowSpeedRange.y - 2f));
        }

        [UnityTest]
        public IEnumerator HeldTooLong_TheAimShakes_ThenTheArmGivesOut()
        {
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            archer.SwayScale = 1f;
            archer.TryStartDraw();
            float steady = 0f;
            float tired = 0f;
            float end = Time.time + 20f;
            while (archer.IsDrawing && Time.time < end)
            {
                float held = archer.HeldAtFullDraw;
                if (held > 0f && held < _bow.SteadyTime)
                {
                    steady = Mathf.Max(steady, archer.AimSway.magnitude);
                }
                else if (held > _bow.SteadyTime + 1f)
                {
                    tired = Mathf.Max(tired, archer.AimSway.magnitude);
                }

                yield return null;
            }

            Assert.That(archer.IsDrawing, Is.False, "stamina ran out");
            Assert.That(_arrows, Is.Empty, "let down, not shot");
            Assert.That(tired, Is.GreaterThan(steady * 1.5f));
        }

        [UnityTest]
        public IEnumerator AStrongerMan_HasTheStringBackSooner()
        {
            MeleeCombatant strong = Fighter("Strong", Vector3.zero, 0f, _bow), weak = Fighter("Weak", new Vector3(5f, 0f, 0f), 0f, _bow);
            (strong.Strength, weak.Strength) = (1.2f, 0.8f);
            Assert.That(strong.TryStartDraw() && weak.TryStartDraw(), Is.True);
            yield return Until(() => strong.Draw >= 1f, 3f, "the strong one is at full draw");
            Assert.That(weak.Draw, Is.LessThan(0.9f));
        }

        [Test]
        public void ABow_CannotBlock()
        {
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            Assert.That(archer.TryStartBlock(), Is.False);
        }

        [Test]
        public void LookingFar_BringsNearerWhatIsInTheView_AndNothingElse()
        {
            Vector3 ahead = Vector3.forward * 60f, beside = Vector3.right * 6f;
            Assert.That(FarSight.Seems(ahead, Vector3.forward), Is.EqualTo(60f), "nobody looks far yet");
            FarSight.Open(70f, 16f / 9f);
            Assert.That(FarSight.Seems(ahead, Vector3.forward), Is.EqualTo(60f / FarSight.Magnifies).Within(0.01f));
            Assert.That(FarSight.Seems(beside, Vector3.forward), Is.EqualTo(6f).Within(0.01f), "whoever stands beside him is as near as he is");
            var row = new Bounds(new Vector3(70f, 5f, 60f), new Vector3(130f, 10f, 10f)); // its middle is out of the picture, its near end is not
            Assert.That(FarSight.Seems(row, Vector3.zero, Vector3.forward), Is.LessThan(30f), "a long row of houses counts by the part that shows");
            FarSight.Close();
            Assert.That(FarSight.Seems(ahead, Vector3.forward), Is.EqualTo(60f));
        }

        // ------------------------------------------------------------------ the arrow

        [UnityTest]
        public IEnumerator HitsTheTorso_WhereTheCrosshairIs_AndStaysInIt([Values(4f, 12f)] float distance)
        {
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            MeleeCombatant target = Fighter("Target", new Vector3(0f, 0f, distance), 180f, _bow);
            yield return Shoot(archer);
            yield return Landed();
            Assert.That(_hits, Has.Count.EqualTo(1));
            Assert.That(_hits[0].Zone, Is.EqualTo(BodyZone.Torso));
            Assert.That(_hits[0].Lethal, Is.False);
            Assert.That(_hits[0].Damage, Is.InRange(25f, 60f));
            Assert.That(target.GetComponent<Health>().Current, Is.LessThan(target.GetComponent<Health>().Max));
            Assert.That(_arrows[0].StuckIn.transform.IsChildOf(target.transform), Is.True);
            Vector3 local = target.transform.InverseTransformPoint(_arrows[0].transform.position);
            target.transform.position += Vector3.right * 2f;
            yield return null;
            Assert.That(Vector3.Distance(target.transform.InverseTransformPoint(_arrows[0].transform.position), local),
                Is.LessThan(0.01f), "it moves with the body");
        }

        [UnityTest]
        public IEnumerator AHeadHit_Kills()
        {
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            MeleeCombatant target = Fighter("Target", new Vector3(0f, 0f, 8f), 180f, _bow);
            AimAt(archer, target.transform.position + Vector3.up * 1.88f);
            yield return Shoot(archer);
            yield return Landed();
            Assert.That(_hits, Has.Count.EqualTo(1));
            Assert.That(_hits[0].Zone, Is.EqualTo(BodyZone.Head));
            Assert.That(target.IsDead, Is.True);
        }

        [UnityTest]
        public IEnumerator FallsOnALongShot()
        {
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            yield return Shoot(archer);
            Arrow arrow = _arrows[0];
            yield return new WaitUntil(() => arrow.transform.position.z > 20f || !arrow.IsFlying);
            Assert.That(arrow.IsFlying, Is.True);
            float fell = 1.42f - arrow.transform.position.y;
            Assert.That(fell, Is.InRange(0.3f, 1.2f));
            yield return Landed();
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Environment), "ends in the ground");
            Assert.That(_contacts[0].ByArrow, Is.True);
        }

        /// <summary>As far as archers shoot: on level ground, and down from a wall. With the bow that flies the least far.</summary>
        [UnityTest]
        public IEnumerator AimedAtSomethingFarOff_ItComesDownThere([Values(100f, 150f)] float distance)
        {
            var bow = Load<WeaponDefinition>(Weapons + "W_HuntingBow.asset");
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, bow);
            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.transform.position = new Vector3(0f, distance > 100f ? -8f : 0f, distance);
            board.transform.localScale = new Vector3(2f, 2f, 0.5f);
            _spawned.Add(board);
            Physics.SyncTransforms();
            yield return null;
            Vector3 from = new Vector3(0f, 1.42f, 0.5f);
            float speed = bow.ArrowSpeedRange.y;
            Arrow arrow = Object.Instantiate(bow.ArrowPrefab);
            _arrows.Add(arrow);
            arrow.Launch(archer, bow, from, (Arrow.AimFor(from, board.transform.position, speed, arrow.Drag) - from).normalized * speed);
            yield return Landed();
            Assert.That(arrow.StuckIn, Is.EqualTo(board.GetComponent<Collider>()));
        }

        [UnityTest]
        public IEnumerator NeverPassesThroughAThinBoard_EvenAtALowFrameRate()
        {
            TestClock.Fast(15);
            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.transform.position = new Vector3(0f, 1.4f, 6f);
            board.transform.localScale = new Vector3(2f, 2f, 0.01f);
            _spawned.Add(board);
            MeleeCombatant target = Fighter("Target", new Vector3(0f, 0f, 8f), 180f, _bow);
            Physics.SyncTransforms();
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            yield return Shoot(archer);
            yield return Landed();
            Assert.That(_hits, Is.Empty);
            Assert.That(_arrows[0].StuckIn, Is.EqualTo(board.GetComponent<Collider>()));
        }

        // ------------------------------------------------------------------ duelists

        [UnityTest]
        public IEnumerator ARaisedShield_StopsTheArrow_AndKeepsIt()
        {
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            DuelistBrain brain = Duelist(new Vector3(0f, 0f, 8f), 180f, archer, DuelistProfile.Normal, "W_ArmingSword");
            brain.enabled = false;
            MeleeCombatant bearer = brain.GetComponent<MeleeCombatant>();
            bearer.SetShield(Load<ShieldDefinition>(Weapons + "S_Shield.asset"));
            yield return new WaitForSeconds(0.3f);
            Assert.That(bearer.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f);
            float stamina = bearer.Stamina.Current;
            yield return Shoot(archer);
            yield return Landed();
            Assert.That(_hits, Is.Empty);
            Assert.That(_contacts, Has.Count.EqualTo(1));
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Blocked));
            Assert.That(_contacts[0].Defender, Is.EqualTo(bearer));
            Assert.That(_arrows[0].StuckIn.GetComponent<ShieldFace>(), Is.Not.Null, "it sticks in the shield");
            Assert.That(bearer.Stamina.Current, Is.LessThan(stamina + 1f));
        }

        [UnityTest]
        public IEnumerator ASwordHeldInABlock_DoesNotStopAnArrow()
        {
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            DuelistBrain brain = Duelist(new Vector3(0f, 0f, 8f), 180f, archer, DuelistProfile.Normal, "W_ArmingSword");
            brain.enabled = false;
            yield return new WaitForSeconds(0.3f);
            brain.GetComponent<MeleeCombatant>().TryStartBlock();
            yield return Shoot(archer);
            yield return Landed();
            Assert.That(_hits, Has.Count.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator BothHandsAreOnTheBow_WhileDrawingAndReloading_WhoeverHoldsIt()
        {
            var roster = Load<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset");
            var archers = new List<MeleeCombatant>();
            for (int i = 0; i < roster.Count; i++)
            {
                DuelistBrain brain = Duelist(new Vector3((i - roster.Count / 2) * 3f, 0f, 0f), 0f, null, DuelistProfile.Normal, "W_Bow");
                roster.Dress(brain, i);
                brain.enabled = false;
                archers.Add(brain.GetComponent<MeleeCombatant>());
            }

            SoldierBody[] bodies = archers.ConvertAll(a => a.GetComponent<SoldierBody>()).ToArray();
            yield return new WaitForSeconds(0.8f);
            Bow[] bows = archers.ConvertAll(a => a.WeaponRig.GetComponentInChildren<Bow>()).ToArray();
            var worstLeft = new float[archers.Count];
            var worstRight = new float[archers.Count];
            void Measure(bool onString)
            {
                for (int i = 0; i < archers.Count; i++)
                {
                    worstLeft[i] = Mathf.Max(worstLeft[i], Vector3.Distance(bodies[i].LeftGripPoint, archers[i].WeaponRig.position));
                    if (onString && archers[i].Draw >= 0.3f)
                    {
                        worstRight[i] = Mathf.Max(worstRight[i], Vector3.Distance(bodies[i].RightGripPoint, bows[i].StringMiddle));
                    }
                }
            }

            archers.ForEach(a => a.TryStartDraw());
            while (archers.Exists(a => a.HeldAtFullDraw < 0.2f))
            {
                yield return null;
                Measure(true);
            }

            archers.ForEach(a => Assert.That(a.ReleaseShot(), Is.True));
            while (archers.Exists(a => a.IsAttacking))
            {
                yield return null;
                Measure(false);
            }

            for (int i = 0; i < archers.Count; i++)
            {
                Assert.That(bodies[i].LookIndex, Is.EqualTo(i));
                Assert.That(worstLeft[i], Is.LessThan(0.03f), $"{roster.Prefabs[i].name}: the left hand never leaves the bow");
                Assert.That(worstRight[i], Is.LessThan(0.06f), $"{roster.Prefabs[i].name}: the fingers stay on the string");
            }
        }

        [UnityTest]
        public IEnumerator AtFullDraw_EverySoldierTurnsSideOn_WithTheDrawingArmClearOfTheBody()
        {
            var roster = Load<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset");
            var archers = new List<MeleeCombatant>();
            for (int i = 0; i < roster.Count; i++)
            {
                DuelistBrain brain = Duelist(new Vector3((i - roster.Count / 2) * 3f, 0f, 0f), 0f, null, DuelistProfile.Normal, "W_Bow");
                roster.Dress(brain, i);
                brain.enabled = false;
                archers.Add(brain.GetComponent<MeleeCombatant>());
            }

            SoldierBody[] bodies = archers.ConvertAll(a => a.GetComponent<SoldierBody>()).ToArray();
            // Which way each face looks, in its head bone's own space: not animated yet, they look straight ahead.
            Vector3[] faces = System.Array.ConvertAll(bodies, b => b.Bone(HumanBodyBones.Head).InverseTransformDirection(b.transform.forward));
            yield return new WaitForSeconds(0.5f);
            archers.ForEach(a => Assert.That(a.TryStartDraw(), Is.True));
            float end = Time.time + 3f;
            while (archers.Exists(a => a.HeldAtFullDraw < 0.25f))
            {
                Assert.That(Time.time, Is.LessThan(end), "waiting for full draw");
                yield return null;
            }

            for (int i = 0; i < archers.Count; i++)
            {
                string who = roster.Prefabs[i].name;
                Transform t = archers[i].transform;
                SoldierBody b = bodies[i];
                Vector3 ls = t.InverseTransformPoint(b.Bone(HumanBodyBones.LeftUpperArm).position);
                Vector3 rs = t.InverseTransformPoint(b.Bone(HumanBodyBones.RightUpperArm).position);
                Vector3 le = t.InverseTransformPoint(b.Bone(HumanBodyBones.LeftLowerArm).position);
                Vector3 re = t.InverseTransformPoint(b.Bone(HumanBodyBones.RightLowerArm).position);
                Vector3 lw = t.InverseTransformPoint(b.Bone(HumanBodyBones.LeftHand).position);
                Vector3 rw = t.InverseTransformPoint(b.Bone(HumanBodyBones.RightHand).position);
                Assert.That(archers[i].TryGetRightHandTarget(out Vector3 nockWorld), Is.True, who);
                Vector3 nock = t.InverseTransformPoint(nockWorld);

                Vector3 across = rs - ls;
                float shoulderYaw = Mathf.Atan2(-across.z, across.x) * Mathf.Rad2Deg;
                float bowArmOut = Vector3.Distance(ls, lw) / (Vector3.Distance(ls, le) + Vector3.Distance(le, lw));

                Vector3 hips = t.InverseTransformPoint(b.Bone(HumanBodyBones.RightUpperLeg).position) - t.InverseTransformPoint(b.Bone(HumanBodyBones.LeftUpperLeg).position);
                Vector3 face = b.Bone(HumanBodyBones.Head).TransformDirection(faces[i]);

                Assert.That(Vector3.Angle(face, archers[i].ViewAnchor.forward), Is.LessThan(10f), $"{who}: looks where he shoots");
                Assert.That(Mathf.Atan2(-hips.z, hips.x) * Mathf.Rad2Deg, Is.GreaterThan(40f), $"{who}: stands side on, not only from the waist up");
                Assert.That(shoulderYaw, Is.GreaterThan(55f), $"{who}: turns side on to draw");
                Assert.That(bowArmOut, Is.GreaterThan(0.95f), $"{who}: bow arm stays straight");
                Assert.That(Vector3.Distance(rs, rw), Is.GreaterThan(0.14f), $"{who}: drawing wrist stays clear of right shoulder");
                Assert.That(rw.z - rs.z, Is.GreaterThan(0.10f), $"{who}: drawing wrist stays in front of right shoulder");
                Assert.That(re.x - rs.x, Is.GreaterThan(0.12f), $"{who}: drawing elbow stays outside the torso");
                Assert.That(re.y, Is.GreaterThan(rs.y - 0.16f), $"{who}: drawing elbow stays up near shoulder level");
                Assert.That(nock.x, Is.GreaterThan(0.04f), $"{who}: arrow nock stays on the aiming side");
                Assert.That(nock.z, Is.GreaterThan(0.05f), $"{who}: arrow nock stays clear in front of the neck");
            }
        }

        [UnityTest]
        public IEnumerator AtGuard_EverySoldierCarriesTheBowClearOfTheBody_StandingRunningAndLookingDown()
        {
            var roster = Load<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset");
            var archers = new List<MeleeCombatant>();
            for (int i = 0; i < roster.Count; i++)
            {
                DuelistBrain brain = Duelist(new Vector3((i - roster.Count / 2) * 3f, 0f, 0f), 0f, null, DuelistProfile.Normal, "W_Bow");
                roster.Dress(brain, i);
                brain.enabled = false;
                archers.Add(brain.GetComponent<MeleeCombatant>());
            }

            SoldierBody[] bodies = archers.ConvertAll(a => a.GetComponent<SoldierBody>()).ToArray();
            void Check(string pose)
            {
                for (int i = 0; i < archers.Count; i++)
                {
                    string who = $"{roster.Prefabs[i].name} ({pose})";
                    Transform t = archers[i].transform;
                    SoldierBody b = bodies[i];
                    Vector3 chest = t.InverseTransformPoint(b.Bone(HumanBodyBones.Chest).position);
                    Vector3 grip = t.InverseTransformPoint(archers[i].WeaponRig.position);
                    Vector3 upLimb = t.InverseTransformPoint(archers[i].WeaponRig.TransformPoint(0f, 0f, 0.55f));
                    Vector3 lowLimb = t.InverseTransformPoint(archers[i].WeaponRig.TransformPoint(0f, 0f, -0.55f));
                    Vector3 rw = t.InverseTransformPoint(b.Bone(HumanBodyBones.RightHand).position);

                    Assert.That(Vector3.Distance(b.LeftGripPoint, archers[i].WeaponRig.position), Is.LessThan(0.03f), $"{who}: left hand on bow grip");
                    Assert.That(grip.z - chest.z, Is.GreaterThan(0.15f), $"{who}: bow grip stays in front of chest");
                    Assert.That(grip.x, Is.LessThan(-0.15f), $"{who}: bow is carried on the left side");
                    Assert.That(upLimb.x, Is.LessThan(-0.15f), $"{who}: upper limb stays clear of face and chest");
                    Assert.That(lowLimb.z - chest.z, Is.GreaterThan(0.10f), $"{who}: lower limb stays ahead of torso");
                    Assert.That(rw.x, Is.GreaterThan(0.15f), $"{who}: right hand stays clear on the right side");
                }
            }

            yield return new WaitForSeconds(0.5f);
            Check("standing");

            for (int frame = 0; frame < 45; frame++)
            {
                foreach (MeleeCombatant a in archers)
                {
                    a.transform.position += a.transform.forward * (4.5f * Time.deltaTime);
                }

                yield return null;
            }

            Check("running");

            foreach (MeleeCombatant a in archers)
            {
                a.ViewAnchor.localRotation = Quaternion.Euler(55f, 0f, 0f);
            }

            yield return new WaitForSeconds(0.5f);
            Check("looking down");

            foreach (MeleeCombatant a in archers)
            {
                a.ViewAnchor.localRotation = Quaternion.Euler(-45f, 0f, 0f);
            }

            yield return new WaitForSeconds(0.4f);
            Check("looking up");
        }

        [UnityTest]
        public IEnumerator AnArcher_KeepsItsDistance_AndHitsAStandingTarget()
        {
            MeleeCombatant target = Fighter("Target", new Vector3(0f, 0f, 9f), 180f, _bow);
            DuelistProfile p = DuelistProfile.Hard;
            p.aimSpread = 0f;
            DuelistBrain brain = Duelist(Vector3.zero, 0f, target, p, "W_Bow");
            brain.GetComponent<MeleeCombatant>().SwayScale = 0f;
            float nearest = float.PositiveInfinity;
            float end = Time.time + 12f;
            while (Time.time < end && _hits.Count == 0)
            {
                nearest = Mathf.Min(nearest, Vector3.Distance(brain.transform.position, target.transform.position));
                yield return null;
            }

            Assert.That(brain.ShotsLoosed, Is.GreaterThanOrEqualTo(1));
            Assert.That(_hits, Is.Not.Empty, "the arrow found a target that stands still");
            Assert.That(_hits[0].Kind, Is.EqualTo(AttackKind.Shot));
            Assert.That(nearest, Is.GreaterThan(6f));
        }

        [UnityTest]
        public IEnumerator AnArcher_MeetsWhoeverGetsClose_WithHisSword_AndTakesUpHisBowAgain()
        {
            MeleeCombatant target = Fighter("Target", new Vector3(0f, 0f, 1.5f), 180f, _bow);
            // The fastest there is: he would be upon his man again before he had the bow in his hand.
            DuelistBrain brain = Duelist(Vector3.zero, 0f, target, DuelistProfile.Hard, "W_Bow", "Soldier_ShadowWarden");
            MeleeCombatant archer = brain.GetComponent<MeleeCombatant>();
            yield return Until(() => archer.Weapon == _bow.SideArm, 3f, "his sword is out");
            target.transform.position = brain.transform.position + brain.transform.forward * 15f;
            Physics.SyncTransforms();
            yield return Until(() => archer.HasBow, 4f, "he has room, and his bow again");
        }

        [UnityTest]
        public IEnumerator AnArcherWithoutArrows_FightsOnWithHisSword()
        {
            MeleeCombatant target = Fighter("Target", new Vector3(0f, 0f, 12f), 180f, _bow);
            DuelistBrain brain = Duelist(Vector3.zero, 0f, target, DuelistProfile.Hard, "W_Bow");
            MeleeCombatant archer = brain.GetComponent<MeleeCombatant>();
            archer.Arrows = new Quiver(new[] { 1, 0 });
            yield return Until(() => archer.Weapon == _bow.SideArm, 8f, "his last arrow is gone");
            Assert.That(_arrows, Has.Count.EqualTo(1));
            Assert.That(archer.IsArcher, Is.False);
        }

        private static IEnumerator Until(System.Func<bool> isSo, float seconds, string what)
        {
            float end = Time.time + seconds;
            while (!isSo())
            {
                Assert.That(Time.time, Is.LessThan(end), "waited in vain: " + what);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AgainstAnArcher_AShieldGoesUp_AndComesDownToStrike()
        {
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            DuelistProfile p = DuelistProfile.Hard;
            p.defendChance = 1f;
            DuelistBrain brain = Duelist(new Vector3(0f, 0f, 9f), 180f, archer, p, "W_ArmingSword");
            MeleeCombatant bearer = brain.GetComponent<MeleeCombatant>();
            bearer.SetShield(Load<ShieldDefinition>(Weapons + "S_Shield.asset"));
            yield return new WaitForSeconds(0.3f);
            archer.TryStartDraw();
            yield return new WaitUntil(() => archer.HeldAtFullDraw > 0.05f);
            Assert.That(bearer.IsBlocking, Is.True, "behind its shield while the string is back");
            AimAt(archer, bearer.transform.position + Vector3.up * 1.2f);
            archer.ReleaseShot();
            yield return Landed();
            Assert.That(_hits, Is.Empty);
            float end = Time.time + 8f;
            yield return new WaitUntil(() => brain.AttacksStarted > 0 || Time.time > end);
            Assert.That(brain.AttacksStarted, Is.GreaterThan(0), "it came all the way and struck");
        }

        [UnityTest]
        public IEnumerator AgainstAnArcher_WithoutAShield_ItZigzagsIn()
        {
            MeleeCombatant archer = Fighter("Archer", Vector3.zero, 0f, _bow);
            DuelistProfile p = DuelistProfile.Hard;
            p.defendChance = 1f;
            DuelistBrain brain = Duelist(new Vector3(0f, 0f, 14f), 180f, archer, p, "W_Longsword");
            yield return new WaitForSeconds(0.2f);
            archer.TryStartDraw();
            yield return new WaitForSeconds(1.6f);
            Assert.That(brain.DefensesChosen, Is.GreaterThanOrEqualTo(1));
            Vector3 at = brain.transform.position;
            Assert.That(at.z, Is.LessThan(11f), "closes in");
            Assert.That(brain.GetComponent<MeleeCombatant>().IsBlocking, Is.False, "a sword stops no arrow");
        }

        // ------------------------------------------------------------------ helpers

        private static IEnumerator Shoot(MeleeCombatant archer)
        {
            Assert.That(archer.TryStartDraw(), Is.True);
            yield return new WaitUntil(() => archer.HeldAtFullDraw > 0f);
            Assert.That(archer.ReleaseShot(), Is.True);
        }

        private IEnumerator Landed()
        {
            float end = Time.time + 6f;
            yield return new WaitUntil(() => _arrows.TrueForAll(a => a == null || !a.IsFlying) || Time.time > end);
        }

        private static void AimAt(MeleeCombatant archer, Vector3 point) => archer.ViewAnchor.LookAt(point);

        private DuelistBrain Duelist(Vector3 feet, float yaw, MeleeCombatant opponent, DuelistProfile profile, string weapon,
            string soldier = "Soldier_RomanInfantry")
        {
            var go = Object.Instantiate(Load<GameObject>(DuelistPath), feet, Quaternion.Euler(0f, yaw, 0f));
            _spawned.Add(go);
            // Always the same man: left to chance, how fast he runs would change from run to run.
            Assert.That(go.GetComponent<SoldierBody>().Wear(new[] { Load<GameObject>(Soldiers + soldier + ".prefab") }, 0), Is.True);
            var brain = go.GetComponent<DuelistBrain>();
            brain.Opponent = opponent;
            brain.Profile = profile;
            brain.Seed = 7;
            go.GetComponent<MeleeCombatant>().Equip(Load<WeaponDefinition>(Weapons + weapon + ".asset"));
            return brain;
        }

        /// <summary>A fighter built in code: eyes at 1.42 m, a torso and a head.</summary>
        private MeleeCombatant Fighter(string name, Vector3 feet, float yaw, WeaponDefinition weapon)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            go.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
            var eye = new GameObject("Eye").transform;
            eye.SetParent(go.transform, false);
            eye.localPosition = new Vector3(0f, 1.42f, 0f);
            go.AddComponent<Health>();
            go.AddComponent<Stamina>();
            Zone(go.transform, "Torso", new Vector3(0f, 1.2f, 0f), 0.22f, 0.9f, BodyZone.Torso);
            Zone(go.transform, "Head", new Vector3(0f, 1.88f, 0f), 0.13f, 0.26f, BodyZone.Head);
            var combatant = go.AddComponent<MeleeCombatant>();
            combatant.Configure(weapon, eye);
            combatant.SwayScale = 0f;
            Physics.SyncTransforms();
            return combatant;
        }

        private static void Zone(Transform parent, string name, Vector3 at, float radius, float height, BodyZone zone)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = at;
            var capsule = part.AddComponent<CapsuleCollider>();
            capsule.radius = radius;
            capsule.height = height;
            capsule.isTrigger = true;
            part.AddComponent<HitZone>().Configure(zone, SurfaceKind.Flesh);
        }

        private static T Load<T>(string path) where T : Object
        {
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, $"missing {path}: run Medieval Combat > Build M0 Arena");
            return asset;
#else
            Assert.Ignore("needs the editor asset database");
            return null;
#endif
        }
    }
}
