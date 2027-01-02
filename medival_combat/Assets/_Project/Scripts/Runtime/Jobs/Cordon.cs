using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;
using Display = MedievalCombat.Lobby.Display;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Keeps a <see cref="RaceLane"/> clear: whoever stands on it, or would walk across it, goes and watches from behind the
    /// soldiers who line it. These are the guards of the place over again, each a model in the pose of one of them with
    /// nothing on it that thinks, moves its bones or can be bumped into, so that neither the race nor the frame is held up by them;
    /// in Rome they are some more of the people in the streets. It is all undone when the place is left.
    /// </summary>
    public sealed class Cordon : MonoBehaviour
    {
        /// <summary>So many of the guards are copied, by turns; and so many copies are made in one frame.</summary>
        private const int Kinds = 6, AtOnce = 6;
        /// <summary>A guard is looked at for so many frames before he is copied: by then he stands as he should.</summary>
        private const int Settles = 4;
        /// <summary>They breathe this near to the player, and throw a shadow to here, or a little further once they do (m).</summary>
        private const float Breathes = 24f, ShadowsTo = 32f, ShadowsStay = 4f;
        /// <summary>The smallest part of the screen's height at which one is still drawn.</summary>
        private const float Smallest = 0.018f;
        /// <summary>They step back from the player when he is this near, on foot and in the saddle (m), this fast (m/s).</summary>
        private const float RoomOnFoot = 0.9f, RoomRiding = 1.5f, StepsBack = 5f;
        /// <summary>Nobody goes further than this to watch; whoever finds no place is sent home (m).</summary>
        private const float GoesTo = 60f;

        /// <summary>Whoever stands this near to the closed ground stands in the way (m): on it, or where a soldier is to stand.</summary>
        private const float Breadth = 1.5f;
        /// <summary>Two who watch do not stand nearer to each other than this (m).</summary>
        private const float Elbows = 0.8f;

        private static readonly Chore[] Watching = { Chore.Wait, Chore.Listen, Chore.None, Chore.Talk };

        private sealed class Man
        {
            public Transform Body, Spine;
            public Quaternion Upright;
            public Vector3 Home, Facing;
            public Renderer[] Parts;
            public UnityEngine.Rendering.ShadowCastingMode[] Shadows;
            public bool Shades = true;
            public float Phase;
        }

        private readonly List<Man> _men = new List<Man>();
        private RaceLane _lane;
        private MeleeCombatant _player;

        /// <summary>How many soldiers line the road.</summary>
        public int Count { get; private set; }

        /// <summary>Takes a moment: everybody off the road, and then the soldiers beside it.</summary>
        public IEnumerator Draw(RaceLane lane, NavGround ground, MeleeCombatant player)
        {
            (_lane, _player) = (lane, player);
            TownVillagerBrain[] people = FindObjectsByType<TownVillagerBrain>();
            // There is only one knight. And always the same ones, in whatever order they are found.
            List<MeleeCombatant> models = people.Where(one => one.IsArmed && one.Errand == null && !one.name.Contains(TownBook.Knight.Look)).OrderBy(one => one.name, StringComparer.Ordinal).Select(one => one.GetComponent<MeleeCombatant>())
                .Where(one => !one.IsDead && !one.HasBow && one.Ride == null && one.TryGetComponent(out SoldierBody body) && body.Animator != null).Take(Kinds).ToList();
            MakeWay(people, ground);
            foreach (TownVillagerBrain one in people)
            {
                one.KeepsPlace = true; // or they run out across the road after the first straggler who strikes one of them
            }

            var city = FindAnyObjectByType<Colosseum>();
            if (city != null && city.Folk != null)
            {
                LineRome(city.Folk);
            }
            else if (lane.Line.Count > 0 && models.Count > 0)
            {
                yield return LineWith(models);
            }

            if (Count < lane.Line.Count)
            {
                Debug.LogWarning($"[Cordon] only {Count} of {lane.Line.Count} soldiers line the road");
            }
        }

        // ------------------------------------------------------------------ everybody else

        private void MakeWay(TownVillagerBrain[] people, NavGround ground)
        {
            ILookup<bool, TownVillagerBrain> inTheWay = people.ToLookup(IsInTheWay);
            List<Vector3> others = inTheWay[false].Select(one => one.transform.position).ToList();
            List<RaceLane.Spot> free = _lane.Watchers.Where(spot => others.All(other => (other - spot.At).sqrMagnitude > Elbows * Elbows)).ToList();
            int number = 0;
            foreach (TownVillagerBrain one in inTheWay[true])
            {
                var man = one.GetComponent<MeleeCombatant>();
                if (man.Ride != null || !TryTake(free, one.transform.position, ground, out Vector3 at, out Vector3 facing))
                {
                    FighterPick.Remove(man);
                    continue;
                }

                Quaternion turn = Quaternion.LookRotation(facing);
                one.Errand = null; // no more walking up and down
                one.SetHome(at, turn);
                one.GetComponent<FirstPersonMotor>().Teleport(at + Vector3.up * 0.03f, turn.eulerAngles.y);
                if (one.TryGetComponent(out RestingArms arms))
                {
                    arms.Do(Watching[number % Watching.Length], number * 1.7f);
                }

                number++;
            }
        }

        /// <summary>He stands on the road, or comes across it on his round. Not whoever is posted up on a gate.</summary>
        private bool IsInTheWay(TownVillagerBrain one)
        {
            if (one.HoldsPost)
            {
                return false;
            }

            if (_lane.IsClosed(one.transform.position, Breadth))
            {
                return true;
            }

            if (one.TryGetComponent(out TownPatrol patrol) && patrol.IsPatrolling)
            {
                return Crosses(patrol.Waypoints, patrol.IsLoop);
            }

            return one.TryGetComponent(out Villager villager) && villager.Walks && Crosses(villager.Way.Select(p => new Vector3(p.x, 0f, p.y)).ToList(), false);
        }

        private bool Crosses(IReadOnlyList<Vector3> round, bool closed)
        {
            const float step = 1f, beside = 1.2f; // they keep to one side of their road
            for (int i = 0; i < (closed ? round.Count : round.Count - 1); i++)
            {
                Vector3 from = round[i], to = round[(i + 1) % round.Count];
                int pieces = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / step));
                for (int k = 0; k <= pieces; k++)
                {
                    Vector3 at = Vector3.Lerp(from, to, (float)k / pieces);
                    if (_lane.IsCrossed(at, beside))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>The nearest place behind the soldiers that is still free.</summary>
        private static bool TryTake(List<RaceLane.Spot> free, Vector3 from, NavGround ground, out Vector3 at, out Vector3 facing)
        {
            foreach (RaceLane.Spot spot in free.OrderBy(one => (one.At - from).sqrMagnitude).TakeWhile(one => (one.At - from).sqrMagnitude < GoesTo * GoesTo).ToList())
            {
                free.Remove(spot);
                if (ground.TryPlace(spot.At, false, out at, 2f))
                {
                    facing = spot.Facing;
                    return true;
                }
            }

            (at, facing) = (from, Vector3.forward);
            return false;
        }

        // ------------------------------------------------------------------ the soldiers

        /// <summary>The guards of the city are recorded already, with their spears: a few more of them cost next to nothing.</summary>
        private void LineRome(RomanStreetFolk folk)
        {
            folk.MakeWay(at => _lane.IsClosed(at, Breadth));
            var random = new System.Random(23);
            foreach (RaceLane.Spot spot in _lane.Line)
            {
                folk.Stand(new RomanStreetFolk.Post
                {
                    Act = RomanStreetFolk.Act.Guard, Look = RomanStreetFolk.Look.Guard, At = OnTheGround(spot.At), Yaw = Mathf.Atan2(spot.Facing.x, spot.Facing.z) * Mathf.Rad2Deg, GivesWay = true,
                }, random);
                Count++;
            }
        }

        private IEnumerator LineWith(List<MeleeCombatant> guards)
        {
            var culled = new List<(Animator animator, AnimatorCullingMode mode)>();
            foreach (MeleeCombatant guard in guards)
            {
                Animator animator = guard.GetComponent<SoldierBody>().Animator;
                culled.Add((animator, animator.cullingMode));
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // or he whom nobody sees has not taken up his pose
            }

            for (int i = 0; i < Settles; i++)
            {
                yield return null;
            }

            List<(GameObject figure, int spine)> figures = guards.Where(guard => guard != null && !guard.IsDead).Select(Copy).ToList();
            foreach ((Animator animator, AnimatorCullingMode mode) in culled.Where(one => one.animator != null)) // he may have been sent home
            {
                animator.cullingMode = mode;
            }

            if (figures.Count == 0)
            {
                yield break;
            }

            for (int i = 0; i < _lane.Line.Count; i++)
            {
                (GameObject figure, int spine) = figures[i % figures.Count];
                Place(i < figures.Count ? figure : Instantiate(figure, transform), spine, _lane.Line[i], i);
                if (i % AtOnce == AtOnce - 1)
                {
                    yield return null;
                }
            }

            figures.Skip(_lane.Line.Count).ToList().ForEach(left => Destroy(left.figure));
        }

        /// <summary>What is to be seen of this guard, as he stands there this moment, with what he holds in the hands that hold it. Switched off.</summary>
        private (GameObject figure, int spine) Copy(MeleeCombatant guard)
        {
            var body = guard.GetComponent<SoldierBody>();
            Transform model = body.Model.transform;
            var figure = new GameObject("Soldier by the road");
            figure.SetActive(false);
            figure.transform.SetParent(transform, false);
            figure.transform.SetPositionAndRotation(guard.transform.position, guard.transform.rotation);
            Transform copy = Display.Copy(body.Model, figure.transform, still: true).transform;
            copy.SetLocalPositionAndRotation(model.localPosition, model.localRotation);

            // The same tree, so the same bones in the same order.
            Transform[] theirs = model.GetComponentsInChildren<Transform>(true), ours = copy.GetComponentsInChildren<Transform>(true);
            int Find(HumanBodyBones bone) => Array.IndexOf(theirs, body.Bone(bone));
            void Hold(GameObject held, HumanBodyBones hand)
            {
                int at = Find(hand);
                if (held == null || !held.activeInHierarchy || at < 0)
                {
                    return;
                }

                Transform thing = Display.Copy(held, figure.transform).transform;
                thing.SetPositionAndRotation(held.transform.position, held.transform.rotation);
                thing.localScale = held.transform.lossyScale;
                thing.SetParent(ours[at], true);
            }

            int spine = Find(HumanBodyBones.Spine); // before anything hangs on the hands
            Hold(guard.WeaponModel, HumanBodyBones.RightHand);
            Hold(guard.ShieldModel, HumanBodyBones.LeftHand);
            return (figure, spine);
        }

        private void Place(GameObject figure, int spine, RaceLane.Spot spot, int number)
        {
            Vector3 at = OnTheGround(spot.At);
            figure.transform.SetPositionAndRotation(at, Quaternion.LookRotation(spot.Facing) * Quaternion.Euler(0f, 5f * Mathf.Sin(number * 7.1f), 0f));
            figure.SetActive(true);
            Renderer[] parts = figure.GetComponentsInChildren<Renderer>();
            LODGroup levels = figure.TryGetComponent(out LODGroup own) ? own : figure.AddComponent<LODGroup>();
            levels.SetLODs(new[] { new LOD(Smallest, parts) });
            levels.RecalculateBounds();
            Transform[] bones = figure.transform.GetChild(0).GetComponentsInChildren<Transform>(true);
            Transform back = spine >= 0 && spine < bones.Length ? bones[spine] : null;
            _men.Add(new Man
            {
                Body = figure.transform, Spine = back, Upright = back != null ? back.localRotation : Quaternion.identity, Home = at, Facing = spot.Facing,
                Parts = parts, Shadows = Array.ConvertAll(parts, part => part.shadowCastingMode), Phase = number * 1.3f,
            });
            Count++;
        }

        /// <summary>The road is known where it runs, and beside it the ground lies a little higher or lower.</summary>
        private static Vector3 OnTheGround(Vector3 at) =>
            Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && MeleeCombatant.IsEnvironment(hit.collider)
                ? hit.point
                : at;

        private void Update()
        {
            if (_men.Count == 0 || _player == null)
            {
                return;
            }

            bool rides = _player.Ride != null;
            Vector3 him = rides ? _player.Ride.transform.position : _player.transform.position;
            foreach (Man man in _men)
            {
                float far = (man.Home - him).sqrMagnitude, shades = ShadowsTo + (man.Shades ? ShadowsStay : 0f);
                if (man.Shades != far < shades * shades)
                {
                    man.Shades = !man.Shades;
                    for (int i = 0; i < man.Parts.Length; i++)
                    {
                        man.Parts[i].shadowCastingMode = man.Shades ? man.Shadows[i] : UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }

                if (far > Breathes * Breathes)
                {
                    continue;
                }

                if (man.Spine != null)
                {
                    float t = Time.time + man.Phase;
                    man.Spine.localRotation = man.Upright * Quaternion.Euler(0.9f * Mathf.Sin(t * 1.5f), 1.6f * Mathf.Sin(t * 0.37f), 0f);
                }

                Vector3 at = RaceLane.StepBack(man.Home, man.Facing, him, rides ? RoomRiding : RoomOnFoot);
                if (at != man.Body.position)
                {
                    man.Body.position = Vector3.MoveTowards(man.Body.position, at, StepsBack * Time.deltaTime);
                }
            }
        }
    }
}
