using MedievalCombat.AI;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Raids
{
    /// <summary>Puts single fighters on foot into the country, with the brain they fight a battle with.</summary>
    internal static class Recruit
    {
        public static MeleeCombatant Man(string name, Transform parent, Vector3 place, Vector3 facing, int side,
            GameObject look, WeaponDefinition weapon, ShieldDefinition shield, Fallen fallen)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(place + Vector3.up * 0.05f, Quaternion.LookRotation(facing));
            MeleeCombatant man = TownFighter.Body(go, look, weapon, shield);
            man.Side = side;
            man.Health.Died += (_, _) => fallen.Add(man);
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.01f, go.GetComponent<SoldierBody>().Model.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
            return man;
        }

        /// <summary>One of the bandits, dressed and armed by chance.</summary>
        public static MeleeCombatant Bandit(string name, Transform parent, Vector3 place, Vector3 facing, RaidSettings who, bool bow, System.Random rng, Fallen fallen)
        {
            GameObject look = who.looks[rng.Next(who.looks.Length)];
            RaidSettings.Arms arms = who.arms[rng.Next(who.arms.Length)];
            return bow && who.bows.Length > 0
                ? Man(name, parent, place, facing, Sides.Raiders, look, who.bows[rng.Next(who.bows.Length)], null, fallen)
                : Man(name, parent, place, facing, Sides.Raiders, look, arms.weapon, arms.shield, fallen);
        }

        /// <summary>One with all he fights and rides with, in this squad; he goes at it at once.</summary>
        public static DuelistBrain Stand(Foe who, string name, Host host, Squad squad, Vector3 place, Vector3 facing, Fallen fallen, System.Random rng)
        {
            Stock stock = Stock.Found;
            MeleeCombatant man = who.Pick(stock.Soldiers, stock.Weapons, stock.Mounts)
                .Stand(stock.FighterPrefab, stock.Soldiers, stock.Weapons, host.transform, place + Vector3.up * 0.05f, Quaternion.LookRotation(facing), stock.Mounts);
            man.name = name ?? man.name;
            man.Side = squad.Side;
            man.Health.Died += (_, _) => fallen.Add(man);
            DuelistBrain brain = Enlist(man, host, squad, rng);
            brain.enabled = true;
            return brain;
        }

        /// <summary>Into this squad, with a head of his own.</summary>
        public static DuelistBrain Enlist(MeleeCombatant man, Host host, Squad squad, System.Random rng)
        {
            DuelistBrain brain = man.TryGetComponent(out DuelistBrain own) ? own : man.gameObject.AddComponent<DuelistBrain>();
            brain.Host = host;
            brain.Seed = rng.Next(1, int.MaxValue);
            brain.Profile = DuelSettings.Profile(man.Side == Sides.Raiders ? Duty.Difficulty : DuelSettings.Difficulty);
            brain.ThinkEvery = 0.1f;
            squad.Add(brain);
            return brain;
        }
    }
}
