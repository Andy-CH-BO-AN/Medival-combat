using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// The dead of a battle. Once one has come to rest everything on him but his looks is switched off,
    /// and of very many the first to fall are taken away.
    /// </summary>
    public sealed class Fallen : MonoBehaviour
    {
        /// <summary>Bodies, of men and of mounts, that stay to be seen.</summary>
        private const int Most = 80;
        /// <summary>He lies still after this long (s).</summary>
        private const float RestAfter = 5f;

        private readonly Queue<(GameObject body, float at)> _falling = new Queue<(GameObject, float)>();
        private readonly Queue<GameObject> _resting = new Queue<GameObject>();
        private readonly HashSet<Mount> _mounts = new HashSet<Mount>();
        private float _nextLook;

        /// <summary>Horses are somebody else's affair, who will want them back on their feet.</summary>
        public bool MenOnly { get; set; }
        /// <summary>Bodies lying about, still or not yet.</summary>
        public int Count => _falling.Count + _resting.Count;

        public void Add(MeleeCombatant man) => _falling.Enqueue((man.gameObject, Time.time));

        /// <summary>All of them are taken away.</summary>
        public void Clear()
        {
            foreach ((GameObject body, float _) in _falling)
            {
                Destroy(body);
            }

            foreach (GameObject body in _resting)
            {
                Destroy(body);
            }

            _falling.Clear();
            _resting.Clear();
        }

        private void Update()
        {
            if (!MenOnly && Time.time >= _nextLook)
            {
                _nextLook = Time.time + 1f;
                foreach (Mount mount in Mount.All)
                {
                    if (mount.IsDead && _mounts.Add(mount))
                    {
                        _falling.Enqueue((mount.gameObject, Time.time));
                    }
                }
            }

            // One a frame: switching a whole man off takes a moment.
            if (_falling.Count > 0 && Time.time >= _falling.Peek().at + RestAfter)
            {
                GameObject body = _falling.Dequeue().body;
                if (body != null)
                {
                    LayToRest(body);
                    _resting.Enqueue(body);
                }
            }

            if (Count > Most && _resting.Count > 0)
            {
                Destroy(_resting.Dequeue());
            }
        }

        private static void LayToRest(GameObject body)
        {
            foreach (MonoBehaviour part in body.GetComponentsInChildren<MonoBehaviour>())
            {
                part.enabled = false;
            }

            foreach (Animator animator in body.GetComponentsInChildren<Animator>())
            {
                animator.enabled = false;
            }

            foreach (Rigidbody bone in body.GetComponentsInChildren<Rigidbody>())
            {
                bone.isKinematic = true;
            }

            foreach (Collider part in body.GetComponentsInChildren<Collider>())
            {
                part.enabled = false;
            }
        }
    }
}
