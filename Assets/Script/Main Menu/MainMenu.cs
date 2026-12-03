using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class MainMenu : MonoBehaviour
{
    [Header("Backstory Content")]
    [Tooltip("Each paragraph will be displayed one at a time")]
    [SerializeField] private string[] backstoryParagraphs = new string[] {
        "Long ago, the world was in chaos as wild monsters roamed freely, destroying everything in their path.",
        
        "A group of wise summoners discovered an ancient magic—the power to merge creatures, creating stronger beings from weaker ones.",
        
        "For generations, summoners used this gift to protect humanity, building great towers as bastions of civilization.",
        
        "But now, the Shadow King has risen from the forgotten depths, commanding an army of corrupted monsters.",
        
        "He seeks to destroy the summoner towers and plunge the world into eternal darkness.",
        
        "You are the last summoner chosen by the Ancient Spirits. Only you possess the gift to merge monsters and command them in battle.",
        
        "The fate of the world rests on your shoulders."
    };

    [Header("Typing Animation Settings")]
    [SerializeField] private float typingSpeed = 0.05f;
    [SerializeField] private KeyCode advanceKey = KeyCode.Space;

    [Header("Testing")]
    [Tooltip("Check this to ALWAYS show backstory (for testing only)")]
    [SerializeField] private bool alwaysShowBackstory = false;

    [Header("UI References")]
    [Tooltip("The main menu buttons (Play, Option, Quit)")]
    public GameObject mainMenuButtons;

    [Tooltip("The options menu panel")]
    public GameObject upgradeButton; // awalnya optionsMenu;

    [Tooltip("The back button")]
    public GameObject backButton;

    [Header("Backstory UI")]
    [Tooltip("The backstory panel")]
    public GameObject backstoryPanel;

    [Tooltip("Backstory title text")]
    public TMPro.TextMeshProUGUI backstoryTitle;

    [Tooltip("Backstory content text")]
    public TMPro.TextMeshProUGUI backstoryText;

    [Tooltip("Continue button to proceed to level select")]
    public UnityEngine.UI.Button continueButton;

    [Tooltip("'Press SPACE to continue' panel - will hide on last paragraph")]
    public GameObject pressSpacePanel;

    [Tooltip("Optional: Instruction text inside the panel")]
    public TMPro.TextMeshProUGUI instructionText;

    [Header("Confirm Quit UI")]
[SerializeField] private GameObject confirmQuitPanel;


    // Internal state
    private int currentParagraphIndex = 0;
    private bool isTyping = false;
    private bool canAdvance = false;
    private Coroutine typingCoroutine;

    private void Start()
    {
        // Show main menu, hide options and back button at start
        ShowMainMenu();

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayBGM(AudioManager.BGMMode.MainMenu, restartIfSame: false);
        }

        // Set up backstory continue button
        if (continueButton != null)
        {
            continueButton.onClick.AddListener(ContinueToLevelSelect);
            continueButton.gameObject.SetActive(false); // Hide initially
        }

        // Hide backstory panel initially
        if (backstoryPanel != null)
        {
            backstoryPanel.SetActive(false);
        }

        // Hide press space panel initially
        if (pressSpacePanel != null)
        {
            pressSpacePanel.SetActive(false);
        }

        // DEBUG: Check backstory status
        bool hasSeenBackstory = false;
        if (PersistenceManager.Instance != null)
        {
            // Kita anggap "Backstory" sebagai salah satu dialog yang sudah dilihat
            hasSeenBackstory = PersistenceManager.Instance.HasSeenDialogue("Backstory");
        }
        Debug.Log($"[MainMenu] 🎬 Backstory Status: HasSeenBackstory = {hasSeenBackstory}, AlwaysShow = {alwaysShowBackstory}");
        
    }

    private void Update()
    {
        // Only allow advancing when backstory is active
        if (backstoryPanel != null && backstoryPanel.activeSelf)
        {
            if (Input.GetKeyDown(advanceKey))
            {
                HandleAdvanceInput();
            }
        }

        // Developer shortcuts: Ctrl+Shift+F8 (backstory), Ctrl+Shift+F9 (progress).
        if (GameDebugConfig.DebugShortcutPressed(KeyCode.F8))
        {
            ResetBackstoryWithFeedback();
        }

        if (GameDebugConfig.DebugShortcutPressed(KeyCode.F9))
        {
            ResetAllProgressWithFeedback();
        }
    }

    public void PlayGame()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayButtonClick();


        // Check if this is the first time playing (or testing mode)
        bool hasSeenBackstory = false;
        if (PersistenceManager.Instance != null)
        {
            hasSeenBackstory = PersistenceManager.Instance.HasSeenDialogue("Backstory");
        }

        Debug.Log($"[MainMenu] 🎮 PlayGame called - HasSeenBackstory: {hasSeenBackstory}, AlwaysShow: {alwaysShowBackstory}");

        if (!hasSeenBackstory || alwaysShowBackstory)
        {
            // First time playing OR testing mode - show backstory
            Debug.Log("[MainMenu] ✅ Showing backstory");
            ShowBackstory();
        }
        else
        {
            // Already seen backstory - go directly to level select
            Debug.Log("[MainMenu] ⏭️  Skipping backstory, going to level select");
            LoadLevelSelect();
        }
    }

    private void ShowBackstory()
    {
        Debug.Log("[MainMenu] 🎬 ShowBackstory called - Setting up UI...");

        // Check if backstory panel exists
        if (backstoryPanel == null)
        {
            Debug.LogError("[MainMenu] ❌ CRITICAL: backstoryPanel is NULL! Assign it in Inspector!");
            LoadLevelSelect();
            return;
        }

        // Check if backstory text exists
        if (backstoryText == null)
        {
            Debug.LogError("[MainMenu] ❌ CRITICAL: backstoryText is NULL! Assign it in Inspector!");
            LoadLevelSelect();
            return;
        }

        // Hide main menu
        if (mainMenuButtons != null)
        {
            mainMenuButtons.SetActive(false);
            Debug.Log("[MainMenu] ✅ Main menu hidden");
        }

        // Show backstory panel
        backstoryPanel.SetActive(true);

        // 🔥 CLEAR UI SELECTION SO SPACE WON'T CLICK BUTTONS
        UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);

        Debug.Log($"[MainMenu] ✅ Backstory panel activated! Active: {backstoryPanel.activeSelf}");

        if (backstoryTitle != null)
            backstoryTitle.text = "The Ancient Pact";

        // Reset state
        currentParagraphIndex = 0;
        
        // Hide continue button
        if (continueButton != null)
        {
            continueButton.gameObject.SetActive(false);
            Debug.Log("[MainMenu] ✅ Continue button hidden");
        }

        // Show press space panel
        if (pressSpacePanel != null)
        {
            pressSpacePanel.SetActive(true);
            Debug.Log("[MainMenu] ✅ Press SPACE panel shown");
            
            // Set instruction text if available
            if (instructionText != null)
            {
                instructionText.text = "Press SPACE to continue...";
            }
        }
        else
        {
            Debug.LogWarning("[MainMenu] ⚠️ pressSpacePanel is NULL - assign it in Inspector for better UX");
        }

        // Mark as seen (only if not in testing mode)
        if (!alwaysShowBackstory)
        {
            if (PersistenceManager.Instance != null)
            {
                PersistenceManager.Instance.MarkDialogueSeen("Backstory");
            }
            Debug.Log("[MainMenu] 💾 Backstory marked as seen");
        }

        // Start typing the first paragraph
        StartTypingParagraph(currentParagraphIndex);
    }

    private void StartTypingParagraph(int index)
    {
        if (index < 0 || index >= backstoryParagraphs.Length)
        {
            Debug.LogError($"[MainMenu] ❌ Invalid paragraph index: {index}");
            return;
        }

        // Stop any existing typing
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
        }

        // Reset state
        isTyping = true;
        canAdvance = false;

        // Start typing animation
        typingCoroutine = StartCoroutine(TypeText(backstoryParagraphs[index]));

        Debug.Log($"[MainMenu] ⌨️  Typing paragraph {index + 1}/{backstoryParagraphs.Length}");
    }

    private IEnumerator TypeText(string text)
    {
        if (backstoryText == null)
        {
            Debug.LogError("[MainMenu] ❌ Backstory text component is null!");
            yield break;
        }

        backstoryText.text = "";

        foreach (char letter in text.ToCharArray())
        {
            backstoryText.text += letter;
            yield return new WaitForSeconds(typingSpeed);
        }

        // Typing complete
        isTyping = false;
        canAdvance = true;

        Debug.Log($"[MainMenu] ✅ Paragraph {currentParagraphIndex + 1} typing complete");

        // Check if this is the last paragraph
        if (currentParagraphIndex >= backstoryParagraphs.Length - 1)
        {
            ShowContinueButton();
        }
    }

    private void HandleAdvanceInput()
    {
        if (isTyping)
        {
            // Skip typing animation - show full text immediately
            if (typingCoroutine != null)
            {
                StopCoroutine(typingCoroutine);
            }

            if (backstoryText != null && currentParagraphIndex < backstoryParagraphs.Length)
            {
                backstoryText.text = backstoryParagraphs[currentParagraphIndex];
            }

            isTyping = false;
            canAdvance = true;

            Debug.Log($"[MainMenu] ⏭️  Typing skipped for paragraph {currentParagraphIndex + 1}");

            // Check if this was the last paragraph
            if (currentParagraphIndex >= backstoryParagraphs.Length - 1)
            {
                ShowContinueButton();
            }
        }
        else if (canAdvance)
        {
            // Move to next paragraph
            AdvanceToNextParagraph();
        }
    }

    private void AdvanceToNextParagraph()
    {
        currentParagraphIndex++;

        if (currentParagraphIndex < backstoryParagraphs.Length)
        {
            // Type the next paragraph
            Debug.Log($"[MainMenu] ➡️  Advancing to paragraph {currentParagraphIndex + 1}");
            StartTypingParagraph(currentParagraphIndex);
        }
        else
        {
            // All paragraphs shown
            Debug.Log("[MainMenu] 🏁 All backstory paragraphs displayed");
            ShowContinueButton();
        }
    }

    private void ShowContinueButton()
    {
        Debug.Log("[MainMenu] 🎬 Last paragraph reached - showing continue button");

        // Hide press space panel (this is the key change!)
        if (pressSpacePanel != null)
        {
            pressSpacePanel.SetActive(false);
            Debug.Log("[MainMenu] ✅ Press SPACE panel hidden");
        }

        // Show continue button
        if (continueButton != null)
        {
            continueButton.gameObject.SetActive(true);
            Debug.Log("[MainMenu] ✅ Continue button shown");
        }

        canAdvance = false; // Disable space bar advancement
    }

    private void ContinueToLevelSelect()
    {
        Debug.Log("[MainMenu] 🚀 Player dismissed backstory, loading level select");
        
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayButtonClick();

        LoadLevelSelect();
    }

    private void LoadLevelSelect()
    {
        SceneManager.LoadScene("LevelSelect");
    }

    

    
    public void ShowOptions()
    {   
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayButtonClick();

        // Hide main menu buttons
        if (mainMenuButtons != null)
            mainMenuButtons.SetActive(false);

        if (upgradeButton != null)
            upgradeButton.SetActive(true);
        /*
        // Show options menu
        if (optionsMenu != null) 
            optionsMenu.SetActive(true);
        */

        // Show back button
        if (backButton != null) 
            backButton.SetActive(true);
    }
    
    public void ShowMainMenu()
    {
        if (mainMenuButtons != null)
            mainMenuButtons.SetActive(true);

        // jangan matiin tombol upgrade/quit lewat variabel lain
        // karena mereka sudah bagian dari mainMenuButtons

        if (backstoryPanel != null)
            backstoryPanel.SetActive(false);

        if (pressSpacePanel != null)
            pressSpacePanel.SetActive(false);
    }


    /*
    public void ShowMainMenu()
    {
        // Show main menu buttons
        if (mainMenuButtons != null)
            mainMenuButtons.SetActive(true);

        // Hide options menu
        if (optionsMenu != null) 
            optionsMenu.SetActive(false);

        // Hide back button
        if (backButton != null) 
            backButton.SetActive(false);

        // Hide backstory panel
        if (backstoryPanel != null)
            backstoryPanel.SetActive(false);

        // Hide press space panel
        if (pressSpacePanel != null)
            pressSpacePanel.SetActive(false);
    }
    */
    

    public void QuitGame()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayButtonClick();

        // Hide main menu buttons
        if (mainMenuButtons != null)
            mainMenuButtons.SetActive(false);

        // Show confirm quit panel
        if (confirmQuitPanel != null)
            confirmQuitPanel.SetActive(true);
    }

    
    public void GoToShop()
    {
        SceneManager.LoadScene("Shop");
    }


    // ═══════════════════════════════════════════════════════
    // RESET FUNCTIONS
    // ═══════════════════════════════════════════════════════

    /// <summary>
    /// Resets only the backstory flag (player will see backstory again)
    /// </summary>
    [ContextMenu("Reset Backstory Only")]
    public void ResetBackstorySeen()
    {
        if (!GameDebugConfig.IsDebugAllowed) return;
        if (PersistenceManager.Instance != null)
        {
            PersistenceManager.Instance.ResetDialogueStatus("Backstory");
        }
        Debug.Log("[MainMenu] 🔄 Backstory flag reset!");
    }

    /// <summary>
    /// Resets backstory with UI feedback
    /// </summary>
    public void ResetBackstoryWithFeedback()
    {
        if (!GameDebugConfig.IsDebugAllowed) return;
        ResetBackstorySeen();
        
        if (AudioManager.Instance != null && AudioManager.Instance.upgradeSFX != null)
            AudioManager.Instance.PlaySFX(AudioManager.Instance.upgradeSFX);
        
        Debug.Log("[MainMenu] ✅ Backstory will play again next time you press Play!");
        
        // Optional: Show a temporary message to the player
        StartCoroutine(ShowTemporaryMessage("Backstory Reset!", 2f));
    }

    /// <summary>
    /// Resets ALL player progress (backstory, tutorial, levels, etc.)
    /// </summary>
    [ContextMenu("Reset ALL Progress")]

    private void ResetAllProgress()
    {
        TryResetAllProgress();
    }

    private bool TryResetAllProgress()
    {
        if (!GameDebugConfig.IsDebugAllowed || PersistenceManager.Instance == null)
            return false;

        return PersistenceManager.Instance.ResetProgress();
    }

    /*
    public void ResetAllProgress()
    {
        if (PersistenceManager.Instance == null || PersistenceManager.Instance.GetData() == null)
        {
            Debug.LogWarning("[MainMenu] PersistenceManager belum ready, reset dibatalkan.");
            return;
        }

        var data = PersistenceManager.Instance.GetData();

        // ===== RESET PROGRESS LEVEL =====
        data.maxUnlockedLevel = 1;              // balik ke level 1 saja
        data.isTutorialCompleted = false;
        data.seenDialogues?.Clear();

        // ===== RESET GEM =====
        data.totalGem = 0;                      // sesuai GemManager (SaveData.totalGem)
        // Reset runtime juga biar UI langsung ke-update
        if (GemManager.Instance != null)
        {
            GemManager.Instance.totalGem = 0;
            GemManager.Instance.levelGem = 0;
        }

        // ===== RESET UPGRADE / LEVEL TROOP =====
        // Paling aman: set semua troop level di save jadi 1
        // Ambil sumber list troop dari TroopDatabase (kalau ada), fallback ke ShopManager
        if (TroopDatabase.Instance != null && TroopDatabase.Instance.allTroops != null)
        {
            foreach (var t in TroopDatabase.Instance.allTroops)
            {
                if (t == null) continue;
                PersistenceManager.Instance.SetTroopLevel(t.id, 1);
            }
        }
        else if (ShopManager.Instance != null && ShopManager.Instance.shopTroops != null)
        {
            foreach (var t in ShopManager.Instance.shopTroops)
            {
                if (t == null) continue;
                PersistenceManager.Instance.SetTroopLevel(t.id, 1);
            }
        }

        // Save sekali di akhir
        PersistenceManager.Instance.SaveGame();

        // Refresh UI shop kalau lagi kebuka
        if (ShopManager.Instance != null)
        {
            ShopManager.Instance.ResetAllTroops(); // reset instance yang lagi di memory
            ShopManager.Instance.ShowAllTroops();  // refresh list
        }

        Debug.Log("[MainMenu] Reset ALL: gems=0, maxUnlockedLevel=1, all troop levels=1");
    }
    */
    /*
    public void ResetAllProgress()
    {
        if (PersistenceManager.Instance != null)
        {
            // Ambil data langsung untuk dimodifikasi
            SaveData data = PersistenceManager.Instance.GetData();

            // 1. Reset Level
            data.maxUnlockedLevel = 1;

            // 2. Reset Tutorial
            data.isTutorialCompleted = false;

            // 3. Reset Dialogues & Backstory
            // (Kita clear list-nya, otomatis "Backstory" dan semua dialog level hilang)
            data.seenDialogues.Clear();

            // 4. Reset Troops Level (Opsional, kalau mau reset level pasukan juga)
            // data.troopLevels.Clear(); 

            // Simpan perubahan
            PersistenceManager.Instance.SaveGame();
        }
        Debug.Log("[MainMenu] 🔄 ALL progress reset!");
    }
    */


    /// <summary>
    /// Resets all progress with UI feedback
    /// </summary>
    public void ResetAllProgressWithFeedback()
    {
        if (!TryResetAllProgress()) return;

        Debug.Log("[MainMenu] ✅ ALL progress reset! Game will restart from the beginning.");
        
        // Optional: Show a temporary message to the player
        StartCoroutine(ShowTemporaryMessage("All Progress Reset!", 3f));
    }

    /// <summary>
    /// Shows a temporary message on screen (optional helper)
    /// </summary>
    private IEnumerator ShowTemporaryMessage(string message, float duration)
    {
        // This is a simple console log version
        // You can replace this with actual UI if you want
        Debug.Log($"[MainMenu] 💬 {message}");
        yield return new WaitForSeconds(duration);
    }

    // Called when player presses YES
public void ConfirmQuitYes()
{
    if (AudioManager.Instance != null)
        AudioManager.Instance.PlayButtonClick();

    // GameManager memveto Application.Quit (wantsToQuit) kalau belum dikonfirmasi.
    // Tombol Yes di sini adalah konfirmasinya, jadi beri tahu GameManager dulu.
    if (GameManager.Instance != null)
        GameManager.Instance.MarkQuitConfirmed();
    Time.timeScale = 1f;

    Application.Quit();

    // For testing in Editor
    #if UNITY_EDITOR
    UnityEditor.EditorApplication.isPlaying = false;
    #endif
}

// Called when player presses NO
public void ConfirmQuitNo()
{
    if (AudioManager.Instance != null)
        AudioManager.Instance.PlayButtonClick();

    // Hide confirm quit panel
    if (confirmQuitPanel != null)
        confirmQuitPanel.SetActive(false);

    // Panel ini juga bisa dibuka lewat Escape / tombol close window (GameManager.ShowConfirmQuit
    // men-set timeScale = 0). Main menu tidak pernah di-pause, jadi kembalikan ke normal.
    Time.timeScale = 1f;

    // Show main menu again
    if (mainMenuButtons != null)
        mainMenuButtons.SetActive(true);
}

}