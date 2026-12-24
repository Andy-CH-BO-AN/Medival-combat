using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.App
{
    /// <summary>The game's scenes (in build order) and switching between them.</summary>
    public static class GameScenes
    {
        /// <summary>Where the game starts: you stand in the arena and pick by hand.</summary>
        public const string MainMenu = "MainMenu";
        public const string Duel = "Duel_Colosseum";
        /// <summary>The duel on the open field, 400 × 400 m of grassland.</summary>
        public const string FieldDuel = "Duel_Grassland";
        public const string DuelTown = "Duel_MedievalTown";
        /// <summary>The old walled yard, kept for tests and animation shots. The player no longer enters it.</summary>
        public const string Training = "M0_Arena";
        /// <summary>The grassland training ground the player enters, on foot or mounted.</summary>
        public const string FieldTraining = "Training_Grassland";
        public const string Studio = "AnimationStudio";
        public const string TownExplore = "MedievalTown";
        public const string DuelVikingTown = "Duel_VikingTown";
        public const string ExploreVikingTown = "Explore_VikingTown";
        public const string DuelFortress = "Duel_Fortress";
        public const string ExploreFortress = "Explore_Fortress";

        public static void Load(string scene)
        {
            GamePause.Reset();
            SceneManager.LoadScene(scene);
        }

        /// <summary>Back to where the game starts: the arena with the racks and the gong.</summary>
        public static void ToMainMenu() => Blink.Into(MainMenu);

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
