using System.Collections;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>A round from stop to stop. At one of them, never the first nor the last, bandits lie in wait; which one is chance.</summary>
    public sealed class PatrolRun : Expedition
    {
        private const float There = 9f, Leash = 26f, Roused = 60f;

        private int _next = 1;
        private bool _known;

        protected override IEnumerator Prepare()
        {
            Job job = Duty.Job;
            int here = Rng.Next(2, job.Stops.Length - 1);
            Vector2 at = job.Stops[here];
            Squad band = Band();
            float turn = (float)Rng.NextDouble() * 360f;
            for (int i = 0; i < job.Raiders; i++)
            {
                // Spread out round the place, all with an eye on where he comes from.
                float a = (turn + i * 360f / job.Raiders) * Mathf.Deg2Rad;
                Vector3 place = OnGround(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 5f), from = OnGround(job.Stops[here - 1]);
                Bandit(band, new Station { Place = place, Facing = Flat(from - place).normalized, Leash = Leash }, bow: i == 3);
                yield return null;
            }
        }

        protected override void Look()
        {
            if (Player.IsDead)
            {
                if (BanditsStanding == 0)
                {
                    End(false, "任務失敗", "埋伏的人都死了，但你沒走完這一圈");
                }

                return;
            }

            if (!_known && IsFight)
            {
                _known = true;
                Rouse(Roused);
            }

            Vector2[] stops = Duty.Job.Stops;
            if (_next < stops.Length && Flat(OnGround(stops[_next]) - Player.transform.position).sqrMagnitude < There * There)
            {
                _next++;
            }

            if (_next >= stops.Length && BanditsStanding == 0)
            {
                End(true, "巡邏完成", $"走完一圈，還有 {PartyStanding} 個同伴站著");
            }
        }

        protected override string Says(out Vector3? goal)
        {
            Vector2[] stops = Duty.Job.Stops;
            bool round = _next >= stops.Length;
            goal = null;
            if (!round)
            {
                goal = OnGround(stops[_next]);
            }
            else if (BanditsStanding > 0)
            {
                foreach ((MeleeCombatant man, DuelistBrain _) in Bandits)
                {
                    goal = man.IsDead ? goal : man.transform.position;
                }
            }

            string ambush = _known && BanditsStanding > 0 ? $"　　有埋伏！強盜 {BanditsStanding} / {Bandits.Count}" : "";
            return round ? "解決剩下的強盜" + ambush : $"巡邏 {_next - 1} / {stops.Length - 1}{ambush}";
        }
    }
}
