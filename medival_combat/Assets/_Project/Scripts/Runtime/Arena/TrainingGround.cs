using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;
using L = MedievalCombat.Arena.TrainingLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// What stands on the training ground, made the way the medieval town is made and of the same
    /// timber, stone, straw and cloth: the shooting rail, the milestone, the marks along the range, the
    /// timbers of the racks, the stable, the rope ring, and the camp of whoever trains here. Everything
    /// stands where <see cref="TrainingLayout"/> says.
    ///
    /// The targets are <see cref="TrainingDummy"/> prefabs; in play this puts straw men and butts over them.
    /// </summary>
    [ExecuteAlways]
    public sealed partial class TrainingGround : MedievalPlace
    {
        [Tooltip("Additive, for flames.")]
        [SerializeField] private Material fire;
        [Tooltip("The straw men beside the riding path are more of these.")]
        [SerializeField] private GameObject dummy;

        private readonly List<Light> _fires = new List<Light>();
        private readonly List<(Vector3 at, float radius)> _burning = new List<(Vector3, float)>();

        public override IReadOnlyList<Light> BrazierLights => _fires;
        public override float AmbientScale => 1f; // open sky all round, as on the rest of the field
        protected override float WalkRadius => 230f; // the field has its own wall, nearer than this
        protected override float TerrainHalfSize => GrasslandLayout.HalfSize;
        protected override int GroundCells => 160;
        protected override Vector3 DustSpan => new Vector3(56f, 4f, 40f);
        protected override float TerrainHeight(float x, float z) => L.Height(x, z);
        protected override float RoadGap(float x, float z) => 100f;

        protected override Color Cover(float x, float z, float y, out float grass)
        {
            grass = 0f; // the field grows its own (see Grassland)
            return Color.clear;
        }

        /// <summary>Under the stable's roof.</summary>
        public override bool Sheltered(Vector3 position)
        {
            Vector3 p = position - transform.position;
            return Mathf.Abs(p.x - StableX) < StableDeep && Mathf.Abs(p.z - L.MountStalls.z) < StableHalf && p.y < L.FlatHeight + StableWall + 1f;
        }

        public void Configure(PartMaterial[] partMaterials, PlantMaterials plants, Material smoke, Material flames, GameObject dummyPrefab)
        {
            Take(partMaterials, plants, smoke);
            fire = flames;
            dummy = dummyPrefab;
            Rebuild();
        }

        protected override void BuildPlace()
        {
            BuildRail();
            BuildMilestone();
            for (int metres = (int)L.TargetFirst; metres <= (int)L.TargetLast; metres += (int)L.TargetStep)
            {
                BuildMark(metres);
            }

            foreach (Transform rack in Racks())
            {
                BuildRack(rack);
            }

            BuildStable();
            BuildRing();
            BuildCamp();
            BuildFires();
        }

        protected override void BuildReflectionProbes(int arenaLayer)
        {
        }

        protected override void Forget()
        {
            _fires.Clear();
            _burning.Clear();
            Undress();
        }

        private static readonly Color RopeColor = new Color(0.6f, 0.5f, 0.34f);

        private static Vector3 On(float x, float z) => L.OnGround(x, z);

        /// <summary>Something solid, in the present space.</summary>
        private void Solid(MeshBuilder stuff, Vector3 min, Vector3 max) =>
            stuff.Box(_place.MultiplyPoint3x4((min + max) * 0.5f), max - min, _place.rotation);

        // ------------------------------------------------------------------ the range

        private void BuildRail()
        {
            BuildFenceRun(On(L.RailFromX, L.RailZ), On(L.RailToX, L.RailZ), 1.05f);
            foreach (float side in new[] { -1f, 1f })
            {
                Banner(On(side * (L.RailToX + 0.7f), L.RailZ), side < 0f ? Part.ClothRed : Part.ClothBlue);
            }

            foreach (float x in new[] { -5.6f, 1.7f, 7.4f })
            {
                Arrows(On(x, -0.62f));
            }

            foreach ((float x, float z, float yaw, int count) in new[] { (-9.4f, 17f, 8f, 2), (8.8f, 27f, -6f, 3), (-8.9f, 46f, 90f, 2) })
            {
                Bales(On(x, z), yaw, count);
            }
        }

        /// <summary>Where the range begins: a weathered stone with a ring cut into it.</summary>
        private void BuildMilestone()
        {
            At(On(L.Milestone.x, L.Milestone.z), Quaternion.Euler(0f, 4f, 0f));
            Fine(Part.StoneWall).Beam(Vector3.down * 0.25f, Vector3.up * 0.2f, 0.74f, 0.58f, Vector3.forward, Tone(0.95f), Next(0f, 5f), 0.95f);
            Fine(Part.StoneWall).Beam(Vector3.up * 0.18f, new Vector3(0.012f, 1.12f, 0f), 0.44f, 0.34f, Vector3.forward, Tone(1.08f), Next(0f, 5f), 0.9f);
            Fine(Part.Rock).Stone(new Vector3(0.012f, 1.12f, 0f), new Vector3(0.215f, 0.15f, 0.165f), Next(0f, 90f), Tone(1.05f), 8, 0.2f);
            const int cuts = 16;
            for (int i = 0; i < cuts; i++)
            {
                Vector3 Cut(int k) => new Vector3(Mathf.Cos(k * Mathf.PI * 2f / cuts) * 0.115f, 0.8f + Mathf.Sin(k * Mathf.PI * 2f / cuts) * 0.14f, -0.158f);
                Carve(Cut(i), Cut(i + 1), 0.032f);
            }

            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.3f + 0.4f;
                Fine(Part.Rock).Stone(new Vector3(Mathf.Cos(a) * 0.52f, 0.02f, Mathf.Sin(a) * 0.42f), new Vector3(Next(0.08f, 0.14f), Next(0.05f, 0.09f), Next(0.08f, 0.13f)), Next(0f, 90f), Tone(1f, 0.15f), 5);
            }

            Solid(_colStone, new Vector3(-0.37f, 0f, -0.29f), new Vector3(0.37f, 1.2f, 0.29f));
            AtTown();
        }

        /// <summary>Ten paces more: a stone with the number cut into it, and a pennon that shows from the rail which way the wind blows.</summary>
        private void BuildMark(int metres)
        {
            At(L.DistancePostAt(metres), Quaternion.Euler(0f, Next(-5f, 5f), 0f));
            Fine(Part.StoneWall).Beam(Vector3.down * 0.3f, new Vector3(Next(-0.02f, 0.02f), 0.78f, 0.03f), 0.6f, 0.2f, Vector3.forward, Tone(1.05f), Next(0f, 5f), 0.94f);
            Fine(Part.Rock).Stone(new Vector3(0f, 0.77f, 0.03f), new Vector3(0.285f, 0.1f, 0.1f), Next(0f, 90f), Tone(1.05f), 7, 0.25f);
            Numeral(metres, new Vector3(0f, 0.47f, -0.095f), 0.27f, 0.46f);
            Solid(_colStone, new Vector3(-0.3f, 0f, -0.1f), new Vector3(0.3f, 0.85f, 0.13f));

            bool great = metres % 50 == 0;
            float tall = great ? 4.1f : 3.1f;
            var foot = new Vector3(-0.55f, 0f, 0.12f);
            Fine(Part.Bark).Log(foot + Vector3.down * 0.3f, foot + Vector3.up * tall, 0.045f, 0.03f, 7, Tone(1.15f), Next(0f, 9f), 0.05f);
            float reach = great ? 1.5f : 1.05f, deep = great ? 0.62f : 0.42f, wave = Next(0f, 9f);
            Part cloth = great ? Part.ClothCream : metres / 10 % 2 == 0 ? Part.ClothOchre : Part.ClothRed;
            Vector3 top = foot + Vector3.up * (tall - 0.1f);
            Sheet(Fine(cloth), 12, 4, (u, v) => top + new Vector3(0.03f + u * reach, -deep * (0.5f + (v - 0.5f) * (1f - 0.92f * u)) - 0.12f * u * u, 0.07f * Mathf.Sin(u * 6f + wave) * u), Dye(Color.white, 0.6f), Vector3.back);
            Solid(_colWood, foot + new Vector3(-0.05f, 0f, -0.05f), foot + new Vector3(0.05f, tall, 0.05f));
            AtTown();
        }

        /// <summary>A groove, or paint in one: dark, on a face that looks towards -Z.</summary>
        private void Carve(Vector3 from, Vector3 to, float wide) =>
            Fine(Part.Opening).Beam(from, to, wide, 0.012f, Vector3.back, Dye(Color.white));

        /// <summary>A number the way a legion's masons wrote it, no wider than <paramref name="most"/>.</summary>
        private void Numeral(int number, Vector3 middle, float height, float most)
        {
            string text = Roman(number);
            float Wide(char c) => height * (c == 'I' ? 0.12f : c == 'L' ? 0.5f : c == 'C' ? 0.66f : 0.7f);
            float gap = height * 0.17f, wide = -gap;
            foreach (char c in text)
            {
                wide += Wide(c) + gap;
            }

            float squeeze = Mathf.Min(1f, most / wide), x = -wide * 0.5f, half = height * 0.5f, stroke = height * 0.115f;
            foreach (char c in text)
            {
                float w = Wide(c), from = x;
                Vector3 P(float u, float y) => middle + new Vector3((from + u * w) * squeeze, y * half, 0f);
                switch (c)
                {
                    case 'X':
                        Carve(P(0f, -1f), P(1f, 1f), stroke);
                        Carve(P(0f, 1f), P(1f, -1f), stroke);
                        break;
                    case 'V':
                        Carve(P(0f, 1f), P(0.5f, -1f), stroke);
                        Carve(P(1f, 1f), P(0.5f, -1f), stroke);
                        break;
                    case 'L':
                        Carve(P(0.1f, 1f), P(0.1f, -1f), stroke);
                        Carve(P(0f, -0.92f), P(1f, -0.92f), stroke);
                        break;
                    case 'C':
                        for (int i = 0; i < 7; i++)
                        {
                            Vector3 Arc(int k)
                            {
                                float a = Mathf.Lerp(50f, 310f, k / 7f) * Mathf.Deg2Rad;
                                return P(0.55f + 0.55f * Mathf.Cos(a), Mathf.Sin(a));
                            }

                            Carve(Arc(i), Arc(i + 1), stroke);
                        }

                        break;
                    default:
                        Carve(P(0.5f, 1f), P(0.5f, -1f), stroke);
                        break;
                }

                x += w + gap;
            }
        }

        private static string Roman(int number)
        {
            string text = string.Empty;
            foreach ((int value, string sign) in new[] { (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") })
            {
                for (; number >= value; number -= value)
                {
                    text += sign;
                }
            }

            return text;
        }

        /// <summary>A small tub with arrows standing in it.</summary>
        private void Arrows(Vector3 at)
        {
            At(at, Quaternion.Euler(0f, Next(0f, 360f), 0f));
            Cask(Vector3.zero, 0.62f);
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2.4f, d = 0.13f * Mathf.Sqrt((i + 0.5f) / 14f);
                var foot = new Vector3(Mathf.Cos(a) * d, 0.5f, Mathf.Sin(a) * d);
                Vector3 way = new Vector3(foot.x * 0.9f + Next(-0.05f, 0.05f), 1f, foot.z * 0.9f + Next(-0.05f, 0.05f)).normalized, nock = foot + way * Next(0.42f, 0.5f);
                Fine(Part.Timber).Log(foot, nock, 0.006f, 0.006f, 5, Tone(1.8f));
                foreach (float turn in new[] { 0f, 60f, 120f })
                {
                    Fine(Part.ClothCream).Beam(nock - way * 0.15f, nock - way * 0.02f, 0.05f, 0.003f, Quaternion.Euler(0f, turn, 0f) * Vector3.forward, Dye(Color.white * 1.2f));
                }
            }

            Solid(_colWood, new Vector3(-0.2f, 0f, -0.2f), new Vector3(0.2f, 0.58f, 0.2f));
            AtTown();
        }

        /// <summary>Trusses of straw in a row, one more on top.</summary>
        private void Bales(Vector3 at, float yaw, int count)
        {
            At(at, Quaternion.Euler(0f, yaw, 0f));
            for (int i = 0; i <= count; i++)
            {
                bool top = i == count;
                Within(new Vector3(top ? -0.1f : (i - (count - 1) * 0.5f) * 1.15f, top ? 0.52f : 0f, Next(-0.05f, 0.05f)), Quaternion.Euler(0f, Next(-6f, 6f), 0f), () =>
                {
                    Fine(Part.RoofThatch).Box(new Vector3(-0.53f, 0f, -0.3f), new Vector3(0.53f, 0.52f, 0.3f), Tone(1.45f, 0.06f), Next(0f, 5f));
                    foreach (float x in new[] { -0.26f, 0.26f })
                    {
                        Fine(Part.Goods).Box(new Vector3(x - 0.012f, -0.01f, -0.31f), new Vector3(x + 0.012f, 0.53f, 0.31f), Dye(RopeColor * 0.8f));
                    }
                });
            }

            Solid(_colWood, new Vector3(-0.58f * count, 0f, -0.32f), new Vector3(0.58f * count, 0.55f, 0.32f));
            AtTown();
        }

        // ------------------------------------------------------------------ the racks

        /// <summary>The weapon and the shield rack: what hangs there is in the scene, the timbers are built here.</summary>
        private static IEnumerable<Transform> Racks()
        {
            var seen = new HashSet<Transform>();
            foreach (TrainingSlotBind bind in FindObjectsByType<TrainingSlotBind>(FindObjectsInactive.Exclude))
            {
                Transform rack = bind.transform.parent;
                if (rack != null && seen.Add(rack))
                {
                    yield return rack;
                }
            }
        }

        private void BuildRack(Transform rack)
        {
            // Its unseen block says how wide and how tall it is.
            Transform frame = rack.Find("Frame");
            if (frame == null)
            {
                return;
            }

            float half = frame.localScale.x * 0.5f, tall = frame.localScale.y;
            At(transform.InverseTransformPoint(rack.position), rack.rotation);
            var bars = new List<float>();
            foreach (TrainingSlotBind bind in rack.GetComponentsInChildren<TrainingSlotBind>())
            {
                Vector3 at = rack.InverseTransformPoint(bind.point);
                float bar = bind.shield ? at.y : at.y + 0.12f;
                if (!bars.Exists(y => Mathf.Abs(y - bar) < 0.05f))
                {
                    bars.Add(bar);
                }

                if (bind.shield)
                {
                    continue;
                }

                foreach (float side in new[] { -0.07f, 0.07f })
                {
                    Fine(Part.Timber).Log(new Vector3(at.x + side, bar - 0.01f, -0.06f), new Vector3(at.x + side, bar + 0.02f, 0.13f), 0.015f, 0.013f, 7, Tone(1.25f), Next(0f, 9f));
                }

                if (bind.model == null)
                {
                    Wraps(new Vector3(at.x, bar, 0.05f)); // for the fists
                }
            }

            if (bars.Count == 1)
            {
                bars.Add(0.7f); // the hafts lean on a second one
            }

            foreach (float bar in bars)
            {
                Beam(new Vector3(-half - 0.14f, bar, -0.07f), new Vector3(half + 0.14f, bar + Next(-0.015f, 0.015f), -0.07f), 0.12f, 0.075f, Vector3.forward, Tone(1.1f));
            }

            Fine(Part.WoodPlanks).Beam(new Vector3(-half, 0.1f, 0.09f), new Vector3(half, 0.1f, 0.09f), 0.36f, 0.055f, Vector3.up, Tone(1f), Next(0f, 9f));
            int feet = Mathf.Max(2, Mathf.CeilToInt(half * 2f / 2.6f) + 1);
            for (int i = 0; i < feet; i++)
            {
                float x = Mathf.Lerp(-half + 0.04f, half - 0.04f, i / (feet - 1f));
                Post(new Vector3(x, 0f, -0.15f), tall + Next(0.02f, 0.1f), 0.12f);
                Beam(new Vector3(x, 0.05f, -0.46f), new Vector3(x, 0.05f, 0.36f), 0.13f, 0.1f, Vector3.up, Tone(0.95f));
                Beam(new Vector3(x, 0.08f, -0.42f), new Vector3(x, tall * 0.52f, -0.17f), 0.08f, 0.07f, Vector3.right, Tone(1f));
                foreach (float bar in bars)
                {
                    // Lashed, not nailed.
                    Fine(Part.Goods).Box(new Vector3(x - 0.075f, bar - 0.075f, -0.225f), new Vector3(x + 0.075f, bar - 0.045f, -0.02f), Dye(RopeColor));
                    Fine(Part.Goods).Box(new Vector3(x - 0.075f, bar + 0.035f, -0.225f), new Vector3(x + 0.075f, bar + 0.065f, -0.02f), Dye(RopeColor));
                }
            }

            AtTown();
        }

        /// <summary>Strips of old linen over a peg, to wind round the knuckles.</summary>
        private void Wraps(Vector3 at)
        {
            foreach ((float x, float drop, float grime) in new[] { (-0.055f, 0.52f, 0.72f), (0.02f, 0.66f, 0.9f), (0.075f, 0.4f, 0.6f) })
            {
                float wave = Next(0f, 9f);
                Sheet(Fine(Part.ClothCream), 3, 12, (u, v) => at + new Vector3(x + (u - 0.5f) * 0.05f + 0.012f * Mathf.Sin(v * 5f + wave), 0.03f - v * drop, 0.03f + 0.018f * Mathf.Sin(v * 7f + wave) + 0.01f * Mathf.Sin(u * 3f)),
                    Dye(new Color(grime, grime * 0.93f, grime * 0.8f)), Vector3.forward);
            }
        }

        // ------------------------------------------------------------------ the stable

        private const float StableX = -18.2f, StableDeep = 2.45f, StableWall = 3.15f;
        private const float StableHalf = L.MountCount * L.StallWidth * 0.5f + 0.35f;

        /// <summary>
        /// An open shed under thatch, one stall for each mount. Its whole front is open: from any stall
        /// one rides straight out into the yard.
        /// </summary>
        private void BuildStable()
        {
            At(On(StableX, L.MountStalls.z), Quaternion.identity);
            float back = -StableDeep + 0.1f, front = StableDeep - 0.1f;
            for (int i = 0; i <= L.MountCount; i++)
            {
                float z = (i - L.MountCount * 0.5f) * L.StallWidth;
                bool bears = i % 3 == 0;
                Post(new Vector3(back, 0f, z), StableWall, 0.17f);
                Solid(_colWood, new Vector3(back - 0.09f, 0f, z - 0.09f), new Vector3(back + 0.09f, StableWall, z + 0.09f));
                if (bears)
                {
                    Post(new Vector3(front, 0f, z), StableWall, 0.2f);
                    Solid(_colWood, new Vector3(front - 0.1f, 0f, z - 0.1f), new Vector3(front + 0.1f, StableWall, z + 0.1f));
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if (Mathf.Abs(z + side) < StableHalf)
                        {
                            Beam(new Vector3(front, StableWall - 0.75f, z), new Vector3(front, StableWall - 0.05f, z + side * 0.7f), 0.1f, 0.1f, Vector3.right, Tone(0.95f));
                        }
                    }
                }

                Beam(new Vector3(back, StableWall - 0.1f, z), new Vector3(front, StableWall - 0.1f, z), 0.15f, 0.13f, Vector3.up, Tone(0.95f));

                // A rail on either side of every stall, as long as the animal's hindquarters.
                const float rail = 0.4f;
                foreach (float y in new[] { 0.62f, 1.12f })
                {
                    Fine(Part.Bark).Log(new Vector3(back, y, z), new Vector3(rail, y + Next(-0.04f, 0.04f), z), 0.055f, 0.045f, 7, Tone(1.05f, 0.15f), Next(0f, 9f), 0f, Tone(1.8f, 0.1f));
                }

                Post(new Vector3(rail - 0.05f, 0f, z), 1.25f, 0.11f);
                Solid(_colWood, new Vector3(back, 0f, z - 0.06f), new Vector3(rail, 1.2f, z + 0.06f));
            }

            foreach (float x in new[] { back, front })
            {
                Beam(new Vector3(x, StableWall, -StableHalf), new Vector3(x, StableWall, StableHalf), 0.17f, 0.17f, Vector3.right, Tone(1f));
            }

            BoardWall(new Vector3(back - 0.1f, 0f, -StableHalf + 0.2f), new Vector3(back - 0.1f, 0f, StableHalf - 0.2f), 0.05f, 1.75f, 0.95f, 0.05f);
            Solid(_colWood, new Vector3(back - 0.16f, 0f, -StableHalf + 0.2f), new Vector3(back - 0.05f, 1.75f, StableHalf - 0.2f));
            Straw(new Vector3(-0.1f, 0.02f, 0f), StableDeep - 0.3f, StableHalf - 0.35f);
            for (int i = 0; i < L.MountCount; i++)
            {
                float z = (i - (L.MountCount - 1) * 0.5f) * L.StallWidth;
                Heap(new Vector3(back + 0.42f, 0.03f, z), 0.34f, 0.62f, 0.4f);
            }

            GableRoof(Part.RoofThatch, new Vector3(0f, StableWall + 0.05f, 0f), Vector3.forward, StableHalf * 2f, StableDeep * 2f, 1.75f, 0.55f, 0.45f);
            foreach (float end in new[] { -1f, 1f })
            {
                Within(Vector3.zero, Quaternion.Euler(0f, -90f, 0f), () => RoofTruss(end * (StableHalf - 0.05f), StableWall + 0.08f, StableDeep - 0.05f, 1.62f));
            }

            AtTown();
            Goods(On(StableX + 1.6f, L.MountStalls.z + StableHalf + 1.5f), 24f);
        }

        private void Straw(Vector3 at, float half, float deep)
        {
            float wave = Next(0f, 90f);
            Sheet(Fine(Part.RoofThatch), 16, 48, (u, v) =>
            {
                float x = (u * 2f - 1f) * half, z = (v * 2f - 1f) * deep, edge = Mathf.Min(half - Mathf.Abs(x), deep - Mathf.Abs(z));
                return at + new Vector3(x, -0.03f + 0.08f * Mathf.Clamp01(edge * 2f) * (0.4f + Noise(x + wave, z, 0.5f)), z);
            }, Tone(1.35f, 0.05f, 0f), Vector3.up);
        }

        /// <summary>A forkful of hay.</summary>
        private void Heap(Vector3 at, float half, float deep, float tall)
        {
            float wave = Next(0f, 90f);
            Sheet(Fine(Part.RoofThatch), 10, 12, (u, v) =>
            {
                float x = u * 2f - 1f, z = v * 2f - 1f, h = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x)) * Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
                return at + new Vector3(x * half, tall * h * (0.65f + 0.7f * Noise(x + wave, z, 0.4f)), z * deep);
            }, Tone(1.5f, 0.05f, 0f), Vector3.up);
        }

        private void Goods(Vector3 at, float yaw)
        {
            At(at, Quaternion.Euler(0f, yaw, 0f));
            Cask(new Vector3(-0.75f, 0f, 0.2f), 1f);
            Cask(new Vector3(-0.1f, 0f, 0.35f), 0.95f);
            Crate(new Vector3(0.65f, 0f, 0.2f), 8f, 0.72f, 0.55f);
            Sack(new Vector3(-0.45f, 0f, -0.4f), 0.68f, false);
            Sack(new Vector3(0.1f, 0f, -0.45f), 0.6f, true);
            Solid(_colWood, new Vector3(-1.08f, 0f, -0.7f), new Vector3(1.05f, 0.9f, 0.65f));
            AtTown();
        }

        // ------------------------------------------------------------------ the ring

        /// <summary>Rough posts with rope slung between them, open towards the spawn.</summary>
        private void BuildRing()
        {
            int count = L.DuelPosts, gap = 0;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                float far = ((L.DuelPostAt(i) + L.DuelPostAt((i + 1) % count)) * 0.5f - L.Spawn).sqrMagnitude;
                if (far < nearest)
                {
                    (nearest, gap) = (far, i);
                }
            }

            for (int i = 0; i < count; i++)
            {
                Vector3 post = L.DuelPostAt(i);
                bool gate = i == gap || i == (gap + 1) % count;
                float tall = gate ? 1.45f : Next(1.12f, 1.26f);
                Fine(Part.Bark).Log(post + Vector3.down * 0.3f, post + new Vector3(Next(-0.04f, 0.04f), tall, Next(-0.04f, 0.04f)), 0.095f, 0.08f, 9, Tone(1.05f, 0.15f), Next(0f, 9f), 0.05f, Tone(1.8f, 0.1f));
                _colWood.Box(post + Vector3.up * (tall * 0.5f), new Vector3(0.2f, tall, 0.2f), Quaternion.identity);
                foreach (float y in new[] { 0.55f, 0.99f })
                {
                    Fine(Part.Goods).Lathe(post + Vector3.up * y, new[] { new Vector2(0.088f, -0.035f), new Vector2(0.115f, -0.02f), new Vector2(0.115f, 0.02f), new Vector2(0.088f, 0.035f) }, 10, Dye(RopeColor));
                    if (i != gap)
                    {
                        Rope(post + Vector3.up * y, L.DuelPostAt((i + 1) % count) + Vector3.up * y, Next(0.07f, 0.16f));
                    }
                }

                if (gate || i % 4 == 0)
                {
                    Rag(post + Vector3.up * (tall - 0.12f));
                }
            }

            Vector3 middle = (L.DuelPostAt(gap) + L.DuelPostAt((gap + 1) % count)) * 0.5f, inwards = (L.DuelRingAt - middle).normalized, aside = Vector3.Cross(Vector3.up, inwards);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 at = middle + aside * (side * 4.6f) - inwards * 1.6f;
                Brazier(On(at.x, at.z));
            }

            // Logs to sit on and watch.
            foreach (float turn in new[] { 62f, 90f, 118f })
            {
                Vector3 way = Quaternion.Euler(0f, turn, 0f) * -inwards, along = Vector3.Cross(Vector3.up, way);
                Vector3 seat = L.DuelRingAt + way * (L.DuelRadius + 2.2f);
                seat = On(seat.x, seat.z) + Vector3.up * 0.24f;
                Fine(Part.Bark).Log(seat - along * 1.5f, seat + along * 1.5f, 0.25f, 0.22f, 12, Tone(0.95f, 0.15f), Next(0f, 9f), 0f, Tone(1.8f, 0.1f));
                _colWood.Box(seat, new Vector3(3f, 0.46f, 0.46f), Quaternion.LookRotation(way, Vector3.up));
            }
        }

        private void Rope(Vector3 from, Vector3 to, float sag)
        {
            const int pieces = 7;
            Vector3 Hang(int i)
            {
                float t = i / (float)pieces;
                return Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t));
            }

            for (int i = 0; i < pieces; i++)
            {
                Fine(Part.Goods).Log(Hang(i), Hang(i + 1), 0.021f, 0.021f, 6, Dye(RopeColor * (i % 2 == 0 ? 1f : 0.93f)));
            }
        }

        /// <summary>A strip of red cloth knotted round a post.</summary>
        private void Rag(Vector3 at)
        {
            float turn = Next(0f, 360f), wave = Next(0f, 9f);
            Fine(Part.ClothRed).Lathe(at, new[] { new Vector2(0.1f, -0.03f), new Vector2(0.12f, 0f), new Vector2(0.1f, 0.03f) }, 10, Dye(Color.white, 0.6f));
            Quaternion way = Quaternion.Euler(0f, turn, 0f);
            foreach (float x in new[] { -0.03f, 0.035f })
            {
                Sheet(Fine(Part.ClothRed), 2, 8, (u, v) => at + way * new Vector3(x + (u - 0.5f) * 0.06f * (1f + v), -v * (0.36f + x), 0.11f + 0.05f * v + 0.02f * Mathf.Sin(v * 6f + wave)), Dye(Color.white, 0.6f), way * Vector3.forward);
            }
        }

        // ------------------------------------------------------------------ the camp

        private void BuildCamp()
        {
            Pavilion(-20.5f, 14.5f, 128f, 2.3f, Part.ClothRed);
            Pavilion(-18.6f, 22.5f, 118f, 2f, Part.ClothBlue);
            Pavilion(31f, 25f, 215f, 2.5f, Part.ClothOchre);
            Campfire(On(-15.6f, 16.8f));
            BuildCart(On(-13.4f, -13.2f), 38f);
            Bales(On(-15.2f, -15.6f), -20f, 2);
            Goods(On(27.6f, 21.4f), -40f);
            // Hurdles behind the melee posts: nobody wants a stray blade in his back.
            Wattle(On(L.Melee.x - 3.6f, L.Melee.z - 4.2f), On(L.Melee.x + 0.2f, L.Melee.z - 4.8f));
            Wattle(On(L.Melee.x + 0.8f, L.Melee.z - 4.8f), On(L.Melee.x + 4.6f, L.Melee.z - 4.4f));
            BuildFenceRun(On(-11f, -17.5f), On(1f, -18.5f));
            BuildFenceRun(On(5f, -18.5f), On(18f, -17f));
        }

        /// <summary>A round tent of coloured and plain widths, its mouth towards <paramref name="yaw"/>.</summary>
        private void Pavilion(float x, float z, float yaw, float r, Part colour)
        {
            Vector3 at = On(x, z);
            At(at, Quaternion.Euler(0f, yaw, 0f));
            const int widths = 14;
            const float wall = 1.95f, over = 0.24f;
            float rise = r * 1.05f, wave = Next(0f, 90f);
            Color32 dye = Dye(Color.white * Next(0.95f, 1.06f), 0.8f);
            Vector3 Round(float turn, float radius, float y) => new Vector3(Mathf.Sin(turn) * radius, y, Mathf.Cos(turn) * radius);
            float Turn(int i, float u) => (i + u - 0.5f) * Mathf.PI * 2f / widths; // the first one is the mouth
            for (int i = 0; i < widths; i++)
            {
                int width = i;
                TownMesh cloth = Fine(i % 2 == 1 ? colour : Part.ClothCream);
                Vector3 outwards = Round(Turn(i, 0.5f), 1f, 0f);

                // The roof hangs a little between its peak and the wall.
                Sheet(cloth, 5, 8, (u, v) =>
                {
                    float ridge = Mathf.Abs(u - 0.5f) * 2f;
                    return Round(Turn(width, u), Mathf.Lerp(0.07f, r + over, v), wall + rise * Mathf.Pow(1f - v, 1.18f) - (1f - ridge * ridge) * 0.05f * Mathf.Sin(v * Mathf.PI));
                }, dye, outwards + Vector3.up);
                Sheet(cloth, 8, 3, (u, v) => Round(Turn(width, u), r + over + 0.02f * v, wall - v * (0.16f + 0.14f * Mathf.Sin(u * Mathf.PI))), dye, outwards);
                if (i == 0)
                {
                    continue; // the way in, its cloth drawn back to both sides
                }

                Sheet(cloth, 6, 8, (u, v) =>
                {
                    float fold = 0.045f * Mathf.Sin((width + u) * 9f + wave) * v;
                    return Round(Turn(width, u), r + 0.1f * v * v + fold, wall - v * (wall + 0.02f));
                }, dye, outwards);
            }

            foreach (float side in new[] { -1f, 1f })
            {
                Sheet(Fine(Part.ClothCream), 6, 10, (u, v) =>
                {
                    float pulled = Mathf.Sin(Mathf.Clamp01(v * 1.6f) * Mathf.PI * 0.5f), turn = side * Mathf.PI / widths * Mathf.Lerp(1f, Mathf.Lerp(0.15f, 0.72f, pulled), u);
                    return Round(turn, r + 0.03f + 0.05f * Mathf.Sin(u * 12f + v), wall - 0.05f - v * (wall - 0.1f));
                }, dye, Vector3.forward);
            }

            Fine(Part.Timber).Log(Vector3.zero, Vector3.up * (wall + rise + 0.75f), 0.06f, 0.04f, 8, Tone(1.1f), Next(0f, 9f), 0.08f);
            Vector3 top = Vector3.up * (wall + rise + 0.72f);
            Sheet(Fine(colour), 10, 3, (u, v) => top + new Vector3(0.03f + u * 0.95f, -0.42f * (0.5f + (v - 0.5f) * (1f - 0.9f * u)) - 0.1f * u * u, 0.07f * Mathf.Sin(u * 6f + wave) * u), dye, Vector3.back);
            for (int i = 0; i < widths; i += 2)
            {
                float turn = Turn(i, 0f);
                Vector3 peg = Round(turn, r + 1.35f, 0.02f);
                Fine(Part.Goods).Log(Round(turn, r + over, wall - 0.02f), peg, 0.009f, 0.009f, 5, Dye(RopeColor));
                Fine(Part.Timber).Log(peg + Round(turn, 0.05f, 0.16f), peg + Round(turn, -0.05f, -0.14f), 0.022f, 0.014f, 5, Tone(1.2f));
            }

            AtTown();
            for (int i = 1; i < widths; i++)
            {
                Quaternion face = Quaternion.Euler(0f, yaw + Turn(i, 0.5f) * Mathf.Rad2Deg, 0f);
                _colWood.Box(at + face * new Vector3(0f, wall * 0.5f, r), new Vector3(Mathf.PI * 2f * r / widths + 0.05f, wall, 0.12f), face);
            }
        }

        /// <summary>A tall pole with a long banner from its arm.</summary>
        private void Banner(Vector3 at, Part colour)
        {
            At(at, Quaternion.identity);
            const float tall = 4.6f, wide = 0.86f, drop = 2.3f;
            float wave = Next(0f, 9f);
            Fine(Part.Bark).Log(Vector3.down * 0.4f, Vector3.up * tall, 0.075f, 0.05f, 8, Tone(1.1f), Next(0f, 9f), 0.08f);
            Fine(Part.Timber).Log(new Vector3(-wide * 0.6f, tall - 0.35f, -0.07f), new Vector3(wide * 0.6f, tall - 0.35f, -0.07f), 0.03f, 0.03f, 7, Tone(1.1f), Next(0f, 9f));
            Vector3 Hang(float u, float v, float off) => new Vector3((u - 0.5f) * wide, tall - 0.36f - v * drop - (v > 0.95f ? -0.55f * Mathf.Abs(u - 0.5f) : 0f), -0.1f - 0.05f * Mathf.Sin(u * 5f + v * 3f + wave) * v - off);
            Sheet(Fine(colour), 10, 16, (u, v) => Hang(u, v, 0f), Dye(Color.white, 0.6f), Vector3.back);
            Sheet(Fine(Part.ClothCream), 3, 16, (u, v) => Hang(0.41f + u * 0.18f, 0.03f + v * 0.9f, 0.008f), Dye(Color.white, 0.6f), Vector3.back);
            Sheet(Fine(Part.ClothCream), 10, 3, (u, v) => Hang(0.04f + u * 0.92f, 0.3f + v * 0.085f, 0.008f), Dye(Color.white, 0.6f), Vector3.back);
            Solid(_colWood, new Vector3(-0.08f, 0f, -0.08f), new Vector3(0.08f, tall, 0.08f));
            AtTown();
        }

        // ------------------------------------------------------------------ fires

        private void Brazier(Vector3 at)
        {
            At(at, Quaternion.Euler(0f, Next(0f, 120f), 0f));
            Color32 iron = Dye(Color.white);
            for (int i = 0; i < 3; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward;
                Fine(Part.Iron).Log(way * 0.34f, way * 0.2f + Vector3.up * 0.95f, 0.018f, 0.018f, 6, iron);
            }

            for (int i = 0; i < 12; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
                Fine(Part.Iron).Beam(way * 0.16f + Vector3.up * 0.66f, way * 0.3f + Vector3.up * 1.06f, 0.035f, 0.012f, way, iron);
            }

            foreach ((float r, float y) in new[] { (0.17f, 0.67f), (0.24f, 0.86f), (0.3f, 1.05f) })
            {
                Fine(Part.Iron).Lathe(Vector3.zero, new[] { new Vector2(r, y - 0.018f), new Vector2(r + 0.012f, y), new Vector2(r, y + 0.018f) }, 16, iron);
            }

            Fine(Part.Goods).Stone(new Vector3(0f, 0.86f, 0f), new Vector3(0.21f, 0.14f, 0.21f), 4f, Dye(new Color(0.8f, 0.28f, 0.1f)), 6);
            Solid(_colStone, new Vector3(-0.3f, 0f, -0.3f), new Vector3(0.3f, 1.05f, 0.3f));
            AtTown();
            _burning.Add((at + Vector3.up * 0.98f, 0.24f));
        }

        private void Campfire(Vector3 at)
        {
            At(at, Quaternion.identity);
            for (int i = 0; i < 9; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 40f, 0f) * Vector3.forward;
                Fine(Part.Rock).Stone(way * 0.55f + Vector3.up * 0.05f, new Vector3(0.16f, 0.12f, 0.14f), Next(0f, 90f), Tone(0.9f, 0.15f), 5);
            }

            for (int i = 0; i < 5; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward;
                Fine(Part.Bark).Log(way * 0.4f + Vector3.up * 0.05f, Vector3.up * 0.32f, 0.05f, 0.04f, 7, Tone(0.6f), Next(0f, 9f), 0f, Tone(1.3f));
            }

            Solid(_colStone, new Vector3(-0.6f, 0f, -0.6f), new Vector3(0.6f, 0.4f, 0.6f));
            foreach (float turn in new[] { 20f, 140f, 255f })
            {
                Vector3 way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward, along = Vector3.Cross(Vector3.up, way), seat = way * 1.75f + Vector3.up * 0.2f;
                Fine(Part.Bark).Log(seat - along * 0.75f, seat + along * 0.75f, 0.21f, 0.19f, 10, Tone(0.95f, 0.15f), Next(0f, 9f), 0f, Tone(1.8f, 0.1f));
                _colWood.Box(at + seat, new Vector3(1.5f, 0.4f, 0.4f), Quaternion.LookRotation(way, Vector3.up));
            }

            AtTown();
            _burning.Add((at + Vector3.up * 0.12f, 0.3f));
            _chimneyTops.Add(at + Vector3.up * 0.8f);
        }

        private void BuildFires()
        {
            Transform root = Group("Fires");
            foreach ((Vector3 at, float radius) in _burning)
            {
                if (fire != null)
                {
                    Flames.Fire(root, at, radius, fire);
                }

                _fires.Add(Flames.Glow(root, at + Vector3.up * (radius * 2f), radius));
            }

            MarkDontSave(root.gameObject);
        }
    }
}
