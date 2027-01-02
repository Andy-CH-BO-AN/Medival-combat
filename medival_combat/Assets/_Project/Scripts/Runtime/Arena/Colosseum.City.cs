using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The Roman city outside, from <see cref="RomanCityLayout"/>. It goes up in lots (a block, the forum, a
    /// stretch of the wall), each with its meshes merged by material: what is always drawn, what is drawn only
    /// from near by, and the plainer stand-in for that from afar. <see cref="RomanCityView"/> chooses between them.
    ///
    /// The ground is there at once. The lots follow, nearest first, while the player is still on the sand: another
    /// thread works out their points, and a few milliseconds a frame go into making meshes and objects of them.
    /// Meshes are kept between scene loads, so only the first visit builds them.
    /// With the gates shut (a duel) nothing of the city exists until someone climbs high enough to look out.
    /// </summary>
    public sealed partial class Colosseum
    {
        private enum Detail
        {
            /// <summary>Drawn whenever the lot is.</summary>
            Always,
            /// <summary>From near by only.</summary>
            Near,
            /// <summary>From afar, in place of what is Near; near by it still throws the shadows.</summary>
            Far,
            /// <summary>Furniture of a room: only for those at its door or inside.</summary>
            Inside,
        }

        /// <summary>A lot as it was built: kept for the next time the scene loads.</summary>
        private sealed class Lot
        {
            public readonly List<(Detail detail, Part part, Mesh mesh)> Meshes = new List<(Detail, Part, Mesh)>();
            public Mesh Collision, Earth, Unseen;
            public bool Solid, Soft;
            public readonly List<(Vector3 at, float radius, bool light)> Fires = new List<(Vector3, float, bool)>();
            public readonly List<RomanCityView.Box> Rooms = new List<RomanCityView.Box>();
            /// <summary>On foot only, besides the rooms: the walk on the wall and the stairs to it.</summary>
            public readonly List<RomanCityView.Box> OnFoot = new List<RomanCityView.Box>();
            public readonly List<RomanStreetFolk.Post> People = new List<RomanStreetFolk.Post>();
            public readonly List<(Mesh mesh, Part part, Vector3 foot, Quaternion turn, float tall, bool mirror)> Figures = new List<(Mesh, Part, Vector3, Quaternion, float, bool)>();

            /// <summary>Its meshes were thrown away behind our back (the editor does that).</summary>
            public bool Lost => (Meshes.Count > 0 && Meshes[0].mesh == null) || (Solid && Collision == null) || (Soft && Earth == null);
        }

        private const string CityName = "City";
        /// <summary>How long the city may be worked on in one frame while the player is about (s).</summary>
        private const float CityBudget = 0.004f;
        private static readonly Dictionary<string, Lot> Lots = new Dictionary<string, Lot>();

        private Transform _city;
        private RomanCityView _view;
        private RidingLimits _limits;
        private RomanStreetFolk _folk;
        private readonly List<Lot> _shown = new List<Lot>();
        private Coroutine _rising;
        private IEnumerator<bool> _raise;
        private Task _drawing;
        private Dictionary<Part, MeshBuilder>[] _details;
        private MeshBuilder _unseen;
        /// <summary>Solid like <see cref="_collision"/>, which counts as stone, but soft: where earth or grass is drawn underfoot.</summary>
        private MeshBuilder _earth;
        private Dictionary<(Detail, Part), TownMesh> _grown;
        private Detail _detail;
        private Lot _lot;
        private int _lotSeed;
        private System.Random _luck;
        private bool _peopleRead;

        /// <summary>The city, or null where nobody has looked at it yet.</summary>
        public RomanCityView City => _view;
        /// <summary>The people in its streets, once they are out.</summary>
        public RomanStreetFolk Folk => _folk;
        /// <summary>Every lot is up.</summary>
        public bool CityStands => _city != null && _raise == null;

        /// <summary>Puts the ground outside in place; the rest follows while the game runs, or at once in the editor.</summary>
        private void FoundCity()
        {
            _city = new GameObject(CityName) { hideFlags = HideFlags.DontSave }.transform;
            _city.SetParent(_generated, false);
            _view = _city.gameObject.AddComponent<RomanCityView>();
            _view.Watch(this);
            _limits = _city.gameObject.AddComponent<RidingLimits>();
            if (CountryOpen)
            {
                _limits.Water(_city.TransformPoint(Vector3.up * C.RiverLevel).y); // men wade through the river, mounts take the bridge
            }

            _raise = Raise().GetEnumerator();
            NextStep(); // the ground
            if (!Application.isPlaying)
            {
                FinishCity();
                return;
            }

            _rising = StartCoroutine(KeepRaising());
        }

        private System.Collections.IEnumerator KeepRaising()
        {
            while (_raise != null)
            {
                yield return null;
                float until = Time.realtimeSinceStartup + CityBudget;
                while (_raise != null && NextStep() && Time.realtimeSinceStartup < until)
                {
                }
            }

            _rising = null;
        }

        /// <summary>One step on: false when there is nothing to do but wait for the other thread.</summary>
        private bool NextStep()
        {
            if (_raise.MoveNext())
            {
                return _raise.Current;
            }

            _raise = null;
            return true;
        }

        /// <summary>Puts up whatever is still missing, now: for someone who is already on his way out, and for tests.</summary>
        public void FinishCity()
        {
            if (_city == null)
            {
                FoundCity();
            }

            while (_raise != null)
            {
                if (!NextStep())
                {
                    Task.WaitAny(_drawing); // PutUp says so if it failed
                }
            }
        }

        /// <summary>Whoever climbs to the top of the stands can look out, in a battle too: then there has to be a city.</summary>
        private void LateUpdate()
        {
            if (_city != null || _generated == null || !Application.isPlaying)
            {
                return;
            }

            Camera eyes = Camera.main;
            if (eyes != null && LooksOut(transform.InverseTransformPoint(eyes.transform.position)))
            {
                FoundCity();
                if (Environment.WeatherController.Active != null)
                {
                    Environment.WeatherController.Active.WetTheGround();
                }
            }
        }

        /// <summary>From the upper seats on the way to the gallery is short enough to begin.</summary>
        private static bool LooksOut(Vector3 eye) => eye.y > L.GalleryY - 5f || new Vector2(eye.x, eye.z).magnitude > L.ArenaA + L.OuterD;

        private void ForgetCity()
        {
            if (_rising != null)
            {
                StopCoroutine(_rising);
            }

            if (_drawing != null)
            {
                Task.WaitAny(_drawing); // it draws into this component's fields
            }

            _drawing = null;
            if (_lot != null) // half done: nobody else knows its meshes
            {
                foreach ((Detail _, Part _, Mesh mesh) in _lot.Meshes)
                {
                    DestroyAsset(mesh);
                }

                End();
            }

            _shown.Clear();
            (_rising, _raise, _city, _view, _folk) = (null, null, null, null, null);
        }

        /// <summary>The lots in the order they are wanted; see <see cref="NextStep"/>.</summary>
        private IEnumerable<bool> Raise()
        {
            _peopleRead = crowd && streetFolk != null && RomanFigures.Read(streetFolk); // the temples have some of them in stone
            foreach (bool _ in PutUp("Ground", 0, LayGround, now: true))
            {
            }

            yield return true;
            foreach (bool step in GrowSaplings())
            {
                yield return step;
            }

            foreach ((string name, int number, Action build) in LotsInOrder())
            {
                foreach (bool step in PutUp(name, number, build))
                {
                    yield return step;
                }
            }

            PeopleTheStreets();
        }

        private IEnumerable<(string name, int number, Action build)> LotsInOrder()
        {
            var blocks = new List<C.Block>(C.Blocks);
            blocks.Sort((a, b) => a.D0 != b.D0 ? a.D0.CompareTo(b.D0) : a.Index.CompareTo(b.Index));
            yield return ("Plaza", 1, BuildPlaza);
            for (int i = 0; CountryOpen && i < LandParts; i++)
            {
                int part = i;
                yield return ("Land" + i, FirstLand + i, () => BuildLand(part));
            }

            for (int i = 0; i < 4; i++)
            {
                int quarter = i;
                yield return ("Market" + i, 2 + i, () => BuildMarket(quarter));
            }

            foreach (bool inner in new[] { true, false })
            {
                foreach (C.Block block in blocks)
                {
                    if (block.Inner == inner)
                    {
                        yield return ("Block" + block.Index, 100 + block.Index, () => BuildBlock(block));
                    }
                }

                int number = inner ? 40 : 300;
                foreach ((string name, Action build) in inner ? ForumLots() : WallAndCountry())
                {
                    yield return (name, number++, build);
                }
            }
        }

        private IEnumerable<(string name, Action build)> WallAndCountry()
        {
            for (int i = 0; i < WallStretches; i++)
            {
                int stretch = i;
                yield return ("Wall" + i, () => BuildCityWall(stretch));
            }

            foreach ((string name, Action build) in CountryLots())
            {
                yield return (name, build);
            }
        }

        // ------------------------------------------------------------------ a lot

        /// <summary>Draws one lot, or takes it as it was drawn before, and makes objects of it.</summary>
        private IEnumerable<bool> PutUp(string name, int number, Action build, bool now = false)
        {
            bool open = roadsOpen && (name == "Ground" || name == "Plaza" || number >= 300 + WallStretches); // the country with its roads, and the plaza before the open arches
            bool stormed = _stormed && (name == "Ground" || number >= 300); // the wall, whose gates have doors of their own then, and the country, of which only strips are open
            string key = $"{name}/{treeSeed}/{sectors}/{_peopleRead}/{open}/{stormed}";
            if (!Lots.TryGetValue(key, out Lot lot) || lot.Lost)
            {
                // Only plain numbers are touched while it is drawn, so that can go on beside the game.
                Begin(number);
                if (now)
                {
                    build();
                }
                else
                {
                    _drawing = Task.Run(build);
                    while (!_drawing.IsCompleted)
                    {
                        yield return false;
                    }

                    if (_drawing.IsFaulted)
                    {
                        Debug.LogException(_drawing.Exception); // the rest of the city can stand without this lot
                    }

                    _drawing = null;
                }

                lot = _lot;
                foreach (bool _ in Cast(name, lot))
                {
                    if (!now)
                    {
                        yield return true;
                    }
                }

                End();
                Lots[key] = lot;
#if UNITY_EDITOR
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= DropLots;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DropLots;
#endif
            }

            _shown.Add(lot);
            Show(name, lot);
            yield return true;
        }

        /// <summary>Nothing else knows these meshes once a recompile has emptied the statics.</summary>
        private static void DropLots()
        {
            foreach (Lot lot in Lots.Values)
            {
                foreach ((Detail _, Part _, Mesh mesh) in lot.Meshes)
                {
                    DestroyAsset(mesh);
                }

                if (lot.Collision != null) DestroyAsset(lot.Collision);
                if (lot.Earth != null) DestroyAsset(lot.Earth);
                if (lot.Unseen != null) DestroyAsset(lot.Unseen);
            }

            Lots.Clear();
        }

        private void Begin(int number)
        {
            _lot = new Lot();
            _lotSeed = 1000 + number * 131;
            _luck = new System.Random(_lotSeed + treeSeed);
            _details = new Dictionary<Part, MeshBuilder>[4];
            for (int i = 0; i < _details.Length; i++)
            {
                _details[i] = new Dictionary<Part, MeshBuilder>();
            }

            _parts = _details[(int)Detail.Always];
            _collision = new MeshBuilder();
            _earth = new MeshBuilder();
            _unseen = new MeshBuilder();
            _grown = new Dictionary<(Detail, Part), TownMesh>();
            _detail = Detail.Always;
        }

        /// <summary>Meshes from what was drawn, one a step.</summary>
        private IEnumerable<bool> Cast(string name, Lot lot)
        {
            void Keep(Mesh mesh, Detail detail, Part part)
            {
                mesh.hideFlags = HideFlags.DontSave;
                mesh.UploadMeshData(true); // the copy in main memory is not needed any more
                lot.Meshes.Add((detail, part, mesh));
            }

            for (int i = 0; i < _details.Length; i++)
            {
                foreach (KeyValuePair<Part, MeshBuilder> pair in _details[i])
                {
                    if (pair.Value.VertexCount > 0)
                    {
                        Keep(pair.Value.ToMesh($"Rome_{name}_{(Detail)i}_{pair.Key}", tangents: false), (Detail)i, pair.Key); // TownLit bends its normals without
                        yield return true;
                    }
                }
            }

            foreach (KeyValuePair<(Detail detail, Part part), TownMesh> pair in _grown)
            {
                if (pair.Value.VertexCount > 0)
                {
                    Keep(pair.Value.ToMesh($"Rome_{name}_{pair.Key.detail}_{pair.Key.part}"), pair.Key.detail, pair.Key.part);
                    yield return true;
                }
            }

            lot.Collision = Bump(_collision, "Collision");
            lot.Earth = Bump(_earth, "Earth");
            lot.Unseen = Bump(_unseen, "Unseen");
            lot.Solid = lot.Collision != null;
            lot.Soft = lot.Earth != null;

            Mesh Bump(MeshBuilder solid, string called)
            {
                if (solid.VertexCount == 0)
                {
                    return null;
                }

                Mesh mesh = solid.ToMesh($"Rome_{name}_{called}", tangents: false);
                mesh.hideFlags = HideFlags.DontSave; // it has to outlive the scene like the others
                return mesh;
            }
        }

        private void End() => (_parts, _collision, _earth, _unseen, _details, _grown, _lot, _luck, _lotSeed) = (null, null, null, null, null, null, null, null, 0);

        /// <summary>What is drawn by <paramref name="build"/> belongs to this level of detail.</summary>
        private void For(Detail detail, Action build)
        {
            (Dictionary<Part, MeshBuilder> parts, Detail outside) = (_parts, _detail);
            (_parts, _detail) = (_details[(int)detail], detail);
            build();
            (_parts, _detail) = (parts, outside);
        }

        /// <summary>A mesh whose points have colours of their own: ground and plants.</summary>
        private TownMesh Grown(Part part)
        {
            if (!_grown.TryGetValue((_detail, part), out TownMesh mesh))
            {
                _grown[(_detail, part)] = mesh = new TownMesh();
            }

            return mesh;
        }

        private void Show(string name, Lot lot)
        {
            int layer = LayerMask.NameToLayer(ArenaLayerName);
            var root = new GameObject(name) { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(_city, false);
            root.layer = Mathf.Max(0, layer);
            var drawn = new RomanCityView.Lot { Rooms = lot.Rooms };
            foreach ((Detail detail, Part part, Mesh mesh) in lot.Meshes)
            {
                var go = new GameObject(detail == Detail.Always ? part.ToString() : $"{part} {detail}") { hideFlags = HideFlags.DontSave, layer = root.layer };
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = PlantMaterialFor(part) ?? MaterialFor(part);
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                // Ground catches shadows and throws none; fine things near by throw none of their own but the cloth and the timber.
                bool shades = part != Part.Water && part != Part.Grass && part != Part.Road
                    && (detail != Detail.Near || part == Part.Wood || part == Part.Marble || part == Part.Cloth || part == Part.ClothLight || part == Part.ClothOchre);
                renderer.shadowCastingMode = shades ? ShadowCastingMode.On : ShadowCastingMode.Off;
                drawn.Add((int)detail, renderer, mesh.bounds);
            }

            foreach ((Mesh mesh, Part part, Vector3 foot, Quaternion turn, float tall, bool mirror) in lot.Figures)
            {
                if (mesh == null)
                {
                    continue;
                }

                var go = new GameObject("Figure") { hideFlags = HideFlags.DontSave, layer = root.layer };
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = foot;
                go.transform.localRotation = turn;
                float s = tall / Mathf.Max(0.01f, mesh.bounds.max.y);
                go.transform.localScale = new Vector3(mirror ? -s : s, s, s);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = MaterialFor(part);
                drawn.Add((int)Detail.Always, renderer, new Bounds(foot + Vector3.up * tall * 0.5f, new Vector3(tall, tall, tall)));
            }

            foreach ((Vector3 at, float radius, bool light) in lot.Fires)
            {
                Transform fire = new GameObject("Hearth") { hideFlags = HideFlags.DontSave }.transform;
                fire.SetParent(root.transform, false);
                Flames.Fire(fire, at, radius, fireMaterial).gameObject.hideFlags = HideFlags.DontSave;
                if (light)
                {
                    Flames.Glow(fire, at + Vector3.up * 0.4f, radius).gameObject.hideFlags = HideFlags.DontSave;
                }

                drawn.Fires.Add((fire.gameObject, at));
            }

            foreach (List<RomanCityView.Box> boxes in new[] { lot.Rooms, lot.OnFoot })
            {
                foreach (RomanCityView.Box box in boxes)
                {
                    _limits.Close(_city.TransformPoint(box.Centre), _city.rotation * box.Turn, box.Size);
                }
            }

            Solid("Collision", lot.Collision, SurfaceKind.Stone);
            Solid("Earth", lot.Earth, SurfaceKind.Dirt);
            Solid("Unseen", lot.Unseen, SurfaceKind.Stone, unseen: true);
            _view.Take(drawn);

            void Solid(string called, Mesh mesh, SurfaceKind kind, bool unseen = false)
            {
                if (mesh == null)
                {
                    return;
                }

                var go = new GameObject(called) { hideFlags = HideFlags.DontSave, layer = root.layer };
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.AddComponent<Surface>().Kind = kind;
                if (unseen)
                {
                    go.AddComponent<InvisibleWall>();
                }
            }
        }

        private Material PlantMaterialFor(Part part) => part == Part.Leaves ? leavesMaterial : part == Part.Needles ? spruceMaterial : part == Part.Tufts ? tuftsMaterial : null;

        // ------------------------------------------------------------------ luck

        private float Next(float from, float to) => from + (float)_luck.NextDouble() * (to - from);

        private bool Chance(float of) => _luck.NextDouble() < of;

        private T Any<T>(params T[] of) => of[_luck.Next(of.Length)];
    }
}
