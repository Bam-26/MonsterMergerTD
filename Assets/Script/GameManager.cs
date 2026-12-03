using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public enum GameLevel
{
    Level1 = 1,
    Level2 = 2,
    Level3 = 3,
    Level4 = 4,
    Level5 = 5
}

public class GameManager : MonoBehaviour
{
    // Singleton, supaya bisa diakses dari mana saja lewat GameManager.Instance
    public static GameManager Instance { get; private set; }

    [Header("Game Progress / Difficulty")]
    [Tooltip("1 = easiest, 5 = hardest")]
    public GameLevel currentLevel = GameLevel.Level1;

    [Header("Tower Reference")]
    public Tower playerTower;
    public Tower aiTower;

    [Header("Game Over UI")]
    public GameObject gameOverPanel;
    public TextMeshProUGUI gameOverText;
    //public Text gameOverText;

    [Header("Speed Control")]
    [SerializeField] private KeyCode fastForwardKey = KeyCode.F;
    [SerializeField] private float normalSpeed = 1f;
    [SerializeField] private float fastForwardSpeed = 2f;

    [Header("Confirm Quit UI")]
    [SerializeField] private GameObject confirmQuitPanel;

    private bool quitConfirmed = false;
    private float previousTimeScale = 1f;


    private bool isGameOver = false;
    private bool isFastForward = false;

    private void Awake()
    {
        //Debug.Log($"[GameManager] Awake called for {gameObject.name} in scene {gameObject.scene.name} (buildIndex: {gameObject.scene.buildIndex}). Current Instance: {Instance}");

        // Setup Singleton with scene-aware logic
        if (Instance != null && Instance != this)
        {
            // If we're in a game scene and there's already a persistent instance, destroy this one
            // The persistent instance will get updated via OnSceneLoaded
            if (gameObject.scene.buildIndex > 0) // Game scenes (not main menu)
            {
                //Debug.Log("[GameManager] Destroying duplicate GameManager in game scene");
                Destroy(gameObject);
                return;
            }
            else // Main menu scene - destroy the old persistent instance
            {
                //Debug.Log("[GameManager] Destroying old GameManager for main menu");
                Destroy(Instance.gameObject);
            }
        }

        Instance = this;
        // Only use DontDestroyOnLoad for game scenes, not main menu
        if (gameObject.scene.buildIndex > 0)
        {
            DontDestroyOnLoad(gameObject);
            //Debug.Log("[GameManager] Set DontDestroyOnLoad for game scene");
        }

        // Subscribe to scene loading events
        SceneManager.sceneLoaded += OnSceneLoaded;

        //Debug.Log($"[GameManager] Final Instance set to: {Instance} for scene: {gameObject.scene.name}");

        ResetGameState();
    }

    private void Start()
    {
        // NOTE: ResetGameState() sudah dipanggil di Awake() dan OnSceneLoaded().
        // Memanggilnya lagi di Start() bisa terjadi SETELAH EnemyDeployManager.Start()
        // memberi koin awal ke AI, sehingga koin AI ikut terhapus.

        // Make sure the Game Over panel is off first
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }

        // Make sure timeScale is normal (reset fast forward)
        Time.timeScale = normalSpeed;
        isFastForward = false;

