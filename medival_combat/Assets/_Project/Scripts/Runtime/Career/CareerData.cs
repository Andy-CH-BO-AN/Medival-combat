using System;
using System.Collections.Generic;

namespace MedievalCombat.Career
{
    /// <summary>The best he has done at one place of the Roman city, each of the three on its own.</summary>
    [Serializable]
    public sealed class HeldPost
    {
        /// <summary>The place (<see cref="Invasions.Post.Id"/>).</summary>
        public string post = "";
        public int seconds;
        public int senators;
        public int kills;
    }

    /// <summary>The best time he has run or ridden one of the races in.</summary>
    [Serializable]
    public sealed class RaceTime
    {
        /// <summary>The race (<see cref="Jobs.Job.Id"/>).</summary>
        public string race = "";
        public float seconds;
    }

    /// <summary>Somebody who goes with him for the money he has had.</summary>
    [Serializable]
    public sealed class HiredMan
    {
        /// <summary>What he is (<see cref="Jobs.Company.Kind.Id"/>), and what he is called.</summary>
        public string kind = "", name = "";
        /// <summary>What he has been bought to ride; empty: nothing.</summary>
        public string mount = "";
    }

    /// <summary>
    /// What a career comes to, as it is written to disk. Things are named by their assets (a soldier's prefab,
    /// a weapon's definition), never by their place in a list, so lists may be put in another order; an asset
    /// that somebody may own must therefore keep its name. A field added later keeps its default when an older
    /// file is read; only when an old field changes its meaning does <see cref="Latest"/> go up.
    /// </summary>
    [Serializable]
    public sealed class CareerData
    {
        public const int Latest = 1;

        /// <summary>What everybody starts with: plain clothes and a sword.</summary>
        public const string FirstSoldier = "Soldier_NordicWarrior", FirstWeapon = "W_ArmingSword";

        /// <summary>0 in a file that is no career.</summary>
        public int version;
        public int money;

        public List<string> soldiers = new List<string>();
        public List<string> weapons = new List<string>();
        public List<string> shields = new List<string>();
        public List<string> mounts = new List<string>();

        /// <summary>Who he goes as, and what he takes along; empty for nothing.</summary>
        public string soldier = "";
        public string weapon = "";
        public string secondWeapon = "";
        public string shield = "";
        public string mount = "";

        /// <summary>What everybody starts with, a file from before there were arrows to buy included.</summary>
        public const int FirstArrows = 20;

        /// <summary>His arrows of each <see cref="Combat.ArrowKind"/>, by its number.</summary>
        public int[] arrows = { FirstArrows, 0 };

        /// <summary>What there is to eat and drink in his pack, by the number of each <see cref="Food"/>: a loaf to begin with.</summary>
        public int[] food = { 1, 0, 0, 0 };

        /// <summary>The jobs he has done at least once.</summary>
        public List<string> done = new List<string>();
        /// <summary>Points in each <see cref="Skill"/>, by its number.</summary>
        public int[] practice = new int[Skills.Count];
        /// <summary>The best he has done at each place he has held against the Germans.</summary>
        public List<HeldPost> held = new List<HeldPost>();
        /// <summary>His best time in each race he has come home from.</summary>
        public List<RaceTime> raced = new List<RaceTime>();
        /// <summary>Soldiers he has beaten in a trial of strength, by the names of their bodies.</summary>
        public List<string> beaten = new List<string>();
        /// <summary>Who goes with him, and how many he has hired in all.</summary>
        public List<HiredMan> hired = new List<HiredMan>();
        public int hiredSoFar;
        /// <summary>The messenger has been to see him.</summary>
        public bool called;
        /// <summary>He has been told of the senator in the Roman city.</summary>
        public bool calledToRome;

        public static CareerData New() => new CareerData
        {
            version = Latest,
            soldiers = { FirstSoldier },
            weapons = { FirstWeapon },
            soldier = FirstSoldier,
            weapon = FirstWeapon,
        };
    }
}
