using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.App
{
    /// <summary>The game's scenes (in build order) and switching between them.</summary>
    public static class GameScenes
    {
        public const string MainMenu = "MainMenu";
        public const string Duel = "Duel_Colosseum";
        public const string Training = "M0_Arena";
        public const string Studio = "AnimationStudio";
        public const string DuelVikingTown = "Duel_VikingTown";
        public const string ExploreVikingTown = "Explore_VikingTown";

        public static void Load(string scene)
        {
            GamePause.Reset();
            SceneManager.LoadScene(scene);
        }

        public static void ToMainMenu()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Load(MainMenu);
        }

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
