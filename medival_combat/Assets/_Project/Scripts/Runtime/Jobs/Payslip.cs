using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Career;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// What a job pays, and for what. Whoever fails is still paid for the damage he did and the men he killed,
    /// so it always pays to go on fighting.
    /// </summary>
    public readonly struct Payslip
    {
        /// <summary>Hit points for one coin; coins for a kill.</summary>
        public const float DamagePerCoin = 10f;
        public const int PerKill = 15;
        /// <summary>For each senator alive, every minute.</summary>
        public const int PerSenator = 2;
        /// <summary>For them no more than this: as much as for all thirty in twenty minutes. Else it would pay to sit still behind the others.</summary>
        public const int MostForSenators = 1200;
        /// <summary>
        /// For a kill of those who went with him, and hit points of theirs for one coin; both together never more than
        /// the job itself pays. If all of them come back, <see cref="OfCompletion"/> of what the job pays; if half do, half of that.
        /// </summary>
        public const int PerMatesKill = 3;
        public const float MatesDamagePerCoin = 50f, OfCompletion = 0.5f;

        public readonly int Damage, Kills, Senators, Completion, Survival;
        /// <summary>For those who went with him and are alive, for whom they killed and for what else they did.</summary>
        public readonly int MatesAlive, MatesKills, MatesDamage;

        private Payslip(int damage, int kills, int senators, int completion, int survival, (int alive, int kills, int damage) mates)
        {
            (MatesAlive, MatesKills, MatesDamage) = mates;
            Damage = damage;
            Kills = kills;
            Senators = senators;
            Completion = completion;
            Survival = survival;
        }

        public int Total => Damage + Kills + Senators + Completion + Survival + MatesAlive + MatesKills + MatesDamage;

        /// <param name="alive">He is on his feet. That counts only if he has hit somebody.</param>
        public static Payslip For(Job job, Score score, bool done, bool alive) => new Payslip(
            job.IsFriendly ? 0 : Mathf.FloorToInt(score.Damage / DamagePerCoin), job.IsFriendly ? 0 : score.Kills * PerKill, Mathf.Min(score.Senators * PerSenator, MostForSenators),
            done || job.PaysForEach ? Mathf.FloorToInt(job.Completion * score.Share) : 0, done && alive && score.Damage > 0f ? job.Survival : 0,
            done && job.HasMates && score.Damage > 0f ? ForMates(job.Completion, score.Mates.Count, score.MatesStanding, score.MatesKills, score.MatesDamage) : default);

        /// <summary>What the others are worth on a job that pays so much. Only if it is done, and he has not stood idle behind them.</summary>
        public static (int alive, int kills, int damage) ForMates(int completion, int mates, int standing, int kills, float damage)
        {
            if (mates == 0)
            {
                return default;
            }

            int forKills = Mathf.Min(completion, kills * PerMatesKill);
            return (Mathf.FloorToInt(completion * OfCompletion * standing / mates), forKills, Mathf.Min(completion - forKills, Mathf.FloorToInt(damage / MatesDamagePerCoin)));
        }
    }

    /// <summary>The end of a job: how it went, what it paid, and the way back. Drawn by whoever shows the result.</summary>
    public sealed class Settlement
    {
        private readonly string _title, _says;
        private readonly bool _good;
        /// <summary>As it was when it was decided; he may still strike at those who run.</summary>
        private readonly float _damage;
        private readonly int _kills;
        private readonly int _mates, _matesStanding, _matesKills;
        private readonly float _matesDamage;
        /// <summary>Points for the senators; null: it was not about them.</summary>
        private readonly int? _senators;
        private readonly Payslip _pay;
        /// <summary>What the whole job pays, and what he had staked on it; null: it was no fight among friends.</summary>
        private readonly int _completion;
        private readonly bool _race, _joust;
        private readonly int? _stake;
        private readonly int _money;
        private string _learnt;
        private bool _soFar;

        private Settlement(string title, string says, bool good, Score score, Payslip pay)
        {
            _title = title;
            _says = says;
            _good = good;
            _damage = score.Damage;
            _kills = score.Kills;
            (_mates, _matesStanding, _matesKills, _matesDamage) = (score.Mates.Count, score.MatesStanding, score.MatesKills, score.MatesDamage);
            _senators = Duty.Job?.Kind == JobKind.Invasion ? score.Senators : (int?)null;
            _pay = pay;
            _completion = Duty.Job?.Completion ?? 0;
            (_race, _joust) = (Duty.Job?.Kind is JobKind.Race or JobKind.Butts, Duty.Job != null && Duty.Job.PaysForEach);
            _stake = Duty.Job != null && Duty.Job.IsFriendly ? Duty.Job.Stake : (int?)null;
            _money = PlayerCareer.Current.Money;
            Answers = new MenuList().Add(MenuRow.Do("繼續", Duty.GoHome));
            Go = Duty.GoHome;
        }

        public MenuList Answers { get; private set; }
        /// <summary>What happens when he only wants to get on.</summary>
        public System.Action Go { get; private set; }
        public Payslip Pay => _pay;

        /// <summary>Pays him for the job he is on, once.</summary>
        public static Settlement Of(bool done, bool alive, string title, string says)
        {
            Payslip pay = Payslip.For(Duty.Job, Duty.Score, done, alive);
            string learnt = Learn(pay.Total, done ? Duty.Job.Id : null, Duty.Score.Practice);
            string lost = Company.CountTheFallen();
            return new Settlement(title, lost != null ? $"{says}。{lost}" : says, done, Duty.Score, pay) { _learnt = learnt };
        }

        /// <summary>Puts it all into his career. In words, the skills that have risen a level; null: none.</summary>
        public static string Learn(int money, string done, IReadOnlyList<float> practice)
        {
            int[] before = Levels();
            PlayerCareer.Current.Settle(money, done, practice);
            int[] now = Levels();
            var learnt = new List<string>();
            for (int i = 0; i < now.Length; i++)
            {
                if (now[i] > before[i])
                {
                    learnt.Add($"{Skills.Name((Skill)i)} {now[i]} 級");
                }
            }

            return learnt.Count > 0 ? "技能提升：" + string.Join("、", learnt) : null;
        }

        /// <summary>Between two rounds: nothing is paid yet, he only sees what it has come to.</summary>
        public static Settlement Between(string title, string says) =>
            new Settlement(title, says, true, Duty.Score, Payslip.For(Duty.Job, Duty.Score, false, true))
            {
                _soFar = true,
                Go = Duty.NextRound,
                Answers = new MenuList().Add(MenuRow.Do("下一場", Duty.NextRound)).Add(MenuRow.Do("放棄任務（沒有報酬）", Duty.GoHome, apart: true)),
            };

        private static int[] Levels()
        {
            var levels = new int[Skills.Count];
            for (int i = 0; i < levels.Length; i++)
            {
                levels[i] = PlayerCareer.Current.Level((Skill)i);
            }

            return levels;
        }

        /// <summary>The whole page, in menu units.</summary>
        public void Draw()
        {
            const float left = 90f, width = 900f, line = 42f;
            MenuStyle.ShadeLeft(_senators.HasValue ? MenuPage.Shade : 1150f);
            float y = MenuStyle.Height * 0.14f;
            MenuStyle.Word(new Rect(left + 22f, y, width, 80f), _title, MenuStyle.Name, _good ? MenuStyle.Gold : MenuStyle.Blood);
            y += 84f;
            y += MenuStyle.Paragraph(left + 24f, y, 820f, _says, MenuStyle.Speech, 0.8f) + 32f;
            if (_stake.HasValue)
            {
                Line($"打倒　{_kills} 人", 0);
                Line(_stake > 0 ? $"賭注 {_stake} 枚，連彩金" : "彩頭", _pay.Completion);
                Finish();
                return;
            }

            Line($"造成傷害　{Mathf.FloorToInt(_damage)}", _pay.Damage, $"每 {Payslip.DamagePerCoin:0} 點 1 枚");
            Line($"殺敵　{_kills} 人", _pay.Kills, $"每人 {Payslip.PerKill} 枚");
            if (_senators.HasValue)
            {
                Line($"元老　{_senators.Value} 分", _pay.Senators, $"活著的每位每分鐘 {Payslip.PerSenator} 枚，最多 {Payslip.MostForSenators} 枚");
            }

            Line(_joust ? "比武獎金" : _race ? "名次獎金" : "完成任務", _pay.Completion, "守住，或撐滿五分鐘");
            if (!_race && !_joust)
            {
                Line(_senators.HasValue ? "站到最後" : "活著回來", _pay.Survival, "算完成，打到最後你還站著");
            }

            if (_mates > 0)
            {
                Line($"友軍活著　{_matesStanding} / {_mates} 人", _pay.MatesAlive, $"算完成，全部活著加 {_completion * Payslip.OfCompletion:0} 枚");
                Line($"隊友殺敵　{_matesKills} 人", _pay.MatesKills, $"算完成，每人 {Payslip.PerMatesKill} 枚");
                Line($"隊友傷害　{Mathf.FloorToInt(_matesDamage)}", _pay.MatesDamage, $"算完成，每 {Payslip.MatesDamagePerCoin:0} 點 1 枚");
            }

            Finish();

            void Finish()
            {
                y += 12f;
                Line(_soFar ? "目前累積" : "報酬", _pay.Total, whole: true);
                Line("現在有", _money, whole: true);
                if (_learnt != null)
                {
                    MenuStyle.Word(new Rect(left + 24f, y + 6f, width, line), _learnt, MenuStyle.Row, MenuStyle.Gold);
                    y += line + 6f;
                }

                Answers.Draw(left, y + 24f, 700f);
            }

            // The invasion is taken without a word on how it is paid, so it is said here.
            void Line(string what, int coins, string rate = null, bool whole = false)
            {
                float alpha = coins > 0 ? 0.95f : 0.45f;
                MenuStyle.Word(new Rect(left + 24f, y, 420f, line), what, MenuStyle.RowLabel, alpha);
                MenuStyle.Word(new Rect(left + 444f, y, 260f, line), $"{coins} 枚", MenuStyle.Row, whole ? MenuStyle.Gold : MenuStyle.Paper, alpha);
                if (_senators.HasValue)
                {
                    MenuStyle.Word(new Rect(left + 584f, y + 9f, 600f, line), rate, MenuStyle.Small, 0.5f);
                }

                y += line;
            }
        }
    }
}
