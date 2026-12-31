using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>A place somebody is told to hold: he fights who comes near it, and goes back there afterwards.</summary>
    public sealed class Station
    {
        public Vector3 Place;
        public Vector3 Facing = Vector3.forward;
        /// <summary>He goes for nobody who is further from the place than this (m).</summary>
        public float Leash = 16f;
        /// <summary>If set, he goes only for those whose place answers to this, however near or far, but still defends himself.</summary>
        public System.Func<Vector3, bool> Only;
        /// <summary>For an archer: the tower whose deck it is; null: on the ground.</summary>
        public Ladder Tower;
        /// <summary>For an archer: he shoots from this very spot, on a wall or behind the ranks, and does not walk about.</summary>
        public bool Rooted;
        /// <summary>It is his place in what his whole squad has been told to do: he still does as it is told.</summary>
        public bool WithHisSquad;
        /// <summary>He is on his way through and does not stop there: he rides as fast as he can, and waits for nobody in front of him.</summary>
        public bool Races;
        /// <summary>What he works at there with others, if anything; the place then goes along with it, this fast (m/s).</summary>
        public Handhold Work;
        public Vector3 Velocity;
    }

    /// <summary>
    /// The duelist with a post of his own (<see cref="Station"/>) instead of a place in the ranks. Told to go
    /// far away with no leash at all he runs, and strikes only at who stands in his way.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>He defends himself against anybody this near, wherever he is (m).</summary>
        private const float OwnSkin = 3f;

        /// <summary>His post; null: he goes with his squad.</summary>
        public Station Station { get; private set; }

        /// <summary>Sends him to this post. He has to be in a squad.</summary>
        public void Hold(Station station)
        {
            Station = station;
            if (station?.Work == null)
            {
                _self.LetGoOfWork();
            }

            Engage(null);
            _nextSearch = 0f;
            _way.Clear();
            _nextStraight = 0f;
            _askedTheWay = false; // whom he asked may be gone
            if (_post != null && (station == null || _post != station.Tower))
            {
                LeavePost(0f);
            }

            if (station != null && station.Tower != null)
            {
                _comesDown = false;
                _nextTower = 0f;
                if (Ladder.Under(transform.position) == station.Tower)
                {
                    _post = station.Tower; // he is up there already
                    _post.TakePost(_self, ordered: true);
                }
            }
        }

        /// <summary>He stands where he was told to.</summary>
        public bool AtStation
        {
            get
            {
                if (Station == null || _self.OnLadder != null)
                {
                    return false;
                }

                Ladder deck = Ladder.Under(transform.position);
                float near = Mine != null ? 5f : 1f;
                return Station.Tower != null ? deck == Station.Tower : deck == null && Flat(Station.Place - transform.position).sqrMagnitude < near * near;
            }
        }

        /// <summary>This deck is his post: he stays when there is nobody to shoot at, and does not give it up.</summary>
        private bool IsPostedOn(Ladder deck) => Station != null && Station.Tower == deck;

        /// <summary>The tower he was told to go to, unless an enemy has it.</summary>
        private Ladder HisTower()
        {
            Ladder tower = Station.Tower;
            return tower != null && tower.EnemyOf(_self) == null && EnemyOn(tower) == null ? tower : null;
        }

        private bool BeyondHisPost(MeleeCombatant one)
        {
            Vector3 at = one.transform.position;
            if (Station == null && _errand != null)
            {
                return IsNoAffairOfHisErrand(at);
            }

            if (Station == null)
            {
                // Under orders, or on guard behind a gate. An archer shoots as far as he can see: he does not go after them.
                return Squad != null && !_self.HasBow && Squad.IsOutOfBounds(at) && (at - transform.position).sqrMagnitude > OwnSkin * OwnSkin;
            }

            bool beyond = Station.Only != null ? !Station.Only(at) : Flat(at - Station.Place).sqrMagnitude > Station.Leash * Station.Leash;
            return beyond && (at - transform.position).sqrMagnitude > OwnSkin * OwnSkin;
        }
    }
}
