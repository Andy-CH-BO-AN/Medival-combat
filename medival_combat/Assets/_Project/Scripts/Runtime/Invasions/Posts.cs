using System.Collections.Generic;
using MedievalCombat.Arena;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Invasions
{
    /// <summary>A place in the Roman city that the player may choose to hold.</summary>
    public sealed class Post
    {
        /// <summary>What the save file calls it; it never changes.</summary>
        public readonly string Id;
        public readonly string Name, Says;
        /// <summary>The gate that is attacked nearest to it: every other band of riders that comes by it goes on to him.</summary>
        public readonly int Gate;
        /// <summary>Where he stands at the start, on the ground or a floor, and the way he looks.</summary>
        public readonly Vector3 Place, Facing;
        /// <summary>The nearest place before it that a rider gets to.</summary>
        public readonly Vector3 Before;

        public Post(string id, string name, string says, int gate, Vector3 place, Vector3 facing, Vector3 before)
        {
            (Id, Name, Says, Gate) = (id, name, says, gate);
            (Place, Facing, Before) = (place, facing.normalized, before);
        }

        /// <summary>No horse gets to it: they have to get off before it.</summary>
        public bool OnFoot => !IsGate && Id != "arena";

        /// <summary>One of the two gates that are attacked; the player picks them from a page of their own.</summary>
        public bool IsGate => Id.StartsWith("gate", System.StringComparison.Ordinal);
    }

    /// <summary>All the <see cref="Post"/>s, taken from the plan of the city.</summary>
    public static class Posts
    {
        /// <summary>The other three gates are shut now, but somebody may have held them before that: their names on the stone.</summary>
        private static readonly Dictionary<string, string> Gates = new Dictionary<string, string>
        {
            { "gate_ne", "東北門" }, { "gate_nw", "西北門" }, { "gate_sw", "西南門" }, { "gate_s", "南門" }, { "gate_se", "東南門" },
        };

        private static List<Post> _all;
        public static IReadOnlyList<Post> All => _all ??= Find();

        /// <summary>The ids of all places there are records of: those one may hold, and after them those one could hold once.</summary>
        public static IEnumerable<string> OnTheStone
        {
            get
            {
                foreach (Post post in All)
                {
                    yield return post.Id;
                }

                foreach (string gate in Gates.Keys)
                {
                    if (Of(gate) == null)
                    {
                        yield return gate;
                    }
                }
            }
        }

        /// <summary>What a place is called that is or was one to hold; its id if there never was one.</summary>
        public static string NameOf(string id) => Gates.TryGetValue(id, out string gate) ? gate : Of(id)?.Name ?? id;

        /// <summary>Null: there is no such place to hold (any more).</summary>
        public static Post Of(string id)
        {
            foreach (Post post in All)
            {
                if (post.Id == id)
                {
                    return post;
                }
            }

            return null;
        }

        private static List<Post> Find()
        {
            string[] ids = { "gate_ne", "gate_nw" };
            var all = new List<Post>();
            for (int gate = 0; gate < InvasionRoads.Gates; gate++)
            {
                float theta = C.MainStreets[gate].Theta;
                Vector3 inside = L.Point(theta, C.WallD - 8f);
                string says = C.MainStreets[gate].Width > 10f ? "一條大路，兩旁各一條小門" : "只有一個門洞";
                all.Add(new Post(ids[gate], NameOf(ids[gate]), says, gate, inside, L.Normal(theta), inside));
            }

            Vector3 wall = Colosseum.OnTheWall(0, 0.7f);
            C.Locate(wall.x, wall.z, out float at, out _);
            all.Add(new Post("wall", "城牆", "東北門旁的走道，雲梯會架過來，你帶十個弓手", 0, wall, L.Normal(at), L.Point(at, C.WallD - 6f)));

            Vector3 temple = Colosseum.TempleFoot;
            all.Add(new Post("temple", "大神廟", "台階上只有一扇門", 1, temple + new Vector3(0f, Colosseum.TempleFloor, 11.5f), Vector3.back, temple + Vector3.back * 5f));

            Vector3 basilica = Colosseum.BasilicaMiddle;
            float half = Colosseum.BasilicaWide * 0.5f;
            all.Add(new Post("basilica", "會堂", "九個拱門都是開的，最難守", 0, basilica + new Vector3(2.6f - half, 0.45f, 0f), Vector3.left, basilica + Vector3.left * (half + 6f)));

            foreach (C.Block block in C.Blocks)
            {
                if (block.Kind == C.BlockKind.Baths)
                {
                    Vector3 front = (block.Corners[0] + block.Corners[1]) * 0.5f, into = (block.Middle - front).normalized;
                    all.Add(new Post("baths", "浴場", "一個門口，裡面沒有別的出路", 0, front + into * 4.6f + Vector3.up * 0.32f, -into, front - into * 3f));
                }
            }

            float tunnel = L.ExitTunnelDegrees[0] * Mathf.Deg2Rad;
            all.Add(new Post("arena", "競技場入口", "東隧道，他們也會從西邊那條進來", 0, L.Point(tunnel, L.OuterD - 3f), L.Normal(tunnel), L.Point(tunnel, L.OuterD + 6f)));
            return all;
        }
    }
}
