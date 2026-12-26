using System.Collections;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// The bandits' camp (<see cref="CampSite"/>) is taken: they stand about their fires until somebody comes near,
    /// and then all of them join in. It is won when the chief is dead and three quarters of them are down.
    /// </summary>
    public sealed class CampRun : Expedition
    {
        private const float RunsAt = 0.25f;
        /// <summary>At first each minds only who comes this near to his post; once they know, the whole camp (m).</summary>
        private const float Careless = 14f, Roused = 60f, ChiefStays = 16f, SeesFrom = 20f;

        private MeleeCombatant _chief;
        private bool _known;

        protected override IEnumerator Prepare()
        {
            Job job = Duty.Job;
            Squad band = Band();
            for (int i = 0; i < Mathf.Min(job.Raiders, CampSite.Posts.Length); i++)
            {
                (Vector2 at, Vector2 looksAt) = CampSite.Posts[i];
                var station = new Station
                {
                    Place = OnGround(Site.World(at), 3f), Facing = Flat(Site.Place(looksAt) - Site.Place(at)).normalized, Leash = i == 0 ? ChiefStays : Careless,
                };
                MeleeCombatant man = Bandit(band, station, bow: i % 6 == 5, foe: i == 0 ? job.Foe : null);
                _chief = i == 0 ? man : _chief;
                yield return null;
            }

            foreach (Ladder ladder in Ladder.All)
            {
                if (Site.Holds(ladder.Foot))
                {
                    // In place of one more on the ground: he keeps watch over the way in.
                    // Until they know, he takes those far off for travellers.
                    Vector3 foot = ladder.Foot;
                    Bandit(band, new Station
                    {
                        Place = ladder.Deck, Facing = ladder.Facing, Tower = ladder, Leash = SeesFrom,
                        Only = at => _known || Flat(at - foot).sqrMagnitude < SeesFrom * SeesFrom,
                    }, bow: true);
                    break;
                }
            }
        }

        protected override void Look()
        {
            if (!_known && IsFight)
            {
                _known = true;
                Rouse(Roused);
            }

            int standing = BanditsStanding;
            if (!_chief.IsDead || standing > Bandits.Count * RunsAt)
            {
                return;
            }

            foreach ((MeleeCombatant man, DuelistBrain brain) in Bandits)
            {
                if (!man.IsDead)
                {
                    // Off through the gap in the west, or the way they came.
                    Vector2 away = Site.Ways[Site.Ways.Length - 1][Site.Ways[Site.Ways.Length - 1].Length - 1];
                    Vector3 place = OnGround(away);
                    brain.Hold(new Station { Place = place, Facing = Flat(place - Site.Position).normalized, Leash = 0f });
                }
            }

            End(true, "營地攻下了", Player.IsDead ? "你倒下了，但頭子死了，剩下的跑進樹林裡" : standing > 0 ? $"頭子死了，剩下 {standing} 個跑進樹林裡" : "一個也沒跑掉");
        }

        protected override string Says(out Vector3? goal)
        {
            goal = _known ? _chief.IsDead ? (Vector3?)null : _chief.transform.position : Site.Position;
            return !_known ? "沿著路走，強盜的營地就在前面" : $"強盜 {BanditsStanding} / {Bandits.Count}　　{(_chief.IsDead ? "頭子死了" : "頭子還活著")}　　同伴 {PartyStanding}";
        }
    }
}
