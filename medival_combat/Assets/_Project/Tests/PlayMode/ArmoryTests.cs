using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;

namespace MedievalCombat.Tests
{
    /// <summary>Every weapon and shield the menu offers: does the model match the numbers it fights with?</summary>
    public class ArmoryTests
    {
        private static WeaponCatalog Catalog
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponCatalog>("Assets/_Project/Data/Weapons/WeaponCatalog.asset");
#else
                return null;
#endif
            }
        }

        private static IEnumerable<WeaponDefinition> Hafted => Catalog.Weapons.Where(w => !w.IsBareHanded && !w.IsBow);

        /// <summary>The model's vertices in the weapon's own space: grip at the origin, +Z to the tip, +Y the edge.</summary>
        private static List<Vector3> Vertices(GameObject prefab)
        {
            var all = new List<Vector3>();
            Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                Bounds b = filter.sharedMesh.bounds;
                Matrix4x4 m = toRoot * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
                    all.Add(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, corner)));
                }
            }

            return all;
        }

        [Test]
        public void EveryWeapon_IsAsLongAsItReaches_WithTheGripInTheHand()
        {
            foreach (WeaponDefinition weapon in Hafted)
            {
                List<Vector3> v = Vertices(weapon.ModelPrefab);
                float shift = weapon.ModelOffset.z; // the one-handed spear is held further up its shaft
                float front = v.Max(p => p.z) + shift, back = v.Min(p => p.z) + shift;
                Assert.That(front, Is.EqualTo(weapon.BladeEnd).Within(0.06f), $"{weapon.name}: the tip you see is the tip that hits");
                Assert.That(back, Is.LessThan(-0.02f), $"{weapon.name}: some handle behind the hand");
                Assert.That(Mathf.Abs(v.Max(p => p.x) + v.Min(p => p.x)), Is.LessThan(0.05f), $"{weapon.name}: the hand is on the middle of the haft");
            }
        }

        [Test]
        public void TheGreatAxesEdge_FacesTheKnuckles()
        {
            WeaponDefinition axe = Catalog.Weapons.First(w => w.name == "W_GreatAxe");
            List<Vector3> v = Vertices(axe.ModelPrefab);
            Assert.That(v.Max(p => p.y), Is.GreaterThan(-2f * v.Min(p => p.y)), "one blade, on the side it cuts with");
        }

        [Test]
        public void EveryWeaponAndShield_HasItsOwnNameModelAndTextures()
        {
            Assert.That(Catalog.Weapons.Select(w => w.DisplayName), Is.Unique);
            Assert.That(Catalog.Shields.Select(s => s.DisplayName), Is.Unique);
            Assert.That(Catalog.Shields.Select(s => s.ModelPrefab), Is.Unique);
            foreach (GameObject model in Hafted.Select(w => w.ModelPrefab).Concat(Catalog.Shields.Select(s => s.ModelPrefab)))
            {
                foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Assert.That(renderer.sharedMaterial.GetTexture("_BaseMap"), Is.Not.Null, $"{model.name} has its colours");
                }
            }
        }

        [Test]
        public void TheLongPolearms_KeepToTheirRoles()
        {
            WeaponDefinition partisan = Catalog.Weapons.First(w => w.name == "W_Partisan");
            WeaponDefinition banner = Catalog.Weapons.First(w => w.name == "W_BannerLance");
            Assert.That(partisan.IsTwoHanded && partisan.AllowsSwings && partisan.CanThrust, Is.True, "the partisan cuts and thrusts");
            Assert.That(banner.IsTwoHanded && banner.CanThrust, Is.True);
            Assert.That(banner.AllowsSwings, Is.False, "nobody swings three metres of banner");
            Assert.That(banner.BladeEnd, Is.EqualTo(Hafted.Max(w => w.BladeEnd)), "the longest there is");
        }

        [Test]
        public void TheHuntingBow_IsQuickerAndLighter_AndItsStringMeetsItsLimbs()
        {
            WeaponDefinition bow = Catalog.Weapons.First(w => w.name == "W_Bow");
            WeaponDefinition hunting = Catalog.Weapons.First(w => w.name == "W_HuntingBow");
            Assert.That(hunting.DrawTime, Is.LessThan(bow.DrawTime));
            Assert.That(hunting.ArrowDamage, Is.LessThan(bow.ArrowDamage));
            foreach (WeaponDefinition w in new[] { bow, hunting })
            {
                var line = w.ModelPrefab.GetComponentInChildren<LineRenderer>(true);
                Vector3[] limbs = w.ModelPrefab.transform.Find("Limbs").GetComponent<MeshFilter>().sharedMesh.vertices;
                foreach (int end in new[] { 0, 2 })
                {
                    Assert.That(limbs.Min(v => Vector3.Distance(v, line.GetPosition(end))), Is.LessThan(0.04f), $"{w.name}: the string is tied to the limb");
                }
            }
        }

        [Test]
        public void EveryShield_CoversTheChest_AndStopsBelowTheEyes()
        {
            Assert.That(Catalog.Shield(0), Is.Null, "0 is no shield");
            Assert.That(Catalog.Shield(Catalog.Shields.Count + 1), Is.Null, "a saved pick that is gone");
            Assert.That(Catalog.Shields[0].name, Is.EqualTo("S_Shield"), "a shield saved as 1 stays the one it was");
            foreach (ShieldDefinition shield in Catalog.Shields)
            {
                var face = shield.ModelPrefab.GetComponentInChildren<ShieldFace>(true).GetComponent<BoxCollider>();
                Assert.That(face.isTrigger, Is.True);
                Assert.That(face.size.x, Is.GreaterThan(0.5f), $"{shield.name} is wide enough");
                float rim = shield.RaisedPose.position.y + face.center.y + face.size.y * 0.5f;
                Assert.That(rim, Is.InRange(-0.25f, 0.02f), $"{shield.name}: raised, you still see over it");
            }
        }
    }
}
