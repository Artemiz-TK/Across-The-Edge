using UnityEditor;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class BootstrapInitializer
{
    static BootstrapInitializer()
    {
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
    }
    
    private static void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
        switch (state)
        {
            case PlayModeStateChange.EnteredPlayMode:
                SceneManager.LoadScene("Boot");
                    break;
        }
    }
}