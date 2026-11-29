using UnityEditor;
using UnityEditor.SceneManagement;

namespace LavaGalli.EditorTools
{
    /// <summary>
    /// Pressing Play in the editor always starts the game from the MainMenu scene,
    /// whatever scene happens to be open. Toggle with Tools > Lava Galli > Always Play From Main Menu.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromMainMenu
    {
        const string ScenePath = "Assets/_Game/Scenes/MainMenu.unity";
        const string MenuPath = "Tools/Lava Galli/Always Play From Main Menu";
        const string PrefKey = "LavaGalli.PlayFromMainMenu";

        static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        static PlayFromMainMenu() => EditorApplication.delayCall += Apply;

        static void Apply()
        {
            EditorSceneManager.playModeStartScene = Enabled ? AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) : null;
        }

        [MenuItem(MenuPath, priority = 10)]
        static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
        }

        [MenuItem("Tools/Lava Galli/Play Level 1", priority = 30)] static void Play1() => PlayScene("L1_OldCity");
        [MenuItem("Tools/Lava Galli/Play Level 2", priority = 31)] static void Play2() => PlayScene("L2_CharminarBazaar");
        [MenuItem("Tools/Lava Galli/Play Level 3", priority = 32)] static void Play3() => PlayScene("L3_TankBundFlyover");

        /// <summary>Jump straight into one level (skips the menu). The next normal Play goes back to the menu.</summary>
        static void PlayScene(string scene)
        {
            if (EditorApplication.isPlaying) return;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>($"Assets/_Game/Scenes/{scene}.unity");
            EditorApplication.playModeStateChanged += RestoreAfterPlay;
            EditorApplication.isPlaying = true;
        }

        static void RestoreAfterPlay(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.playModeStateChanged -= RestoreAfterPlay;
            Apply();
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }
    }
}