        // Fix button references in Start() in case OnSceneLoaded ran too early
        if (gameObject.scene.buildIndex > 0)
        {
            FixButtonReferences(gameObject.scene);
        }
    }

    public bool IsGameOver()
    {
        return isGameOver;
    }

    // Reset game state for new scene/level
    private void ResetGameState()
    {
        isGameOver = false;
        // Scene baru selalu mulai di kecepatan normal (LevelManager.Start juga set timeScale = 1)
        isFastForward = false;

        // Reset coins when gameplay starts
        if (CoinManager.Instance != null)
        {
            CoinManager.Instance.ResetCoins();
        }

        // Reset summon rates and upgrades when gameplay starts
        if (SpawnRateBalancer.Instance != null)
        {
            SpawnRateBalancer.Instance.ResetUpgrades();
        }

        //Debug.Log("[GameManager] Game state reset for new scene");
    }

    // Called when a new scene is loaded
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        //($"[GameManager] OnSceneLoaded called for scene '{scene.name}' (buildIndex: {scene.buildIndex}), Instance: {Instance}, this: {this}");

        // If this is a game scene and we're the persistent instance, update our references
        if (scene.buildIndex > 0 && Instance == this)
        {
            // Find the scene's GameManager object and copy its references
            GameManager[] sceneManagers = FindObjectsOfType<GameManager>();
            //Debug.Log($"[GameManager] Found {sceneManagers.Length} GameManager instances");
            foreach (GameManager gm in sceneManagers)
            {
                //Debug.Log($"[GameManager] Checking GM: {gm}, scene: {gm.gameObject.scene.name}, isThis: {gm == this}");
                if (gm != this && gm.gameObject.scene == scene)
                {
                    // Transfer references from the scene GameManager to this persistent one
                    playerTower = gm.playerTower;
                    aiTower = gm.aiTower;
                    gameOverPanel = gm.gameOverPanel;
                    gameOverText = gm.gameOverText;
                    currentLevel = gm.currentLevel;
                    // Panel konfirmasi keluar juga milik scene baru (sebelumnya tertinggal di scene lama)
                    confirmQuitPanel = gm.confirmQuitPanel;

                    // Destroy the scene GameManager since we now have its references
                    Destroy(gm.gameObject);
                    //Debug.Log("[GameManager] Transferred references from scene GameManager");
                    break;
                }
            }

            // Always fix button references when loading a game scene, regardless of whether we transferred references
            FixButtonReferences(scene);
            
            // Roulette hanya ada di scene level (bukan LevelSelect / Shop)
            if (IsLevelScene(scene))
            {
                StartCoroutine(EnableRouletteAfterDialogue());
            }
        }

        ResetGameState();
        //Debug.Log($"[GameManager] Scene '{scene.name}' loaded, game state reset. Final Instance: {Instance}");
    }
    

    private void FixButtonReferences(Scene scene)
    {
        // Find the summon button and ensure it calls the correct GameManager method
        Button[] buttons = FindObjectsOfType<Button>();
        foreach (Button button in buttons)
        {
            if (button.gameObject.scene != scene)
                continue;

            string lowerName = button.name.ToLower();

            // NOTE: RemoveAllListeners() hanya menghapus listener runtime, BUKAN listener
            // yang dipasang lewat Inspector (persistent). Karena itu listener runtime hanya
            // ditambahkan kalau Inspector belum memanggil method yang sama pada target yang hidup.

            // 1) UPGRADE SUMMON RATE button
            if (lowerName.Contains("upgrade") && lowerName.Contains("summon"))
            {
                button.onClick.RemoveAllListeners();
                if (!HasLivePersistentCall(button, "UpgradeGachaSystem", null))
                {
                    button.onClick.AddListener(() =>
                    {
                        if (GachaManager.Instance != null)
                            GachaManager.Instance.UpgradeGachaSystem();
                    });
                }
            }
            // 2) Regular SUMMON button
            else if (lowerName.Contains("summon"))
            {
                button.onClick.RemoveAllListeners();
                if (!HasLivePersistentCall(button, nameof(OnSummonButtonClick), this))
                    button.onClick.AddListener(OnSummonButtonClick);
            }
            // 3) Tombol lain yang di Inspector menunjuk GameManager milik scene
            //    (mis. Yes/No konfirmasi keluar). GameManager scene itu dihancurkan karena
            //    GameManager persistent sudah ada, jadi arahkan ulang ke instance ini.
            else
            {
                RebindPersistentGameManagerCalls(button);
            }
            /*
            if (button.gameObject.scene == scene && button.name.Contains("Summon"))
            {
                // Clear ALL listeners (both programmatic and persistent) to start fresh
                button.onClick.RemoveAllListeners();

                // Add our programmatic listener that calls the persistent GameManager
                button.onClick.AddListener(() => OnSummonButtonClick());

                //Debug.Log($"[GameManager] Fixed OnClick listener for summon button: {button.name}");
            }
            */
        }
    }

    private void OnDestroy()
    {
        // Unsubscribe from events
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // Called from the Tower:
    // GameManager.Instance.TowerDestroyed(this);
public void TowerDestroyed(Tower destroyedTower)
{
    if (isGameOver) return;

    isGameOver = true;

    string message = "";

    // Check which tower was destroyed
    if (destroyedTower == playerTower || destroyedTower.owner == Tower.TowerOwner.Player)
    {
        message = "YOU LOSE!";
        
        // Show game over UI
        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);
        if (gameOverText != null)
            gameOverText.text = message;

        // Ensure game is immediately paused when game over panel appears
        Time.timeScale = 0f;
        Debug.Log("[GameManager] ⏸️ Game PAUSED - Player lost, game over panel shown");
    }
    else if (destroyedTower == aiTower || destroyedTower.owner == Tower.TowerOwner.Enemy)
    {
        message = "YOU WIN!";
        
        // Don't show game over panel for wins - let LevelManager handle it
        // LevelManager will automatically load next level after 2 seconds
        //Debug.Log($"Level {currentLevel} completed! Loading next level...");
        
        // The level transition is handled by Tower.cs calling LevelManager.Instance.LevelCompleted()
    }
    else
    {
        message = "GAME OVER";
        
        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);
        if (gameOverText != null)
            gameOverText.text = message;

        // Ensure game is immediately paused when game over panel appears
        Time.timeScale = 0f; // Always pause on game over, regardless of fast forward
        Debug.Log("[GameManager] ⏸️ Game PAUSED - Game over panel shown");
    }
}

    private void Update()
    {
        // Escape milik Settings kalau Settings sedang terbuka / baru ditutup frame ini,
        // supaya satu tekan Escape tidak sekaligus menutup Settings dan membuka konfirmasi keluar.
        if (Input.GetKeyDown(KeyCode.Escape) && !isGameOver && !SettingsManager.IsHandlingEscape())
        {
            if (confirmQuitPanel != null && confirmQuitPanel.activeSelf)
                ConfirmQuitNo();
            else
                ShowConfirmQuit();
        }
        // Ensure game stays paused when game over panel is active
        if (gameOverPanel != null && gameOverPanel.activeSelf && Time.timeScale != 0f)
        {
            Time.timeScale = 0f;
            Debug.LogWarning("[GameManager] ⚠️ Game was unpaused while game over panel is active - forcing pause");
        }

        // Handle fast forward toggle
        // Hanya saat gameplay level berjalan (bukan saat pause/dialog/roulette/settings/menu),
        // supaya F tidak membatalkan pause yang sedang aktif.
        if (Input.GetKeyDown(fastForwardKey) && !isGameOver && Time.timeScale > 0f
            && IsLevelScene(SceneManager.GetActiveScene()))
        {
            ToggleFastForward();
        }

        // ✅ DEBUG: Add 5 coins with Ctrl+Shift+C
        if (GameDebugConfig.DebugShortcutPressed(KeyCode.C))
        {
            if (CoinManager.Instance != null)
            {
                CoinManager.Instance.AddPlayerCoins(5);
                Debug.Log("[GameManager] 🎁 DEBUG: Added 5 coins (shortcut 'Ctrl+Shift+C')");
            }
        }
    }

    private void ToggleFastForward()
    {
        isFastForward = !isFastForward;
        float newSpeed = isFastForward ? fastForwardSpeed : normalSpeed;

        Time.timeScale = newSpeed;

        Debug.Log($"[GameManager] Fast forward {(isFastForward ? "ON" : "OFF")} - Speed: {newSpeed}x");

        // Optional: You could add UI feedback here
    }

    public bool IsFastForwardActive()
    {
        return isFastForward;
    }

    public float GetCurrentSpeedMultiplier()
    {
        return isFastForward ? fastForwardSpeed : normalSpeed;
    }

    private float lastSummonTime = -1f;
    private const float SUMMON_COOLDOWN = 0.1f; // Prevent summons more frequent than 0.1 seconds

    public void OnSummonButtonClick()
    {
        if (AudioManager.Instance != null) 
            AudioManager.Instance.PlayButtonClick();
            
        // Prevent duplicate summons within cooldown period
        if (Time.time - lastSummonTime < SUMMON_COOLDOWN)
        {
            //Debug.Log("[GameManager] Summon blocked - too frequent calls");
            return;
        }
        lastSummonTime = Time.time;

        //Debug.Log($"[GameManager] OnSummonButtonClick called. Instance: {Instance}, this: {this}, isGameOver: {isGameOver}, gameObject: {gameObject}, scene: {gameObject.scene.name}");
        if (isGameOver)
        {
            //Debug.Log("[GameManager] Cannot summon: Game Over.");
            return;
        }

        if (GachaManager.Instance != null)
        {
            //Debug.Log("[GameManager] Calling GachaManager.SummonTroop()");
            // Manggil Gacha Function
            GachaManager.Instance.SummonTroop();
        }
        else
        {
            Debug.LogError("[GameManager] GachaManager instance not found. Make sure the GachaManager script is active in the scene.");
        }
    }
    private int pauseRequests = 0;

    public void RequestPause(string source)
    {
        pauseRequests++;
        Time.timeScale = 0f;
        Debug.Log($"[GameManager] ⏸️ Pause requested by {source}");
    }

    public void ReleasePause(string source)
    {
        pauseRequests = Mathf.Max(0, pauseRequests - 1);

        if (pauseRequests == 0)
        {
            // Kembali ke kecepatan yang dipilih pemain (normal / fast-forward)
            Time.timeScale = GetCurrentSpeedMultiplier();
            Debug.Log($"[GameManager] ▶️ Resume requested by {source}");
        }
    }

    private IEnumerator EnableRouletteAfterDialogue()
    {
        // Wait 1 frame so everything initializes
        yield return null;

        // If dialogue exists, wait until it finishes OR is skipped
        if (DialogueManager.Instance != null)
        {
            yield return new WaitUntil(() =>
                !DialogueManager.Instance.ShouldGameBePaused()
            );
        }

        if (WeatherRoulette.Instance != null)
        {
            // GameManager.EnableRouletteAfterDialogue()
        if (WeatherRoulette.Instance != null)
        {
            StartCoroutine(WeatherRoulette.Instance.EnableRoulette());
        }   

            Debug.Log("[GameManager] 🎡 Roulette enabled after dialogue (Level 2+)");
        }
        else
        {
            Debug.LogError("[GameManager] ❌ WeatherRoulette.Instance is NULL");
        }
    }

    private void OnEnable()
    {
        Application.wantsToQuit += OnWantsToQuit;
    }

    private void OnDisable()
    {
        Application.wantsToQuit -= OnWantsToQuit;
    }

    private bool OnWantsToQuit()
    {
        // If already confirmed, allow quitting
        if (quitConfirmed)
            return true;

        // Tanpa panel konfirmasi (scene tidak punya / sudah hancur) jangan blokir keluar,
        // kalau tidak game tidak bisa ditutup sama sekali.
        if (confirmQuitPanel == null)
            return true;

        // Otherwise, show confirmation panel
        ShowConfirmQuit();

        // Cancel quit for now
        return false;
    }

    public void ShowConfirmQuit()
    {
        if (confirmQuitPanel == null)
        {
            Debug.LogError("[GameManager] ConfirmQuitPanel is NULL");
            return;
        }

        if (confirmQuitPanel.activeSelf)
            return;

        // ✅ Save current speed (normal / fast-forward / paused)
        previousTimeScale = Time.timeScale;

        confirmQuitPanel.SetActive(true);

        // Force pause
        Time.timeScale = 0f;

        // Clear UI focus
        UnityEngine.EventSystems.EventSystem.current
            ?.SetSelectedGameObject(null);

        Debug.Log("[GameManager] Confirm Quit panel opened");
    }



