using System.Collections.Generic;
using MedievalCombat.AI;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The limbs of a standing man are eleven bodies that the physics moves along with him at every step, whether
    /// anything comes near him or not. In a crowd whoever nobody gets at has them put away. It is never guessed when
    /// he needs them again: whatever is about to meet a body, a blade, a foot, an arrow, a horse or a look along a
    /// bow, first gives everybody on its way his limbs back (<see cref="RouseAlong"/>), as he stands that moment.
    /// </summary>
    public sealed partial class Mannequin
    {
        /// <summary>From where he stands his limbs reach so far to every side, also in the saddle, and so far up (m).</summary>
        private const float LimbsReach = 1.4f, LimbsRise = 3.4f, LimbsSink = 0.6f;
        /// <summary>A long way is looked along in pieces of so much (m).</summary>
        private const float Piece = 8f;

        private static readonly List<MeleeCombatant> Close = new List<MeleeCombatant>();

        /// <summary>His limbs are out of the physics: until he is roused nothing meets them.</summary>
        public bool AreLimbsAway { get; private set; }
        /// <summary>How many have them put away just now.</summary>
        public static int Away { get; private set; }
        /// <summary>When something last came so near that it might have met them (s).</summary>
        public float NeededAt { get; private set; } = float.NegativeInfinity;

        private static readonly Pose[] Now = new Pose[11];
        private int _hung; // what hangs on the bones when nothing sticks in them

        /// <summary>Everything that hangs on the bones themselves: an arrow that sticks in one, a quiver, a weapon in dead hands.</summary>
        private int Hanging()
        {
            int count = 0;
            foreach (Rigidbody bone in _bones)
            {
                count += bone.transform.childCount;
            }

            return count;
        }

        /// <summary>Takes his limbs out of the physics while he stands. Not when something is seen on them that would be gone with them.</summary>
        /// <returns>They are away.</returns>
        public bool PutLimbsAway()
        {
            ResolveCombatant();
            if (!AreLimbsAway && _bones != null && _combatant != null && IsLed && !IsLimp && !IsGettingUp && isActiveAndEnabled && Hanging() == _hung)
            {
                _combatant.Limbs = this;
                pelvis.gameObject.SetActive(false); // they go on with the drawn body all the same, only the physics does not hear of it
                AreLimbsAway = true;
                Away++;
            }

            return AreLimbsAway;
        }

        /// <summary>Something is about to meet him, or he falls: he has his limbs, where they are drawn.</summary>
        public void Rouse()
        {
            NeededAt = Time.time;
            if (!AreLimbsAway)
            {
                return;
            }

            AreLimbsAway = false;
            Away--;
            for (int i = 0; i < _bones.Length; i++)
            {
                // A joint takes the pose it comes back in for the straight one, and bends from there.
                Transform bone = _bones[i].transform;
                Now[i] = new Pose(bone.localPosition, bone.localRotation);
                bone.SetLocalPositionAndRotation(_stand[i].position, _stand[i].rotation);
            }

            pelvis.gameObject.SetActive(true);
            for (int i = 0; i < _bones.Length; i++)
            {
                _bones[i].transform.SetLocalPositionAndRotation(Now[i].position, Now[i].rotation);
            }

            PlaceInPhysics();
        }

        /// <summary>The physics has the bones where they are drawn, and not where the last step had them. Only his: to tell it about everybody takes as long as moving them all.</summary>
        private void PlaceInPhysics()
        {
            foreach (Rigidbody bone in _bones)
            {
                (bone.position, bone.rotation) = (bone.transform.position, bone.transform.rotation);
            }
        }

        /// <summary>Before something goes along here that may meet a body: everybody it could meet has his limbs.</summary>
        /// <param name="within">So far beside the line it still reaches (m).</param>
        /// <param name="by">Whose blow or shot it is: it does nothing to him and his friends. Null: anybody's.</param>
        internal static void RouseAlong(Vector3 from, Vector3 to, float within, MeleeCombatant by = null)
        {
            if (Away == 0)
            {
                return;
            }

            Vector3 way = to - from, flat = new Vector3(way.x, 0f, way.z);
            float far = flat.magnitude, near = within + LimbsReach;
            int pieces = Mathf.Max(1, Mathf.CeilToInt(far / Piece));
            for (int i = 0; i < pieces; i++)
            {
                Vector3 start = from + way * (i / (float)pieces), end = from + way * ((i + 1) / (float)pieces);
                float lowest = Mathf.Min(start.y, end.y) - within - LimbsRise, highest = Mathf.Max(start.y, end.y) + within + LimbsSink;
                Crowd.Near((start + end) * 0.5f, far / pieces * 0.5f + near, Close);
                foreach (MeleeCombatant one in Close)
                {
                    Vector3 at = one.transform.position;
                    if (at.y < lowest || at.y > highest || one.Limbs == null || one == by || (by != null && Sides.AreFriends(by, one)))
                    {
                        continue;
                    }

                    Vector3 off = at - start, piece = end - start;
                    (off.y, piece.y) = (0f, 0f);
                    float along = piece.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(off, piece) / piece.sqrMagnitude) : 0f;
                    if ((off - piece * along).sqrMagnitude < near * near)
                    {
                        one.Limbs.Rouse();
                    }
                }
            }
        }

        private void OnDestroy()
        {
            Away -= AreLimbsAway ? 1 : 0;
            AreLimbsAway = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void NobodysAreAway() => Away = 0;
    }
}
