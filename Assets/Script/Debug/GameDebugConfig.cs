using UnityEngine;

public class GameDebugConfig : MonoBehaviour
{
    public static GameDebugConfig Instance;

    [Header("🔧 DEBUGGING CONTROL")]
    [Tooltip("Check this to enable the debug features below")]
    public bool enableDebugging = false; 

    [Header("Sub-Options (Only active if enableDebugging = YES)")]
    public bool skipDialogue = false;
    public bool skipTutorial = false;

    [Header("Progress Debug")]
    public bool unlockAllLevels = false;

    [Header("Economy Debug")]
    public bool giveDebugGem = false; // for shop
    public int debugGemAmount = 500000;

    [Header("Drop Debug")]
    public bool forceGemDrop100 = false;

    // Release players never enable developer features, even if a prefab was left enabled.
    public static bool IsDebugAllowed
    {
        get
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return Instance != null && Instance.enableDebugging;
#else
            return false;
#endif
        }
    }

    private static readonly System.Collections.Generic.Dictionary<KeyCode, int> shortcutFrames =
        new System.Collections.Generic.Dictionary<KeyCode, int>();

    public static bool DebugShortcutPressed(KeyCode key)
    {
        if (!IsDebugAllowed ||
            !(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) ||
            !(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ||
            !Input.GetKeyDown(key)) return false;

        // More than one menu component can observe the same input frame.
        int frame;
        if (shortcutFrames.TryGetValue(key, out frame) && frame == Time.frameCount)
            return false;
        shortcutFrames[key] = Time.frameCount;
        return true;
    }

    public bool ShouldGiveDebugGem() => IsDebugAllowed && giveDebugGem;
    public bool ShouldUnlockAllLevels() => IsDebugAllowed && unlockAllLevels;
    public bool ShouldForceGemDrop100() => IsDebugAllowed && forceGemDrop100;

    private void Awake()
    {
        Debug.Log("[GameDebugConfig] Awake called on: " + gameObject.name);

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject); // 🔥 INI YANG KURANG
    }


    // Helper functions biar kodingan di script lain rapi
    public bool ShouldSkipDialogue() => IsDebugAllowed && skipDialogue;
    public bool ShouldSkipTutorial() => IsDebugAllowed && skipTutorial;
}