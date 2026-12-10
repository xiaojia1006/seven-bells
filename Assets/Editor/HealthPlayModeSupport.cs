using UnityEditor;
using FantasyKingdom.Health;

[InitializeOnLoad]
public static class HealthPlayModeSupport
{
    static HealthPlayModeSupport()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) PlayerHealthBootstrap.Install();
        };
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlaying) PlayerHealthBootstrap.Install();
        };
    }
}
