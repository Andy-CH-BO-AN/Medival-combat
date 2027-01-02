using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Invasions;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    public enum JobKind
    {
        /// <summary>One man against one, to the death; or against several, one after the other.</summary>
        Duel,
        /// <summary>A raid on the town, to be held off with its guards.</summary>
        Defence,
        /// <summary>One of the drills of the training ground.</summary>
        Lesson,
        /// <summary>A battle, in the open or for the fortress (see <see cref="Battles.BattleMatch"/>).</summary>
        Battle,
        /// <summary>The bandits' camp outside a town, to be taken with a few of its guards.</summary>
        Camp,
        /// <summary>A round outside a town, from stop to stop; at one of them somebody waits.</summary>
        Patrol,
        /// <summary>The Germans ride into the Roman city, and he holds a place of his choice for as long as he can.</summary>
        Invasion,
        /// <summary>A few against as many, to nobody's death (see <see cref="Bouts"/>).</summary>
        Bout,
        /// <summary>From the square far outside and back, against others, past those who lie in wait (see <see cref="RaceRun"/>).</summary>
        Race,
        /// <summary>With a troop of riders after those who roam outside (see <see cref="SweepRun"/>).</summary>
        Scouts,
        /// <summary>With blunt lances along a rail, against one after the other (see <see cref="JoustRun"/>).</summary>
        Joust,
        /// <summary>At the head of the Roman cavalry, thirty to ninety of them, from the plaza to the camps far outside and home again (see <see cref="MarchRun"/>).</summary>
        March,
        /// <summary>Three hundred of them against an army that waits outside the gate (see <see cref="CampaignRun"/>).</summary>
        Campaign,
        /// <summary>With a merchant and his wagons from the square far outside, past those who lie in wait (see <see cref="EscortRun"/>).</summary>
        Escort,
        /// <summary>With bows over a rope that nobody may cross, against one after the other (see <see cref="BowDuelRun"/>).</summary>
        BowDuel,
        /// <summary>At targets, each round further off, against three others (see <see cref="ButtsRun"/>).</summary>
        Butts,
    }

    /// <summary>Somebody to fight, named by assets like everything a career knows. Empty: goes without.</summary>
    public sealed class Foe
    {
        public string Look, Weapon, Shield, Mount;

        public Foe(string look, string weapon, string shield = "", string mount = "")
        {
            Look = look;
            Weapon = weapon;
            Shield = shield;
            Mount = mount;
        }

        public FighterPick Pick(SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts) => new FighterPick
        {
            Look = soldiers == null ? 0 : Mathf.Max(0, soldiers.Find(Look)),
            Weapon = weapons == null ? 0 : Mathf.Max(0, weapons.Find(Weapon)),
            Shield = weapons == null ? 0 : weapons.FindShield(Shield),
            Mount = mounts == null ? 0 : mounts.Find(Mount),
        };
    }

    /// <summary>Something the player is paid for. All of them are in <see cref="JobBook"/>.</summary>
    public sealed class Job
    {
        /// <summary>What the save file calls it; it never changes.</summary>
        public string Id;
        public string Title;
        /// <summary>What he who gives it says about it, a line each.</summary>
        public string[] Brief;
        /// <summary>What the player answers when he takes it, and when he does not.</summary>
        public string Yes = "接下", No = "再想想";
        /// <summary>Who gives it (<see cref="Giver.Person.Id"/>).</summary>
        public string Giver;
        public JobKind Kind;
        /// <summary>Where it is fought.</summary>
        public DuelField Field;
        public Foe Foe;
        /// <summary>Of a tournament: whom he meets in each round, in place of <see cref="Foe"/>.</summary>
        public Foe[] Rounds;
        /// <summary>Of a defence and an escort: how many come, and through which gates (numbers of the <see cref="Raids.RaidPlan"/>).</summary>
        public int Raiders;
        public int[] Gates;
        /// <summary>Of a camp and a patrol: who goes with him, beside the one who gave the job. On a camp <see cref="Foe"/> is the chief.</summary>
        public Foe[] Party;
        /// <summary>Of a patrol: where he begins, and then the stops; X and Z.</summary>
        public Vector2[] Stops;
        /// <summary>Of a battle: men on his side, he among them, and on the other; who lives in the fortress; he is one of those who storm it.</summary>
        public int Mine, Theirs, Civilians;
        public bool Attacks;
        /// <summary>Of a battle: how much of each <see cref="Battles.TroopKind"/> there is on both sides.</summary>
        public int[] Shares = { 4, 3, 2, 1 };
        /// <summary>Of a battle: the others are bandits, not an army.</summary>
        public bool Bandits;
        /// <summary>Which drill (see <see cref="Arena.TrainingLessons"/>).</summary>
        public int Lesson;
        /// <summary>Done once, it is not offered again.</summary>
        public bool Once;
        /// <summary>One of the first a beginner gets: whoever he meets on it fights as on the easy setting, whatever is picked.</summary>
        public bool Easy;
        /// <summary>Who meets whom, where nobody is to die of it.</summary>
        public FriendlyBout Bout;
        /// <summary>He has put down so much of his own when he took it. It is gone if he loses; what he wins has it in it.</summary>
        public int Stake;
        /// <summary>Of a race: everybody goes on his own feet.</summary>
        public bool OnFoot;
        /// <summary>And how many run against him.</summary>
        public int Racers;
        /// <summary>It sets out from the square of a place into all of its country (<see cref="Venture"/>).</summary>
        public bool IsVenture => Kind is JobKind.Race or JobKind.Scouts or JobKind.Joust or JobKind.March or JobKind.Campaign or JobKind.Escort or JobKind.BowDuel or JobKind.Butts;
        /// <summary>One opponent after the other: who loses to one is paid for those he has beaten (<see cref="Score.Share"/>).</summary>
        public bool PaysForEach => Kind is JobKind.Joust or JobKind.BowDuel;
        /// <summary>Nobody pays for wounds and killed men here.</summary>
        public bool IsFriendly => Bout != null;
        /// <summary>Of a troop of riders: whom it rides against; null: whoever roams about there. Those who give it let him pick how many ride with him (<see cref="With"/>).</summary>
        public Cavalry Against;
        /// <summary>The same with so many riders, he among them. The others are more or fewer in the same measure, and so is what it pays.</summary>
        public Job With(int riders, Cavalry against)
        {
            var other = (Job)MemberwiseClone();
            float more = (float)riders / Mine;
            (other.Mine, other.Theirs, other.Against) = (riders, Mathf.RoundToInt(Theirs * more), against);
            (other.Completion, other.Survival) = (Mathf.RoundToInt(Completion * more), Mathf.RoundToInt(Survival * more));
            return other;
        }

        /// <summary>For doing it, and for being on one's feet at the end.</summary>
        public int Completion = 60, Survival = 20;

        /// <summary>Others fight beside him, and what becomes of them is paid for (<see cref="Payslip.ForMates"/>).</summary>
        public bool HasMates => Kind is JobKind.Defence or JobKind.Battle or JobKind.Camp or JobKind.Patrol or JobKind.Invasion or JobKind.Scouts or JobKind.March or JobKind.Campaign or JobKind.Escort;

        /// <summary>The scene it is done in.</summary>
        public string Scene => Kind switch
        {
            JobKind.Defence or JobKind.Camp or JobKind.Patrol => Field == DuelField.VikingTown ? GameScenes.ExploreVikingTown : GameScenes.TownExplore,
            JobKind.Lesson => GameScenes.FieldTraining,
            JobKind.Invasion => InvasionPlan.Scene,
            JobKind.Battle or JobKind.Bout or JobKind.Race or JobKind.Scouts or JobKind.Joust or JobKind.March or JobKind.Campaign or JobKind.Escort or JobKind.BowDuel or JobKind.Butts => BattleSettings.SceneOf(Field),
            _ => DuelSettings.SceneOf(Field),
        };
    }
}
