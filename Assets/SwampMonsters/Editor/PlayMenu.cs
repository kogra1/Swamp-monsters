using UnityEditor;
using UnityEditor.SceneManagement;

namespace SwampMonsters.Editing
{
    static class PlayMenu
    {
        const string Scene = "Assets/SwampMonsters/Scenes/Swamp.unity";

        [MenuItem("Swamp Monsters/Play")]
        static void Play()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Scene);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Swamp Monsters/Play", true)]
        static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("Swamp Monsters/Open scene")]
        static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(Scene);
        }

        [MenuItem("Swamp Monsters/Open scene", true)]
        static bool CanOpen() => CanPlay();
    }
}