public void ConfirmQuitYes()
{
    quitConfirmed = true;

    // Resume so quit completes cleanly
    Time.timeScale = 1f;

    Application.Quit();

#if UNITY_EDITOR
    UnityEditor.EditorApplication.isPlaying = false;
#endif
}



public void ConfirmQuitNo()
{
    quitConfirmed = false;

    if (confirmQuitPanel != null)
        confirmQuitPanel.SetActive(false);

    // ✅ Restore EXACT previous state
    Time.timeScale = previousTimeScale;

    Debug.Log("[GameManager] Quit cancelled, game resumed");
}

    /// <summary>
    /// Dipanggil oleh tombol "Yes" yang bukan milik GameManager (mis. MainMenu.ConfirmQuitYes)
    /// supaya OnWantsToQuit tidak memveto Application.Quit().
    /// </summary>
    public void MarkQuitConfirmed()
    {
        quitConfirmed = true;
    }

    /// <summary>
    /// Tandai permainan selesai (menang/kalah) tanpa mengubah UI apa pun.
    /// UI kemenangan/kekalahan tetap ditangani Tower/LevelManager seperti sebelumnya.
    /// </summary>
    public void SetGameOver()
    {
        isGameOver = true;
    }

    public static bool IsLevelScene(Scene scene)
    {
        return scene.IsValid() && scene.name.StartsWith("Level ");
    }

    // ==================== BUTTON REBIND HELPERS ====================

    private readonly HashSet<Button> reboundButtons = new HashSet<Button>();

    // True kalau button punya listener Inspector ke method ini pada target yang masih hidup.
    // expectedTarget == null berarti target apa pun (asal hidup) dianggap cukup.
    private static bool HasLivePersistentCall(Button button, string methodName, Object expectedTarget)
    {
        int count = button.onClick.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            if (button.onClick.GetPersistentMethodName(i) != methodName)
                continue;

            Object target = button.onClick.GetPersistentTarget(i);
            if (target == null)
                continue;

            if (expectedTarget == null || ReferenceEquals(target, expectedTarget))
                return true;
        }
        return false;
    }

    // Listener Inspector yang menunjuk GameManager lain (GameManager scene yang dihancurkan)
    // diarahkan ulang ke instance persistent ini lewat listener runtime.
    private void RebindPersistentGameManagerCalls(Button button)
    {
        if (reboundButtons.Contains(button))
            return;

        int count = button.onClick.GetPersistentEventCount();
        bool rebound = false;
        for (int i = 0; i < count; i++)
        {
            Object target = button.onClick.GetPersistentTarget(i);
            if (ReferenceEquals(target, null) || ReferenceEquals(target, this) || !(target is GameManager))
                continue;

            switch (button.onClick.GetPersistentMethodName(i))
            {
                case nameof(ConfirmQuitYes):
                    button.onClick.AddListener(ConfirmQuitYes);
                    rebound = true;
                    break;
                case nameof(ConfirmQuitNo):
                    button.onClick.AddListener(ConfirmQuitNo);
                    rebound = true;
                    break;
                case nameof(ShowConfirmQuit):
                    button.onClick.AddListener(ShowConfirmQuit);
                    rebound = true;
                    break;
            }
        }

        if (rebound)
            reboundButtons.Add(button);
    }






}

