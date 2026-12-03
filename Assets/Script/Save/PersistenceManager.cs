using System.Collections.Generic;
using UnityEngine;

public class PersistenceManager : MonoBehaviour
{
    public static PersistenceManager Instance { get; private set; }
    [Header("DEBUG")]
    [SerializeField] private bool resetTutorialAndDialogues;

    private SaveData data;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        LoadGame();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void ResetTutorialAndDialogues()
    {
        if (data == null) data = new SaveData();
        if (data.seenDialogues == null) data.seenDialogues = new List<string>();

        data.isTutorialCompleted = false;
        data.seenDialogues.Clear();
        SaveGame();

        Debug.Log("[PersistenceManager] Reset tutorial + dialogues");
    }


    public SaveData GetData() => data;

    /// <returns>true kalau data benar-benar tertulis ke disk.</returns>
    public bool SaveGame()
    {
        if (data == null) data = new SaveData();
        if (data.troopLevels == null) data.troopLevels = new Dictionary<string, int>();
        if (data.seenDialogues == null) data.seenDialogues = new List<string>();
        if (data.completedLevels == null) data.completedLevels = new List<int>();


        // Langsung simpan data yang ada di memori ke Disk
        // Tidak perlu CollectFromManagers() lagi karena data sudah di-update secara real-time
        return SaveSystem.SaveToDisk(data);
    }
    #if UNITY_EDITOR
    private void Update()
    {
        if (!GameDebugConfig.IsDebugAllowed || !resetTutorialAndDialogues) return;

        ResetTutorialAndDialogues();
        resetTutorialAndDialogues = false;

        // penting: reload scene biar DialogueManager/TutorialManager baca state baru dari awal
        UnityEngine.SceneManagement.SceneManager.LoadScene(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex
        );
    }
    #endif


    public void LoadGame()
    {
        SaveData loaded = SaveSystem.LoadFromDisk();
        if (loaded != null)
            data = loaded;
        else
        {
            // A failed reload preserves memory. Startup may use a temporary session,
            // but SaveSystem blocks writes until recovery or an explicit reset.
            if (data == null) data = new SaveData();
            Debug.LogError("[PersistenceManager] Save could not be loaded. Disk writes are blocked; existing files are preserved.");
        }
        EnsureData();
    }

    public bool ResetProgress()
    {
        EnsureData();
        var resetData = new SaveData
        {
            masterVolume = AudioManager.Instance != null ? AudioManager.Instance.GetMasterVolume() : data.masterVolume,
            musicVolume = AudioManager.Instance != null ? AudioManager.Instance.GetMusicVolume() : data.musicVolume,
            sfxVolume = AudioManager.Instance != null ? AudioManager.Instance.GetSFXVolume() : data.sfxVolume
        };

        // Commit first; recovery must never revive progress from before this reset.
        if (!SaveSystem.ResetProgressOnDisk(resetData)) return false;
        data = resetData;
        // Unity destroyed objects must use Unity's overloaded null check, not the null-conditional operator.
        if (GemManager.Instance != null) GemManager.Instance.ApplyProgressReset();
        if (TroopDatabase.Instance != null) TroopDatabase.Instance.RefreshAllTroops();
        if (ShopManager.Instance != null) ShopManager.Instance.ApplyProgressReset();
        Debug.Log("[PersistenceManager] Progress reset; audio settings retained.");
        return true;
    }

    private void EnsureData()
    {
        if (data == null) data = new SaveData();
        if (data.troopLevels == null) data.troopLevels = new Dictionary<string, int>();
        if (data.seenDialogues == null) data.seenDialogues = new List<string>();
        if (data.completedLevels == null) data.completedLevels = new List<int>();
    }


    // ❌ HAPUS method CollectFromManagers() sepenuhnya
    // ❌ HAPUS method ApplyToManagers() sepenuhnya

    // ========================================================================
    // HELPER METHODS (Memudahkan script lain akses data tanpa pegang SaveData langsung)
    // ========================================================================

    // 1. TROOP LEVEL
    public void SetTroopLevel(string troopId, int level)
    {
        data.troopLevels[troopId] = level;
    }

    public int GetTroopLevel(string troopId)
    {
        if (data.troopLevels.ContainsKey(troopId))
        {
            return data.troopLevels[troopId];
        }
        return 1; // Level default
    }

    public void SaveTroopLevel(string troopId, int newLevel)
    {
        SetTroopLevel(troopId, newLevel);
        SaveGame(); // Shortcut: Set lalu Save
        Debug.Log($"[Persistence] Saved Troop {troopId} to Level {newLevel}");
    }

    // 2. LEVEL PROGRESS
    public void SetMaxUnlockedLevel(int lvl)
    {
        data.maxUnlockedLevel = Mathf.Clamp(lvl, 1, 5);
    }

    // Mark a level as completed (so it can be selected in level select)
    public void MarkLevelCompleted(int levelNumber)
    {
        EnsureData();
        if (levelNumber >= 1 && levelNumber <= 5)
        {
            if (!data.completedLevels.Contains(levelNumber))
            {
                data.completedLevels.Add(levelNumber);
                SaveGame();
                Debug.Log($"[Persistence] Marked Level {levelNumber} as completed");
            }
        }
    }

    // Check if a level is completed
    public bool IsLevelCompleted(int levelNumber)
    {
        if (data == null || data.completedLevels == null)
            return false;
        return data.completedLevels.Contains(levelNumber);
    }

    // 3. AUDIO SETTINGS
    public void SaveAudioSettings(float master, float music, float sfx)
    {
        data.masterVolume = master;
        data.musicVolume = music;
        data.sfxVolume = sfx;
    }
    
    public float GetMasterVolume() => data.masterVolume;
    public float GetMusicVolume() => data.musicVolume;
    public float GetSFXVolume() => data.sfxVolume;

    // 4. TUTORIAL
    public bool IsTutorialCompleted() => data.isTutorialCompleted;

    public void SetTutorialCompleted(bool completed)
    {
        data.isTutorialCompleted = completed;
        SaveGame();
    }

    // 5. DIALOGUES (Termasuk Backstory)
    public bool HasSeenDialogue(string dialogueKey)
    {
        return data.seenDialogues.Contains(dialogueKey);
    }

    public void MarkDialogueSeen(string dialogueKey)
    {
        if (!data.seenDialogues.Contains(dialogueKey))
        {
            data.seenDialogues.Add(dialogueKey);
            SaveGame();
        }
    }

    public void ResetDialogueStatus(string dialogueKey)
    {
        if (data.seenDialogues.Contains(dialogueKey))
        {
            data.seenDialogues.Remove(dialogueKey);
            SaveGame();
        }
    }
}