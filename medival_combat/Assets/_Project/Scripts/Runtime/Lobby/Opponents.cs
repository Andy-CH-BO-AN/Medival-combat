using MedievalCombat.App;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// Builds who there is to fight: the line of everybody in the roster at the far side of the sand,
    /// with a black figure at its end for a random one, and in front of it the man picked, where the
    /// duel will put him, with the torches beside him.
    /// </summary>
    public static class Opponents
    {
        private const float LineZ = 13f, Apart = 0.62f;
        /// <summary>
        /// Where the line has gaps, so that from the start nobody is hidden: behind the challenger and
        /// behind the torches. To the right it ends clear of the gong, to the left of the weapon rack.
        /// </summary>
        private const float RightOfHim = 0.9f, LeftOfHim = -0.9f, LeftOfTorches = -3.6f;
        private const int RightCount = 6, BetweenCount = 2;
        /// <summary>Where the duel puts the opponent.</summary>
        public static readonly Vector3 ChallengerPlace = new Vector3(0f, 0f, 9f);
        private static readonly Vector3 TorchesPlace = new Vector3(-2.2f, 0f, 8.7f);

        public static Challenger Build(Transform parent, Picks picks, GameObject fighterPrefab, PropMaterials materials)
        {
            for (int i = 0; i <= picks.Soldiers.Count; i++)
            {
                int look = i < picks.Soldiers.Count ? i : FighterPick.Random;
                var man = Stand<LineUpMan>(parent, look < 0 ? "Stranger" : picks.Soldiers.Name(look), new Vector3(LineX(i, picks.Soldiers.Count + 1), 0f, LineZ));
                Figure(picks.Soldiers, look, man.transform, materials.Shadow, i);
                Props.Solid(man.gameObject, new Vector3(0f, 0.9f, 0f), new Vector3(0.5f, 1.8f, 0.4f), SurfaceKind.Straw);
                man.Configure(picks, look);
            }

            var torches = Stand<Torches>(parent, "Torches", TorchesPlace);
            torches.Build(materials);

            var challenger = Stand<Challenger>(parent, "Challenger", ChallengerPlace);
            GameObject stranger = Figure(picks.Soldiers, FighterPick.Random, challenger.transform, materials.Shadow, 0);
            Props.Solid(stranger, new Vector3(0f, 0.9f, 0f), new Vector3(0.5f, 1.8f, 0.4f), SurfaceKind.Straw);
            challenger.Configure(picks, fighterPrefab, stranger);
            return challenger;
        }

        /// <summary>Where the man with this number stands, from left to right.</summary>
        public static float LineX(int number, int count)
        {
            int fromRight = count - 1 - number;
            if (fromRight < RightCount)
            {
                return RightOfHim + (RightCount - 1 - fromRight) * Apart;
            }

            fromRight -= RightCount;
            return fromRight < BetweenCount ? LeftOfHim - fromRight * Apart : LeftOfTorches - (fromRight - BetweenCount) * Apart;
        }

        private static T Stand<T>(Transform parent, string name, Vector3 at) where T : Spot
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.ProjectOnPlane(ArenaLobby.StartPlace - at, Vector3.up)));
            return go.AddComponent<T>();
        }

        /// <summary>A soldier's body without anything in his hands; one nobody knows is all black.</summary>
        private static GameObject Figure(SoldierRoster soldiers, int look, Transform parent, Material shadow, int number)
        {
            GameObject figure = Display.Copy(soldiers.Prefabs[Mathf.Max(0, look)], parent);
            foreach (Animator animator in figure.GetComponentsInChildren<Animator>())
            {
                animator.applyRootMotion = false;
                animator.keepAnimatorStateOnDisable = true;
                animator.Update(number * 0.37f); // they do not breathe as one
                animator.cullingMode = AnimatorCullingMode.CullCompletely;
            }

            if (look < 0)
            {
                foreach (Renderer renderer in figure.GetComponentsInChildren<Renderer>())
                {
                    var black = new Material[renderer.sharedMaterials.Length];
                    System.Array.Fill(black, shadow);
                    renderer.sharedMaterials = black;
                }
            }

            return figure;
        }
    }
}
