using System.Collections;
using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;

namespace MedievalCombat.Tests
{
    /// <summary>A flat, empty field for the tests on horseback, with real fighters and mounts to put on it.</summary>
    internal sealed class MountTestWorld
    {
        private readonly List<GameObject> _made = new List<GameObject>();
        private readonly int _frameRate;

        public readonly SoldierRoster Soldiers = Load<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset");
        public readonly WeaponCatalog Weapons = Load<WeaponCatalog>("Assets/_Project/Data/Weapons/WeaponCatalog.asset");
        public readonly MountRoster Mounts = Load<MountRoster>("Assets/_Project/Data/MountRoster.asset");
        private readonly GameObject _fighter = Load<GameObject>("Assets/_Project/Prefabs/Duelist.prefab");

        public MountTestWorld()
        {
            _frameRate = Application.targetFrameRate;
            Application.targetFrameRate = 60;
            GameObject ground = Box("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(400f, 1f, 400f));
            ground.AddComponent<Surface>().Kind = SurfaceKind.Dirt;
        }

        public void Clear()
        {
            foreach (GameObject o in _made)
            {
                if (o != null)
                {
                    o.SetActive(false);
                    Object.Destroy(o);
                }
            }

            _made.Clear();
            Application.targetFrameRate = _frameRate;
        }

        public static T Load<T>(string path) where T : Object
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }

        public GameObject Box(string name, Vector3 at, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.position = at;
            box.transform.localScale = size;
            _made.Add(box);
            return box;
        }

        /// <summary>A soldier with this weapon standing here, on this mount (0 on foot), who does nothing by himself.</summary>
        public MeleeCombatant Fighter(Vector3 at, float yaw, string weapon = "W_ArmingSword", int mount = 0, int shield = 0)
        {
            int index = Weapons.IndexOf(Load<WeaponDefinition>($"Assets/_Project/Data/Weapons/{weapon}.asset"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), weapon);
            var pick = new FighterPick { Weapon = index, Shield = shield, Mount = mount };
            MeleeCombatant fighter = pick.Stand(_fighter, Soldiers, Weapons, null, at + Vector3.up * 0.03f, Quaternion.Euler(0f, yaw, 0f), Mounts);
            _made.Add(fighter.gameObject);
            if (fighter.Ride != null)
            {
                _made.Add(fighter.Ride.gameObject);
            }

            return fighter;
        }

        public Mount Mount(int number, Vector3 at, float yaw = 0f)
        {
            Mount mount = Object.Instantiate(Mounts.Prefab(number), at + Vector3.up * 0.02f, Quaternion.Euler(0f, yaw, 0f));
            _made.Add(mount.gameObject);
            return mount;
        }

        /// <summary>Rides on for this long.</summary>
        public static IEnumerator Drive(Mount mount, float seconds, float drive = 1f, float turn = 0f, bool full = true)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                mount.Motor.Steer(drive, turn, full);
                yield return null;
            }
        }
    }
}
