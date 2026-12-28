using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// Dresses fighters in the bodies of those who stroll about the Roman city on any other day
    /// (<see cref="RomanFighter.Pattern"/>): its citizens and its gladiators.
    /// </summary>
    public sealed class Citizens : MonoBehaviour
    {
        private readonly Dictionary<Look, GameObject> _patterns = new Dictionary<Look, GameObject>();
        private Material[] _skins, _dyes;
        private Transform _asleep;
        private Levy _levy;

        /// <summary>Where what they are made of is not there, nobody of them comes.</summary>
        public Citizens Take(Levy levy, Colosseum colosseum)
        {
            _levy = levy;
            if (RomanCitizens.Found == null || !colosseum.TryDress(out _skins, out _dyes))
            {
                return this;
            }

            _asleep = new GameObject("Patterns") { hideFlags = HideFlags.DontSave }.transform;
            _asleep.gameObject.SetActive(false);
            _asleep.SetParent(transform, false);
            return this;
        }

        private void OnDestroy()
        {
            foreach (Material[] materials in new[] { _skins, _dyes })
            {
                foreach (Material material in materials ?? System.Array.Empty<Material>())
                {
                    Destroy(material);
                }
            }
        }

        /// <returns>Null when this body cannot be made.</returns>
        public DuelistBrain Stand(Look look, string weapon, string shield, Squad squad, Vector3 place, Vector3 facing, Transform under)
        {
            if (_asleep == null)
            {
                return null;
            }

            if (!_patterns.TryGetValue(look, out GameObject pattern))
            {
                _patterns[look] = pattern = RomanFighter.Pattern(look, RomanCitizens.Found, _asleep);
            }

            if (pattern == null)
            {
                return null;
            }

            MeleeCombatant one = FighterPick.Dress(_levy.Plan.FighterPrefab, new[] { pattern }, 0, "Citizen " + look, under, place + Vector3.up * 0.05f, Quaternion.LookRotation(facing));
            _levy.Plan.Weapons.Arm(one, Mathf.Max(0, _levy.Plan.Weapons.Find(weapon)), _levy.Plan.Weapons.FindShield(shield));
            var body = one.GetComponent<SoldierBody>();
            body.Model.transform.localScale *= 0.95f + 0.09f * (float)_levy.Random.NextDouble();
            Material skin = _skins[_levy.Random.Next(_skins.Length)], dye = _dyes[_levy.Random.Next(_dyes.Length)];
            foreach (SkinnedMeshRenderer part in body.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                part.sharedMaterial = part.name == "Skin" ? skin : dye;
            }

            return _levy.Enlist(one, squad);
        }
    }
}
