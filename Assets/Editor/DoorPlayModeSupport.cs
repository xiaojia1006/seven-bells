using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Works with both fast Enter Play Mode and scripts recompiled during Play.
[InitializeOnLoad]
public static class DoorPlayModeSupport
{
    static DoorPlayModeSupport()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.delayCall += RepairRunningSession;
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode) RepairRunningSession();
    }

    static void RepairRunningSession()
    {
        if (!EditorApplication.isPlaying) return;
        DoorModelCatalog.ConfigureLoadedScenes();
        WriteDiagnostics();
    }

    [MenuItem("Tools/Doors/检查当前游戏交互状态")]
    public static void WriteDiagnostics()
    {
        var report = new StringBuilder();
        report.AppendLine("Playing=" + EditorApplication.isPlaying + " PlayModeOptions=" + EditorSettings.enterPlayModeOptions);
        report.AppendLine("Scenes=" + SceneManager.sceneCount);
        var doors = Object.FindObjectsByType<InteractiveDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        report.AppendLine("Doors=" + doors.Length);
        var players = Object.FindObjectsByType<PlayerDoorInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var player in players)
        {
            var capsule = player.GetComponent<CharacterController>();
            var nearest = capsule && capsule.enabled ? InteractiveDoor.FindNearest(capsule) : null;
            report.AppendLine("Player=" + player.name + " enabled=" + player.isActiveAndEnabled
                + " position=" + player.transform.position + " target=" + (nearest ? nearest.transform.position.ToString() : "none"));
        }
        Directory.CreateDirectory("Library/DoorValidation");
        File.WriteAllText("Library/DoorValidation/runtime.txt", report.ToString());
    }
}
