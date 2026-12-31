using System;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>A guard of a town who can be asked for a trial of strength: look at him and E.</summary>
    public sealed class Challenge : Spot
    {
        private MeleeCombatant _self;
        private TownVillagerBrain _brain;
        private Action<Foe> _ask;

        /// <summary>To every guard of the town who stands or goes about on foot, but for those who give jobs.</summary>
        public static void Among(Transform town, Action<Foe> ask)
        {
            foreach (TownVillagerBrain brain in town.GetComponentsInChildren<TownVillagerBrain>())
            {
                if (brain.IsArmed && !brain.TryGetComponent(out Giver _) && brain.TryGetComponent(out MeleeCombatant man) && man.Ride == null)
                {
                    Challenge one = brain.gameObject.AddComponent<Challenge>();
                    (one._self, one._brain, one._ask) = (man, brain, ask);
                }
            }
        }

        private bool Listens => _self != null && !_self.IsDead && _brain.enabled && !_brain.IsProvoked;

        public override Vector3 Point => transform.position + Vector3.up * 1.4f;
        public override float Size => 0.35f;
        public override float NameHeight => 0.7f;
        public override bool NeedsSight => true;
        public override string Title => Listens ? "守衛" : string.Empty;
        public override string MineVerb => Listens ? "切磋" : null;

        /// <summary>As he stands there, or with a sword if what he has is not in the lists.</summary>
        public override void UseMine()
        {
            Stock stock = Stock.Found;
            int weapon = stock.Weapons.IndexOf(_self.Weapon);
            string shield = _self.Shield != null ? _self.Shield.name : string.Empty;
            string look = TryGetComponent(out SoldierBody body) ? body.LookName : string.Empty;
            _ask(new Foe(stock.Soldiers.Find(look) >= 0 ? look : Career.CareerData.FirstSoldier, weapon >= 0 && !_self.IsArcher ? stock.Weapons.Id(weapon) : "W_ArmingSword", shield));
        }
    }
}
