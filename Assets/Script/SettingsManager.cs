using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class SettingsManager : MonoBehaviour
{
    public static SettingsManager Instance;

    // ==================== MAIN SETTINGS ====================
    [Header("Main Settings Panel")]
    public GameObject settingsPanel;
    public Button settingsButton;
    public Button closeSettingsButton;

    // ==================== TABS ====================
    [Header("Settings Tabs")]
    public Button volumeTabButton;
    public Button troopDirectoryTabButton;
    public Button helpTabButton;

    // ==================== CONTENT PANELS ====================
    [Header("Settings Content Panels")]
    public GameObject volumePanel;
    public GameObject troopDirectoryPanel;
    public GameObject helpPanel;

    // ==================== BACK BUTTONS ====================
    [Header("Back Buttons")]
    public Button volumeBackButton;
    public Button troopDirectoryBackButton;
    public Button helpBackButton;

    // ==================== NEW: GAME CONTROL BUTTONS ====================
    [Header("Game Control Buttons")]
    public Button restartButton;
    public Button mainMenuButton;

    // ==================== VOLUME ====================
    [Header("Volume Sliders")]
    public Slider masterVolumeSlider;
    public Slider musicVolumeSlider;
    public Slider sfxVolumeSlider;

    [Header("Volume Text")]
    public TextMeshProUGUI masterVolumeText;
    public TextMeshProUGUI musicVolumeText;
    public TextMeshProUGUI sfxVolumeText;

    // ==================== TROOP DIRECTORY ====================
    [Header("Troop Directory Buttons")]
    public Button commonButton;
    public Button rareButton;
    public Button epicButton;
    public Button legendaryButton;
    public Button mythicButton;

    [Header("Troop Display")]
    public GameObject troopDisplayPanel;

    [Header("Troop Sprites")]
    public Sprite commonTroopSprite;
    public Sprite rareTroopSprite;
    public Sprite epicTroopSprite;
    public Sprite legendaryTroopSprite;
    public Sprite mythicTroopSprite;

    private Image troopDisplayImage;

    // ==================== PAUSE STATE ====================
    // Settings (termasuk sub-panel Volume/Directory/Help) dianggap terbuka sampai ditutup.
    private bool settingsActive = false;
    // timeScale sebelum Settings dibuka (bisa 0 saat dialog/roulette, atau 2 saat fast-forward)
    private float timeScaleBeforeOpen = 1f;
    // Frame terakhir Settings ditutup lewat Escape (supaya GameManager tidak ikut memproses Escape yang sama)
    private static int lastEscapeCloseFrame = -1;

    public bool IsOpen => settingsActive || (settingsPanel != null && settingsPanel.activeSelf);

    /// <summary>True kalau Escape frame ini sudah/akan dipakai oleh Settings.</summary>
    public static bool IsHandlingEscape()
    {
        if (lastEscapeCloseFrame == Time.frameCount) return true;
        return Instance != null && Instance.IsOpen;
    }

    // ==================== UNITY LIFECYCLE ====================

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (troopDisplayPanel != null)
            troopDisplayImage = troopDisplayPanel.GetComponent<Image>();

        SetupButtons();
        SetupSliders();
        UpdateVolumeUI();

        settingsPanel.SetActive(false);
        HideAllPanels();
        HideAllBackButtons();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && IsOpen)
        {
            lastEscapeCloseFrame = Time.frameCount;
            CloseSettings();
        }
    }

    // ==================== BUTTON SETUP ====================

    private void SetupButtons()
    {
        settingsButton?.onClick.AddListener(ToggleSettings);
        closeSettingsButton?.onClick.AddListener(CloseSettings);

        volumeTabButton?.onClick.AddListener(ShowVolumePanel);
        troopDirectoryTabButton?.onClick.AddListener(ShowTroopDirectoryPanel);
        helpTabButton?.onClick.AddListener(ShowHelpPanel);

        volumeBackButton?.onClick.AddListener(ShowMainSettings);
        troopDirectoryBackButton?.onClick.AddListener(ShowMainSettings);
        helpBackButton?.onClick.AddListener(ShowMainSettings);

        commonButton?.onClick.AddListener(() => ShowTroop(TroopRarity.Common));
        rareButton?.onClick.AddListener(() => ShowTroop(TroopRarity.Rare));
        epicButton?.onClick.AddListener(() => ShowTroop(TroopRarity.Epic));
        legendaryButton?.onClick.AddListener(() => ShowTroop(TroopRarity.Legendary));
        mythicButton?.onClick.AddListener(() => ShowTroop(TroopRarity.Mythic));

        // ✅ NEW: Setup game control buttons
        restartButton?.onClick.AddListener(RestartLevel);
        mainMenuButton?.onClick.AddListener(GoToMainMenu);
    }

    private void SetupSliders()
    {
        masterVolumeSlider?.onValueChanged.AddListener(OnMasterVolumeChanged);
        musicVolumeSlider?.onValueChanged.AddListener(OnMusicVolumeChanged);
        sfxVolumeSlider?.onValueChanged.AddListener(OnSFXVolumeChanged);
    }

    // ==================== SETTINGS NAVIGATION ====================

    private void ToggleSettings()
    {
        AudioManager.Instance?.PlayButtonClick();

        bool isOpen = !settingsPanel.activeSelf;

        if (isOpen)
        {
            // Simpan kecepatan hanya saat benar-benar baru dibuka
            // (bukan saat kembali dari sub-panel yang sudah mem-pause game)
            if (!settingsActive)
            {
                timeScaleBeforeOpen = Time.timeScale;
                settingsActive = true;
            }
            settingsPanel.SetActive(true);
            Time.timeScale = 0f;
        }
        else
        {
            settingsPanel.SetActive(false);
            RestoreTimeScale();
        }

        if (isOpen)
        {
            HideAllPanels();
            HideAllBackButtons();
            UpdateVolumeUI();
        }
    }

    private void CloseSettings()
    {
        AudioManager.Instance?.PlayButtonClick();

        settingsPanel.SetActive(false);
        RestoreTimeScale();
        HideAllPanels();
        HideAllBackButtons();
    }

    // Kembalikan kecepatan seperti sebelum Settings dibuka (tidak memaksa 1x)
    private void RestoreTimeScale()
    {
        Time.timeScale = settingsActive ? timeScaleBeforeOpen : 1f;
        settingsActive = false;
    }

    private void ShowVolumePanel()
    {
        AudioManager.Instance?.PlayButtonClick();

        settingsPanel.SetActive(false);
        HideAllPanels();
        HideAllBackButtons();

        volumePanel.SetActive(true);
        volumeBackButton.gameObject.SetActive(true);
    }

    private void ShowTroopDirectoryPanel()
    {
        AudioManager.Instance?.PlayButtonClick();

        settingsPanel.SetActive(false);
        HideAllPanels();
        HideAllBackButtons();

        troopDirectoryPanel.SetActive(true);
        troopDirectoryBackButton.gameObject.SetActive(true);
    }

    private void ShowHelpPanel()
    {
        AudioManager.Instance?.PlayButtonClick();

        settingsPanel.SetActive(false);
        HideAllPanels();
        HideAllBackButtons();

        helpPanel.SetActive(true);
        helpBackButton.gameObject.SetActive(true);
    }

    private void ShowMainSettings()
    {
        AudioManager.Instance?.PlayButtonClick();

        settingsPanel.SetActive(true);
        HideAllPanels();
        HideAllBackButtons();
    }

    private void HideAllPanels()
    {
        volumePanel.SetActive(false);
        troopDirectoryPanel.SetActive(false);
        helpPanel.SetActive(false);
    }

    private void HideAllBackButtons()
    {
        volumeBackButton.gameObject.SetActive(false);
        troopDirectoryBackButton.gameObject.SetActive(false);
        helpBackButton.gameObject.SetActive(false);
    }

    // ==================== ✅ NEW: GAME CONTROL FUNCTIONS ====================

    private void RestartLevel()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayButtonClick();

        Debug.Log("[Settings] Restarting current level...");

        // Close settings first
        settingsPanel.SetActive(false);
        settingsActive = false;

        // Resume game time
        Time.timeScale = 1f;

        // Use LevelManager if available, otherwise reload current scene
        if (LevelManager.Instance != null)
        {
            LevelManager.Instance.RestartLevel();
        }
        else
        {
            // Fallback: Just reload the current scene
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    private void GoToMainMenu()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayButtonClick();

        Debug.Log("[Settings] Going to Main Menu...");

        // Close settings first
        settingsPanel.SetActive(false);
        settingsActive = false;

        // Resume game time
        Time.timeScale = 1f;

        // Use LevelManager if available, otherwise load scene 0
        if (LevelManager.Instance != null)
        {
            LevelManager.Instance.LoadMainMenu();
        }
        else
        {
            // Fallback: Load Main Menu (scene index 0)
            SceneManager.LoadScene(0);
        }
    }

    // ==================== TROOP DISPLAY LOGIC ====================

    private void ShowTroop(TroopRarity rarity)
    {
        AudioManager.Instance?.PlayButtonClick();
        
        if (troopDisplayImage == null) return;

        switch (rarity)
        {
            case TroopRarity.Common:
                troopDisplayImage.sprite = commonTroopSprite;
                break;
            case TroopRarity.Rare:
                troopDisplayImage.sprite = rareTroopSprite;
                break;
            case TroopRarity.Epic:
                troopDisplayImage.sprite = epicTroopSprite;
                break;
            case TroopRarity.Legendary:
                troopDisplayImage.sprite = legendaryTroopSprite;
                break;
            case TroopRarity.Mythic:
                troopDisplayImage.sprite = mythicTroopSprite;
                break;
        }

        troopDisplayImage.enabled = troopDisplayImage.sprite != null;
    }

    // ==================== VOLUME ====================

    private void UpdateVolumeUI()
    {
        if (AudioManager.Instance == null) return;

        masterVolumeSlider.value = AudioManager.Instance.GetMasterVolume();
        musicVolumeSlider.value = AudioManager.Instance.GetMusicVolume();
        sfxVolumeSlider.value = AudioManager.Instance.GetSFXVolume();

        UpdateVolumeText();
    }

    private void UpdateVolumeText()
    {
        masterVolumeText.text = $"{Mathf.RoundToInt(masterVolumeSlider.value * 100)}%";
        musicVolumeText.text = $"{Mathf.RoundToInt(musicVolumeSlider.value * 100)}%";
        sfxVolumeText.text = $"{Mathf.RoundToInt(sfxVolumeSlider.value * 100)}%";
    }

    private void OnMasterVolumeChanged(float value)
    {
        AudioManager.Instance?.SetMasterVolume(value);
        UpdateVolumeText();
    }

    private void OnMusicVolumeChanged(float value)
    {
        AudioManager.Instance?.SetMusicVolume(value);
        UpdateVolumeText();
    }

    private void OnSFXVolumeChanged(float value)
    {
        AudioManager.Instance?.SetSFXVolume(value);
        UpdateVolumeText();
    }
}