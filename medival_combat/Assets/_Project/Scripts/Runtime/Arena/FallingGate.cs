using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The gratings of one of the city's gates, one to each way through it. Its rope cut, all of it drops at once and
    /// kills whom of the enemy it falls on; later it can be lifted out of the way again.
    /// It is made of rows of bars, and of those that are still up in the slot nothing is seen.
    /// </summary>
    public sealed class FallingGate : MonoBehaviour
    {
        private const float Row = 0.34f, Bar = 0.085f, Spike = 0.16f, Apart = 0.27f, Fall = 0.75f, Lift = 5f;
        /// <summary>Who stands so near to the line it falls on is under it (m).</summary>
        private const float Under = 0.45f;

        private sealed class Grating
        {
            public Transform Root;
            public Colosseum.GateWay Way;
            public BoxCollider Solid;
            public readonly List<GameObject> Rows = new List<GameObject>();
        }

        private readonly List<Grating> _gratings = new List<Grating>();
        private float _cutAt = float.PositiveInfinity, _liftedAt = float.PositiveInfinity;
        private int _struckSide = Sides.None;
        private GameObject _by;

        /// <summary>The rope has been cut.</summary>
        public bool IsCut => !float.IsPositiveInfinity(_cutAt);
        /// <summary>It is down, and nobody gets through.</summary>
        public bool IsShut { get; private set; }
        public Vector3 Place { get; private set; }

        public static FallingGate Hang(int gate, Transform parent, Material wood, Material iron)
        {
            var hung = new GameObject("Falling Gate " + gate).AddComponent<FallingGate>();
            hung.transform.SetParent(parent, false);
            foreach (Colosseum.GateWay way in Colosseum.WaysOf(gate))
            {
                hung.Hang(way, wood, iron);
            }

            hung.Place = hung._gratings[hung._gratings.Count / 2].Way.Foot;
            hung.enabled = false;
            return hung;
        }

        private void Hang(Colosseum.GateWay way, Material wood, Material iron)
        {
            var grating = new Grating { Way = way, Root = new GameObject("Grating").transform };
            grating.Root.SetParent(transform, false);
            grating.Root.SetPositionAndRotation(way.Foot, Quaternion.LookRotation(way.Outward));
            Mesh bars = Bars(way.Wide).ToMesh("Grating_Bars"), studs = Studs(way.Wide).ToMesh("Grating_Studs"), spikes = Spikes(way.Wide).ToMesh("Grating_Spikes");
            for (int i = 0; i * Row < way.High; i++)
            {
                var row = new GameObject("Row");
                row.transform.SetParent(grating.Root, false);
                Show(row.transform, bars, wood);
                Show(row.transform, studs, iron);
                if (i == 0)
                {
                    Show(row.transform, spikes, iron);
                }

                row.SetActive(false);
                grating.Rows.Add(row);
            }

            grating.Solid = Props.Solid(grating.Root.gameObject, Vector3.up * (way.High * 0.5f), new Vector3(way.Wide, way.High, 0.2f), SurfaceKind.Wood);
            grating.Solid.enabled = false;
            grating.Solid.gameObject.AddComponent<SeeThrough>();
            _gratings.Add(grating);
        }

        private static void Show(Transform row, Mesh mesh, Material material)
        {
            var part = new GameObject(mesh.name);
            part.transform.SetParent(row, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static IEnumerable<float> Uprights(float wide)
        {
            int count = Mathf.RoundToInt(wide / Apart);
            for (int i = 0; i <= count; i++)
            {
                yield return Mathf.Lerp(-wide * 0.5f + 0.06f, wide * 0.5f - 0.06f, i / (float)count);
            }
        }

        private static MeshBuilder Bars(float wide)
        {
            var wood = new MeshBuilder { Vary = new System.Random(13), Tint = new Color(0.40f, 0.32f, 0.24f) };
            foreach (float x in Uprights(wide))
            {
                wood.Box(new Vector3(x, Spike + Row * 0.5f, 0f), new Vector3(Bar, Row, Bar));
            }

            wood.Box(new Vector3(0f, Spike + 0.12f, -0.05f), new Vector3(wide, Bar, 0.06f));
            return wood;
        }

        private static MeshBuilder Studs(float wide)
        {
            var iron = new MeshBuilder { Vary = new System.Random(26) };
            foreach (float x in Uprights(wide))
            {
                iron.Box(new Vector3(x, Spike + 0.12f, Bar * 0.5f + 0.008f), new Vector3(0.035f, 0.035f, 0.02f));
            }

            return iron;
        }

        private static MeshBuilder Spikes(float wide)
        {
            var iron = new MeshBuilder { Vary = new System.Random(39) };
            foreach (float x in Uprights(wide))
            {
                iron.Pyramid(new Vector3(x, Spike, 0f), Bar, Bar, Spike, Quaternion.Euler(180f, 0f, 0f));
            }

            return iron;
        }

        /// <summary>Its rope is cut, by him: whom it falls on counts as his.</summary>
        public void Cut(MeleeCombatant by)
        {
            if (!IsCut)
            {
                (_cutAt, _struckSide, _by) = (Time.time, by.Side, by.gameObject);
                enabled = true;
            }
        }

        /// <summary>Enough of them have got their hands under it: it goes up, and stays there.</summary>
        public void Raise()
        {
            if (IsShut && float.IsPositiveInfinity(_liftedAt))
            {
                _liftedAt = Time.time;
            }
        }

        private void Update()
        {
            if (!float.IsPositiveInfinity(_liftedAt))
            {
                // By jerks, as one heave comes after another.
                float t = (Time.time - _liftedAt) / Lift, heaves = t * 5f, heave = Mathf.Floor(heaves);
                float up = Mathf.Clamp01((heave + Mathf.SmoothStep(0f, 1f, (heaves - heave) * 1.6f)) / 5f);
                foreach (Grating grating in _gratings)
                {
                    Set(grating, up * (grating.Way.High - 1f));
                    grating.Solid.enabled &= up < 0.4f; // a man's height, and a rider bends low
                }

                if (IsShut && up >= 0.4f)
                {
                    IsShut = false;
                }

                enabled = t < 1f;
                return;
            }

            float falls = Mathf.Clamp01((Time.time - _cutAt) / Fall);
            foreach (Grating grating in _gratings)
            {
                Set(grating, (grating.Way.High - 1f) * (1f - falls * falls));
            }

            if (falls >= 1f && !IsShut)
            {
                IsShut = true;
                foreach (Grating grating in _gratings)
                {
                    Strike(grating);
                    grating.Solid.enabled = true;
                }
            }
        }

        private static void Set(Grating grating, float up)
        {
            for (int i = 0; i < grating.Rows.Count; i++)
            {
                float y = up + i * Row;
                grating.Rows[i].SetActive(y < grating.Way.High + 0.1f); // the rest is in the slot, inside the stone
                grating.Rows[i].transform.localPosition = Vector3.up * y;
            }
        }

        private void Strike(Grating grating)
        {
            foreach (MeleeCombatant one in new List<MeleeCombatant>(MeleeCombatant.All))
            {
                if (!one.IsDead && one.Side != _struckSide && IsUnder(grating, one.transform.position, Under))
                {
                    Kill(one.Health);
                }
            }

            foreach (Mount mount in new List<Mount>(Mount.All))
            {
                if (!mount.IsDead && mount.Rider != null && mount.Rider.TryGetComponent(out MeleeCombatant rider) && rider.Side != _struckSide && IsUnder(grating, mount.transform.position, Under * 2f)) // one that stands about may be his own
                {
                    Kill(mount.Health);
                }
            }
        }

        private static bool IsUnder(Grating grating, Vector3 at, float near)
        {
            Vector3 local = grating.Root.InverseTransformPoint(at);
            return Mathf.Abs(local.x) < grating.Way.Wide * 0.5f + 0.2f && Mathf.Abs(local.z) < near && Mathf.Abs(local.y) < 1f;
        }

        private void Kill(Health health) =>
            health.ApplyHit(new HitInfo(BodyZone.Head, 1000f, true, health.transform.position + Vector3.up * 1.6f, Vector3.down, 8f, _by, null));
    }
}
