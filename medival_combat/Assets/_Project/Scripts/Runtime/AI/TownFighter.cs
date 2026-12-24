using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>Puts together someone of a town who can be hurt and hits back.</summary>
    public static class TownFighter
    {
        /// <summary>A whole fighter on <paramref name="go"/>: controller, hit zones, body, weapon and the brain that keeps the peace until someone is struck.</summary>
        public static TownVillagerBrain Build(GameObject go, GameObject look, WeaponDefinition weapon, ShieldDefinition shield = null)
        {
            Body(go, look, weapon, shield);
            return go.AddComponent<TownVillagerBrain>();
        }

        /// <summary>The same without a brain.</summary>
        public static MeleeCombatant Body(GameObject go, GameObject look, WeaponDefinition weapon, ShieldDefinition shield = null)
        {
            var controller = go.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.35f;
            controller.slopeLimit = 45f;
            controller.skinWidth = 0.03f;
            controller.minMoveDistance = 0f;

            go.AddComponent<Health>();
            MannequinFactory.Build(go, null, null, null);
            go.AddComponent<SoldierBody>().Configure(new[] { look }, 0);

            var eye = new GameObject("ViewAnchor").transform;
            eye.SetParent(go.transform, false);
            eye.localPosition = MannequinFactory.EyePosition;
            go.AddComponent<FirstPersonMotor>().Configure(eye);

            var weaponRig = new GameObject("WeaponRig").transform;
            weaponRig.SetParent(eye, false);
            go.AddComponent<Stamina>();
            var combatant = go.AddComponent<MeleeCombatant>();
            combatant.Configure(weapon, eye, weaponRig);
            if (shield != null)
            {
                combatant.SetShield(shield);
            }

            go.AddComponent<HitReactions>();
            return combatant;
        }

        /// <summary>Spawns a mount at <paramref name="position"/> and seats <paramref name="fighter"/> in the saddle at once.</summary>
        public static Mount Mount(MeleeCombatant fighter, GameObject mountPrefab, Transform parent, Vector3 position, Quaternion rotation)
        {
            if (fighter == null || mountPrefab == null || !mountPrefab.TryGetComponent(out Mount prefab))
            {
                return null;
            }

            Vector3 spawnPos = position + Vector3.up * 0.35f;
            Mount mount = Object.Instantiate(prefab, spawnPos, rotation, parent);
            mount.name = $"GuardMount_{fighter.name}";
            mount.Motor.Place(spawnPos, rotation.eulerAngles.y);
            Rider.Of(fighter).Mount(mount, atOnce: true);
            return mount;
        }
    }
}
