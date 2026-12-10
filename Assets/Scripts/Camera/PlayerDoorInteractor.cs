using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class PlayerDoorInteractor : MonoBehaviour
{
    CharacterController character;
    InteractiveDoor target;
    GUIStyle promptStyle;

    void Awake() { character = GetComponent<CharacterController>(); }

    void Update()
    {
        target = null;
        if (FantasyKingdom.Quests.QuestJournal.IsAnyModalOpen) return;
        if (!character) character = GetComponent<CharacterController>();
        if (!character || !character.enabled || Time.timeScale <= 0f) return;
        target = InteractiveDoor.FindNearest(character);
        bool pressed = false;
#if ENABLE_INPUT_SYSTEM
        pressed = Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        pressed = Input.GetKeyDown(KeyCode.F);
#endif
        if (pressed && target) target.Toggle();
    }

    void OnDisable() { target = null; }

    void OnGUI()
    {
        if (!target || !character || !character.enabled || Time.timeScale <= 0f) return;
        if (promptStyle == null)
            promptStyle = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect((Screen.width - 220f) * 0.5f, Screen.height * 0.78f, 220f, 44f),
            target.IsOpen ? "[F] 关门" : "[F] 开门", promptStyle);
    }
}

