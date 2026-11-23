using UnityEditor;

namespace NetProto.EditorTools
{
    /// <summary>Debug helper for batch-mode smoke runs of the real runtime path.</summary>
    public static class SmokeTest
    {
        /// <summary>Opens the bootstrap scene and enters play mode.</summary>
        public static void PlayBootstrap()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Bootstrap.unity");
            EditorApplication.EnterPlaymode();
        }
    }
}
