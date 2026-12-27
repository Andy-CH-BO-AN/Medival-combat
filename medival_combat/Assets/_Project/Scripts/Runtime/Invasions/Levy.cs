using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Invasions
{
    /// <summary>Takes men of either side into the fight: what each of them has to know, and who has to know of him.</summary>
    public sealed class Levy
    {
        private readonly Thrift _thrift;
        private readonly AllegianceLight _lights;
        private readonly Fallen _fallen;
        private readonly DuelistProfile _profile;

        public readonly InvasionPlan Plan;
        public readonly NavGround Ground;
        public readonly Host Host;
        public readonly MeleeCombatant Player;
        public readonly System.Random Random;
        /// <summary>Where he hears from: his own head, or behind the one he watches after he has fallen.</summary>
        public Vector3 Ears => Camera.main != null ? Camera.main.transform.position : Player.transform.position;

        public Levy(InvasionPlan plan, NavGround ground, Host host, MeleeCombatant player, Thrift thrift, AllegianceLight lights, Fallen fallen)
        {
            (Plan, Ground, Host, Player, _thrift, _lights, _fallen) = (plan, ground, host, player, thrift, lights, fallen);
            Random = plan.Seed != 0 ? new System.Random(plan.Seed) : new System.Random();
            _profile = DuelSettings.Profile(plan.Difficulty);
        }

        /// <summary>He steps from one row of the arena's seats up to the next: they are higher than any step elsewhere.</summary>
        public static void LetClimbSeats(MeleeCombatant man)
        {
            const float more = 0.05f;
            man.GetComponent<CharacterController>().stepOffset = Arena.ColosseumLayout.RowRise + more;
        }

        /// <summary>He goes with this squad from now on. His brain is off still.</summary>
        public DuelistBrain Enlist(MeleeCombatant man, Squad squad)
        {
            man.Side = squad.Side;
            LetClimbSeats(man);
            var brain = man.GetComponent<DuelistBrain>();
            (brain.Host, brain.Seed, brain.Profile, brain.ThinkEvery) = (Host, Random.Next(1, int.MaxValue), _profile, 0.1f);
            squad.Add(brain);
            _thrift.Watch(new[] { man });
            _lights.Add(man, Sides.AreFriends(man, Player));
            man.Health.Died += (_, _) => _fallen.Add(man);
            return brain;
        }

        /// <summary>Puts somebody dressed and armed like this there, in this squad.</summary>
        public DuelistBrain Stand(Jobs.Foe who, Squad squad, Vector3 place, Vector3 facing, Transform under) =>
            Enlist(who.Pick(Plan.Soldiers, Plan.Weapons, Plan.Mounts)
                .Stand(Plan.FighterPrefab, Plan.Soldiers, Plan.Weapons, under, place + Vector3.up * 0.05f, Quaternion.LookRotation(facing), Plan.Mounts), squad);

        /// <summary>
        /// Up to so many places to stand on foot about this one, on the same floor and to be walked to from it: abreast,
        /// then behind, then before.
        /// </summary>
        public List<Vector3> Places(Vector3 middle, Vector3 facing, int count, float apart, List<Vector3> taken = null)
        {
            const float sameFloor = 0.7f;
            var places = new List<Vector3>();
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            if (!Ground.TryPlace(middle, false, out Vector3 start, 1.5f))
            {
                return places;
            }

            foreach (int rank in new[] { 0, 1, 2, -1, 3, -2, 4, 5 })
            {
                for (int file = 0; file < 9 && places.Count < count; file++)
                {
                    float aside = (file % 2 == 0 ? 1f : -1f) * ((file + 1) / 2);
                    Vector3 wanted = start + (right * aside - facing * rank) * apart;
                    if (Ground.TryPlace(wanted, false, out Vector3 place, 0.35f) && Mathf.Abs(place.y - start.y) < sameFloor
                        && !places.Exists(p => IsNear(p, place)) && (taken == null || !taken.Exists(p => IsNear(p, place)))
                        && Ground.IsReachable(start, place, false))
                    {
                        places.Add(place);
                    }
                }
            }

            taken?.AddRange(places);
            return places;

            bool IsNear(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < apart * apart * 0.6f;
        }
    }
}
