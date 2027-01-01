using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
using MedievalCombat.Modes;
using MedievalCombat.Sieges;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// The Roman cavalry rides out: from the plaza down the broad street, two abreast and past a cheering crowd, and out
    /// to the camps of the Germans far from the city, which he takes in any order. When they are all down he leads
    /// home whoever is left; it is done when he is in at the gate again.
    /// </summary>
    public sealed class MarchRun : SweepRun
    {
        /// <summary>The street of the gate they leave by.</summary>
        private const int Street = 0;
        /// <summary>They ride two abreast as far as this outside the wall (m).</summary>
        private const float Clear = 45f;
        /// <summary>The crowd stands so far from the houses, and one from the next (m).</summary>
        private const float FromTheHouses = 1.9f, Apiece = 2.4f;
        private const float CheersEvery = 3.2f, IsHome = 16f;
        private const int PerCamp = 15;
        /// <summary>On the plaza the first squads look across so much of it from the middle of the street, the next stand so far behind them, and this far out from the sand (m).</summary>
        private const float FirstBeside = 11f, NextBeside = 12f, DrawnUpD = 49f;

        private Onlookers _crowd;
        private float _nextCheer;
        private bool _inTown, _goesHome;

        /// <summary>Within the gate, where the crowd waits for them.</summary>
        public Vector3 Home => Country.On(InTheStreet(125f));

        private static Vector2 InTheStreet(float metres)
        {
            Vector3 p = L.Point(RomanCityLayout.MainStreets[Street].Theta, metres);
            return new Vector2(p.x, p.z);
        }

        // ------------------------------------------------------------------ who, and where

        protected override (int melee, int archers, int heavy) Shares(int riders)
        {
            int archers = riders / 3, heavy = Mathf.RoundToInt(riders / 6f);
            return (riders - archers - heavy, archers, heavy);
        }

        protected override int Split(int enemies) => Mathf.Clamp(Mathf.RoundToInt((float)enemies / PerCamp), 3, 5);

        /// <summary>All round the city, the last and farthest in the south-west.</summary>
        protected override IEnumerable<Vector2> Places(int bands)
        {
            IReadOnlyList<Vector2[]> roads = RomanCityLayout.Roads;
            Vector2[] camps = { roads[0][4], roads[4][4], new Vector2(590f, 60f), roads[3][3] };
            return camps.Take(bands - 1).Append(roads[2][4]);
        }

        protected override bool Camps => true;

        /// <summary>The arena lies behind him: they stand on the plaza to both sides of the street by turns, and look at it. The mouth of the street stays clear.</summary>
        protected override (Vector3 front, Vector3 facing)? DrawnUpAt(int number)
        {
            float side = number % 2 == 0 ? 1f : -1f, street = RomanCityLayout.MainStreets[Street].Theta;
            float theta = RomanCityLayout.Step(street, side * (FirstBeside + number / 2 * NextBeside), DrawnUpD);
            return (Country.On(new Vector2(L.Point(theta, DrawnUpD).x, L.Point(theta, DrawnUpD).z)), L.Tangent(theta) * -side);
        }

        /// <summary>From one camp to the next is a long way.</summary>
        protected override float WithoutHim => 900f;

        protected override IEnumerator Prepare()
        {
            yield return base.Prepare();
            Stock stock = Stock.Found;
            int[] looks = Bouts.MenOf(Country.Town).Select(stock.Soldiers.Find).ToArray();
            _crowd = gameObject.AddComponent<Onlookers>();
            float aside = RomanCityLayout.MainStreets[Street].Width * 0.5f - FromTheHouses;
            _crowd.Line(Ground, Country.On(InTheStreet(RomanCityLayout.PlazaD + 2f)), Country.On(InTheStreet(RomanCityLayout.OuterD)), aside, Apiece, stock.Soldiers, looks, stock.Materials.Shadow);
        }

        protected override void Begin()
        {
            RideInColumn(true); // before they are told to follow
            base.Begin();
            SiegeSounds.Play(SoundId.Horn, PlaceOf(Player) + Vector3.up * 3f, 1f, CueTuning.HornOfOurs, matters: true);
            Tell("帶他們從大街出東北門　　1 跟我走　2 守準心指的地方　3 進攻　4 楔形陣　Tab 分開指揮騎兵和弓手", 18f);
        }

        // ------------------------------------------------------------------ while it goes on

        protected override void Look()
        {
            Vector3 at = PlaceOf(Player);
            RomanCityLayout.Locate(at.x, at.z, out _, out float far);
            bool near = far < RomanCityLayout.WallD + Clear;
            if (!Player.IsDead && (_inTown ? !near && AreAllOut() : near))
            {
                RideInColumn(!_inTown);
            }

            if (_inTown && far < RomanCityLayout.WallD && far > RomanCityLayout.PlazaD - 10f && Time.time > _nextCheer)
            {
                _nextCheer = Time.time + CheersEvery;
                _crowd.Shout(1f);
            }

            base.Look();
        }

        /// <summary>Nobody who follows him is still in the street or the gate.</summary>
        private bool AreAllOut() => Troop.All(squad =>
        {
            RomanCityLayout.Locate(squad.Centre.x, squad.Centre.z, out _, out float far);
            return squad.Standing == 0 || squad.Order != SquadOrder.Follow || far > RomanCityLayout.WallD + squad.DepthIn(2);
        });

        /// <summary>Through the street and the gate two by two; outside they spread, and the heavy ones close up in a wedge.</summary>
        private void RideInColumn(bool column)
        {
            _inTown = column;
            Orders.InColumn = column;
            foreach (Squad squad in Heavy)
            {
                squad.Formed = column ? Forming.Loose : Forming.Close;
            }
        }

        protected override void AllDown()
        {
            if (Player.IsDead)
            {
                End(true, "日耳曼人被趕走了", $"你倒下了，但你的人把他們打完了，{MatesStanding} 騎回到羅馬");
            }
            else if (Apart(PlaceOf(Player), Home) < IsHome)
            {
                _crowd.Shout(1f);
                End(true, "凱旋", $"{Bands} 個營地都清掉了，{MatesStanding + 1} 騎回到羅馬，全城的人都在喊你的名字");
            }
            else if (!_goesHome)
            {
                _goesHome = true;
                Orders.Give(PlayerOrders.Command.Follow);
                Tell("都打完了。帶他們回東北門，讓大家看看你們", 10f);
            }
        }

        protected override string Says(List<Vector3> goals)
        {
            if (!_goesHome)
            {
                return base.Says(goals);
            }

            goals.Add(Home);
            return $"回城裡去　　同伴 {MatesStanding} / {Mates.Count}";
        }
    }
}
