using System.Collections;
using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// The man you are going to fight, standing where the duel will put him, with everything he
    /// takes into it. Only to be looked at: he has no wits yet, and nothing can hurt him. When he is
    /// drawn at random a black figure stands there instead.
    /// </summary>
    public sealed class Challenger : Spot
    {
        private Picks _picks;
        private GameObject _prefab;
        private GameObject _stranger;
        private FighterPick _shown;

        /// <summary>He as he stands there; null while nobody knows who comes.</summary>
        public MeleeCombatant Fighter { get; private set; }

        /// <param name="stranger">The black figure, under this object.</param>
        public void Configure(Picks picks, GameObject fighterPrefab, GameObject stranger)
        {
            _picks = picks;
            _prefab = fighterPrefab;
            _stranger = stranger;
            _picks.TheirsChanged += Show;
            Stand();
        }

        private bool IsRidden => _picks.Theirs.Mount > 0;

        public override Vector3 Point => transform.position + Vector3.up * (IsRidden && Fighter != null ? 1.9f : 1.3f);
        public override float Size => 0.5f;
        public override float Reach => 32f;
        public override float NameHeight => 0.95f;
        public override string Title => _picks.TheirName;

        public override string Trait
        {
            get
            {
                string gear = _picks.Gear(_picks.Theirs);
                return "你的對手，" + (IsRidden ? gear + "，騎" + _picks.Mounts.Name(_picks.Theirs.Mount) : gear);
            }
        }

        public override string TheirVerb => "換下一個";

        /// <summary>The next in the roster, and after the last one a random one.</summary>
        public override void UseTheirs()
        {
            FighterPick pick = _picks.Theirs;
            pick.Look = pick.Look + 1 < _picks.Soldiers.Count ? pick.Look + 1 : FighterPick.Random;
            _picks.SetTheirs(pick);
        }

        private void Show()
        {
            if (!_shown.Equals(_picks.Theirs))
            {
                Stand();
            }
        }

        private void Stand()
        {
            FighterPick.Remove(Fighter);
            _shown = _picks.Theirs;
            Fighter = _shown.Stand(_prefab, _picks.Soldiers, _picks.Weapons, transform, transform.position, transform.rotation, _picks.Mounts);
            _stranger.SetActive(Fighter == null);
            if (Fighter != null)
            {
                StartCoroutine(LetEverythingThrough(Fighter));
            }
        }

        /// <summary>After his first frame, when he holds what he was given, no blade or hoof finds anything on him.</summary>
        private static IEnumerator LetEverythingThrough(MeleeCombatant fighter)
        {
            yield return null;
            if (fighter == null)
            {
                yield break; // another one was picked at once
            }

            Mount mount = fighter.Ride;
            foreach (Component root in new Component[] { fighter, mount })
            {
                if (root == null)
                {
                    continue;
                }

                foreach (HitZone zone in root.GetComponentsInChildren<HitZone>(true))
                {
                    zone.GetComponent<Collider>().enabled = false;
                }

                foreach (ShieldFace face in root.GetComponentsInChildren<ShieldFace>(true))
                {
                    face.GetComponent<Collider>().enabled = false;
                }
            }
        }

        private void OnDestroy()
        {
            if (_picks != null)
            {
                _picks.TheirsChanged -= Show;
            }
        }
    }
}
