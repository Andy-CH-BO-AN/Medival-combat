using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The soldier's scabbard, and how he draws from it and puts away (<see cref="MeleeCombatant.InHand"/>): the
    /// hand goes across to the grip, the blade comes out the way it hangs, and its point comes up before him. The
    /// people in the streets of Rome have the same movement recorded (scripts/gen-street-folk.py), so that one of
    /// them can go on as a soldier in the middle of it.
    /// </summary>
    public sealed partial class SoldierBody
    {
        /// <summary>The grip in the scabbard, from his hips, standing: right, up, forward (m); and the way the blade hangs.</summary>
        private static readonly Vector3 HangsAt = new Vector3(-0.185f, 0.045f, 0.085f), HangsAlong = new Vector3(-0.10f, -0.86f, -0.50f);
        /// <summary>Drawn out, the hand goes this much another way than straight along the scabbard (m).</summary>
        private static readonly Vector3 PullsAside = new Vector3(0.10f, -0.12f, 0.10f);
        /// <summary>The hand is drawn out no farther than this (m): the arm ends there, and the point is as good as out.</summary>
        private const float LongestPull = 0.62f;
        /// <summary>On its way up the point goes round in front of him, this way.</summary>
        private static readonly Vector3 PassesAlong = new Vector3(-0.35f, 0.12f, 0.93f);

        private Transform _scabbard;
        private Quaternion _hipsAtRest = Quaternion.identity; // seen from him, standing
        private bool _handAway; // his right hand was not on the weapon when last posed

        /// <summary>On his hip from now on, or gone with the weapon it belongs to.</summary>
        private void WearScabbard()
        {
            GameObject prefab = _combatant != null && _combatant.Weapon != null && !firstPerson ? _combatant.Weapon.ScabbardPrefab : null;
            if (_scabbard != null)
            {
                if (prefab != null && _scabbard.name == prefab.name)
                {
                    return;
                }

                Destroy(_scabbard.gameObject);
                _scabbard = null;
            }

            if (prefab != null && _bound)
            {
                Quaternion hips = _hips.rotation * Quaternion.Inverse(_hipsAtRest); // which way they look
                _scabbard = Instantiate(prefab, _hips.position + hips * (HangsAt * transform.lossyScale.y), hips * Edged(HangsAlong), transform).transform;
                _scabbard.name = prefab.name;
                _scabbard.SetParent(_hips, true);
            }

            if (_combatant != null)
            {
                _combatant.Scabbard = _scabbard;
            }
        }

        /// <summary>A blade that points there, its edge where the knuckles of a hand are that holds it so.</summary>
        private static Quaternion Edged(Vector3 along) => Quaternion.LookRotation(along, Vector3.Cross(Vector3.right, along));

        /// <summary>
        /// Puts the weapon where it is on its way between the scabbard and his guard, in which his fighter has
        /// just placed it. Returns how firmly his right hand is on it: 0, not at all.
        /// </summary>
        private float FromScabbard(Transform rig)
        {
            float t = _combatant.InHand;
            if (t >= 1f || _scabbard == null)
            {
                return t >= 1f ? 1f : 0f;
            }

            _scabbard.GetPositionAndRotation(out Vector3 mouth, out Quaternion hangs);
            float outOf = SwingMath.SmoothStep01((t - MeleeCombatant.LeavesAt) / (MeleeCombatant.OutAt - MeleeCombatant.LeavesAt));
            float up = SwingMath.SmoothStep01((t - MeleeCombatant.OutAt) / (1f - MeleeCombatant.OutAt));
            float tall = transform.lossyScale.y;
            Vector3 aside = _hips.rotation * Quaternion.Inverse(_hipsAtRest) * PullsAside;
            Vector3 pulled = mouth + (hangs * Vector3.back * (Mathf.Min(_combatant.Weapon.BladeEnd, LongestPull) * outOf) + aside * (outOf * outOf)) * tall;
            // Straight from the one to the other the edge would pass before his throat.
            Vector3 before = Vector3.Lerp(pulled, rig.position, 0.5f) + transform.forward * (0.10f * tall);
            Quaternion passes = transform.rotation * Edged(PassesAlong);
            rig.SetPositionAndRotation(
                Vector3.Lerp(Vector3.Lerp(pulled, before, up), Vector3.Lerp(before, rig.position, up), up),
                Quaternion.Slerp(Quaternion.Slerp(hangs, passes, up), Quaternion.Slerp(passes, rig.rotation, up), up));
            return SwingMath.SmoothStep01(t / MeleeCombatant.LeavesAt);
        }
    }
}
