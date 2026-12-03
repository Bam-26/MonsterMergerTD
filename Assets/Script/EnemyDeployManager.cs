using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class EnemyDeployManager : MonoBehaviour
{
     public static bool tutorialActive = false;
    [Header("Tower Reference")]
    [SerializeField] private Tower playerTower;

    [Header("Boss Summon UI")]
    [SerializeField] private GameObject bossSummonPanel;
    [SerializeField] private TMPro.TextMeshProUGUI bossSummonText;

    [Header("Level 4 Wave UI")]
    [Tooltip("Panel containing wave indicator UI")]
    [SerializeField] private GameObject waveIndicatorPanel;

    [Tooltip("Progress bar showing time until next wave")]
    [SerializeField] private UnityEngine.UI.Slider waveProgressBar;

    [Tooltip("Image component of the slider fill for color changes")]
    [SerializeField] private UnityEngine.UI.Image waveProgressFill;

    [Tooltip("Text showing current wave or time to next wave")]
    [SerializeField] private TMPro.TextMeshProUGUI currentWaveText;

    [Header("Spawn Settings")]
    [Tooltip("Where enemy troops will appear (usually in front of the enemy tower).")]
    public Transform enemySpawnPoint;

    [Tooltip("List of enemy troop data the AI can spawn.")]
    public List<TroopData> availableEnemyTroops = new List<TroopData>();

    [Header("Base Difficulty Settings")]
    [Tooltip("Base seconds between spawn attempts (will be reduced for harder levels).")]
    public float baseSpawnInterval = 30f;

    [Tooltip("Base coin cost per spawned troop.")]
    public int baseTroopCost = 100;

    [Header("Mythic Deployment")]
    [Tooltip("Mythic troops that can be deployed at higher difficulties.")]
    public List<TroopData> mythicTroops = new List<TroopData>();

    [Tooltip("Time between mythic spawns (in seconds).")]
    public float mythicSpawnInterval = 90f;

    [Header("Level 4 Wave Progression")]
    [Tooltip("Enable wave progression for level 4 (wave number increases every 60 seconds)")]
    [SerializeField] private bool enableWaveProgression = true;

    [Tooltip("Time interval for wave transitions (seconds)")]
    [SerializeField] private float waveTransitionInterval = 60f;

    [Header("Level 5 Boss Trigger")]
    [Tooltip("Enable boss spawning for level 5")]
    [SerializeField] private bool enableBossMode = true;

    [Tooltip("Boss unit to spawn when enemy tower reaches 50% HP")]
    [SerializeField] private TroopData bossTroop;

    [Tooltip("HP percentage threshold to trigger boss spawn (0.5 = 50%)")]
    [SerializeField] private float bossTriggerHPPercent = 0.5f;


    //for testing only
    [Header("Testing Single Troop Spawn")]
    [SerializeField] private bool debugUseSingleTroop = false;
    [SerializeField] private TroopData debugSingleTroop;
    [SerializeField] private bool debugSpawnOnlyOnce = false;
    private bool debugHasSpawned = false;
    // ---------------------


    // Internal state
    private float _spawnTimer;
    private float _mythicTimer;
    private int currentLevel;
    private float currentSpawnInterval;
    private int currentTroopCost;

    // Level 4 Progressive Difficulty
    private float _levelStartTime;
    private int _currentWave = 1;

    // Level 5 Boss Trigger
    private bool _bossSpawned = false;
    private bool _bossBattleActive = false; // Pause enemy deployment during boss battles
    private bool _levelSettingsApplied = false;
    private bool _lastFrameWasActive = false; // Track wave active state for screen shake trigger
    
    // Level-specific configurations
    private struct LevelConfig
    {
        public int startingCoins;
        public float coinGenerationMultiplier;
        public float spawnIntervalMultiplier;
        public Dictionary<TroopRarity, float> rarityWeights;
        public bool canDeployMythic;
        public float mythicChance; // % chance to deploy mythic when available
    }

    private Dictionary<int, LevelConfig> levelConfigs;

    public static EnemyDeployManager Instance { get; private set; }

    private void Awake()
    {
        // Ensure singleton pattern
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"[EnemyDeploy] Destroying duplicate EnemyDeployManager instance");
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Debug.Log($"[EnemyDeploy] EnemyDeployManager instance created");

        InitializeLevelConfigs();
    }

    private void Start()
    {
        // Get current level from scene name/build index (not GameManager progress)
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        int buildIndex = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;

        Debug.Log($"[EnemyDeploy] 🔍 Level detection - Scene: '{sceneName}', BuildIndex: {buildIndex}");

        // Scene naming: MainMenu=0, LevelSelect=1, Level1=2, Level2=3, Level3=4, Level4=5, Level5=6
        if (sceneName.StartsWith("Level"))
        {
            // Extract level number from scene name (handles both "Level5" and "Level 5")
            string levelString = sceneName.Substring(5).Trim(); // Remove "Level" and trim spaces
            if (int.TryParse(levelString, out int levelFromName))
            {
                currentLevel = levelFromName;
                Debug.Log($"[EnemyDeploy] ✅ Detected level {currentLevel} from scene name: '{sceneName}' (parsed: '{levelString}')");
            }
            else
            {
                Debug.LogWarning($"[EnemyDeploy] Could not parse level from scene name: '{sceneName}' (tried to parse: '{levelString}'), using build index fallback");
                // Fallback to build index: Level1 = buildIndex 2, so level = buildIndex - 1
                if (buildIndex >= 2)
                {
                    currentLevel = buildIndex - 1;
                    Debug.Log($"[EnemyDeploy] ✅ Detected level {currentLevel} from build index: {buildIndex}");
                }
                else
                {
                    currentLevel = 1;
                    Debug.LogWarning($"[EnemyDeploy] Invalid build index {buildIndex}, defaulting to Level 1");
                }
            }
        }
        else
        {
            // Not a level scene, default to 1
            currentLevel = 1;
            Debug.Log($"[EnemyDeploy] Not a level scene ({sceneName}), defaulting to Level 1");
        }

        Debug.Log($"[EnemyDeploy] 🎯 Final level detection: {currentLevel} (Scene: {sceneName}, BuildIndex: {buildIndex})");

        // Initialize level timing and progressive difficulty state
        _levelStartTime = Time.time;
        _currentWave = 1;

        // Initialize boss state
        _bossSpawned = false;
        _bossBattleActive = false;

        // Initialize wave UI
        if (waveIndicatorPanel != null)
            waveIndicatorPanel.SetActive(false);

        // Set initial wave progress bar color to yellow (waiting for wave)
        if (waveProgressFill != null)
            waveProgressFill.color = Color.yellow;

        // Debug: Check boss configuration for Level 5
        if (currentLevel == 5)
        {
            Debug.Log($"[EnemyDeploy] 🏰 Level 5 Boss Config - Enabled: {enableBossMode}, Troop: {bossTroop?.name ?? "NULL"}, Trigger HP: {bossTriggerHPPercent * 100f:F1}%");
            if (bossTroop == null)
            {
                Debug.LogError("[EnemyDeploy] ❌ BOSS TROOP NOT ASSIGNED! Boss will not spawn.");
            }
            if (!enableBossMode)
            {
                Debug.LogWarning("[EnemyDeploy] ⚠️ Boss mode disabled for Level 5");
            }
        }

        ApplyLevelSettings();
        _mythicTimer = 0f; // Start mythic timer at 0 so it counts up properly

    }



    // --------------------------------------
    // NEW BALANCED AI SUMMON SYSTEM
    // --------------------------------------
    private TroopRarity GetBalancedRarity()
    {
        int aiRare = CountAIUnits(TroopRarity.Rare);
        int aiEpic = CountAIUnits(TroopRarity.Epic);

        bool playerHasEpic = CountPlayerUnits(TroopRarity.Epic) > 0;
        bool playerHasLegendary = CountPlayerUnits(TroopRarity.Legendary) > 0;

        // 1. If AI already has 3 Rare and player does not have Epic → force Common
        if (aiRare >= 3 && !playerHasEpic && !playerHasLegendary)
        {
            return TroopRarity.Common;
        }

        // 2. If the player has Epic → AI can summon normal Rare/Epic
        if (playerHasEpic)
        {
            return GetRandomRarityByWeights();
        }

        // 3. If the player has Legendary → AI can continue to summon Epic
        if (playerHasLegendary)
        {
            return TroopRarity.Epic;
        }

        // 4. Default: normal behavior
        return GetRandomRarityByWeights();
    }

    private TroopRarity GetRandomRarityByWeights()
    {
        // Use balanced rates from SpawnRateBalancer
        var balancedRates = SpawnRateBalancer.Instance.GetCurrentRates();
        float total = balancedRates.Values.Sum();
        float roll = Random.Range(0f, total);

        float cumulative = 0f;
        foreach (var kv in balancedRates)
        {
            cumulative += kv.Value;
            if (roll < cumulative)
                return kv.Key;
        }

        return TroopRarity.Common;
    }

    private TroopData GetTroopByRarity(TroopRarity rarity)
    {
        var list = availableEnemyTroops.Where(t => t.rarity == rarity).ToList();
        if (list.Count == 0)
            return availableEnemyTroops[Random.Range(0, availableEnemyTroops.Count)];
        return list[Random.Range(0, list.Count)];
    }
    private int CountAIUnits(TroopRarity rarity)
    {
        return Enemy.aliveEnemies.Count(e => e != null && e.GetTroopData() != null && e.GetTroopData().rarity == rarity);
    }

    private int CountPlayerUnits(TroopRarity rarity)
    {
        return Troops.aliveTroops.Count(t => t != null && t.GetTroopData() != null && t.GetTroopData().rarity == rarity);
    }







    private void InitializeLevelConfigs()
    {
        levelConfigs = new Dictionary<int, LevelConfig>();

        // LEVEL 1 - EASY (Tutorial-like)
        levelConfigs[1] = new LevelConfig
        {
            startingCoins = 200,
            coinGenerationMultiplier = 1.0f,
            spawnIntervalMultiplier = 1.0f, // 30 seconds
            rarityWeights = new Dictionary<TroopRarity, float>
            {
                { TroopRarity.Common, 75f },    // 75% Common
                { TroopRarity.Rare, 20f },      // 20% Rare
                { TroopRarity.Epic, 5f },       // 5% Epic
                { TroopRarity.Legendary, 0f },  // 0% Legendary
                { TroopRarity.Mythic, 0f },     // 0% Mythic
                { TroopRarity.Boss, 0f }        // 0% Boss (spawned specially)
            },
            canDeployMythic = false,
            mythicChance = 0f
        };

        // LEVEL 2 - MEDIUM (Balanced Challenge)
        levelConfigs[2] = new LevelConfig
        {
            startingCoins = 300,   // awalnya 400
            coinGenerationMultiplier = 1.1f, // awalnya 1.3f
            spawnIntervalMultiplier = 0.9f, // 27 seconds between spawns
            rarityWeights = new Dictionary<TroopRarity, float>
            {

                // yg baru
                { TroopRarity.Common, 60f },
                { TroopRarity.Rare, 28f },
                { TroopRarity.Epic, 12f },
                { TroopRarity.Legendary, 5f },  // coba jadi 2 kalo masih belum balance
                { TroopRarity.Mythic, 0f },
                { TroopRarity.Boss, 0f }      
                /*
                { TroopRarity.Common, 50f },    // 50% Common
                { TroopRarity.Rare, 30f },      // 30% Rare
                { TroopRarity.Epic, 15f },      // 15% Epic
                { TroopRarity.Legendary, 5f },  // 5% Legendary
                { TroopRarity.Mythic, 0f },     // 0% Mythic
                { TroopRarity.Boss, 0f }        // 0% Boss
                */
            },
            canDeployMythic = false,
            mythicChance = 0f
        };

        // LEVEL 3 - HARD (Final Boss)
        levelConfigs[3] = new LevelConfig
        {
            startingCoins = 600,
            coinGenerationMultiplier = 1.4f,
            spawnIntervalMultiplier = 0.83f, // 25 seconds between spawns
            rarityWeights = new Dictionary<TroopRarity, float>
            {
                { TroopRarity.Common, 25f },    // 25% Common
                { TroopRarity.Rare, 35f },      // 35% Rare
                { TroopRarity.Epic, 30f },      // 30% Epic
                { TroopRarity.Legendary, 10f }, // 10% Legendary
                { TroopRarity.Mythic, 0f },     // 0% Mythic (deployed separately)
                { TroopRarity.Boss, 0f }        // 0% Boss (spawned specially)
            },
            canDeployMythic = true,
            mythicChance = 100f // Always deploy mythic when timer triggers
        };

        // LEVEL 4 - EXTREME (Wave-based challenge)
        levelConfigs[4] = new LevelConfig
        {
            startingCoins = 800,
            coinGenerationMultiplier = 1.7f,
            spawnIntervalMultiplier = 0.9f, // 21 seconds between spawns
            rarityWeights = new Dictionary<TroopRarity, float>
            {
                { TroopRarity.Common, 15f },    // 15% Common
                { TroopRarity.Rare, 30f },      // 30% Rare
                { TroopRarity.Epic, 35f },      // 35% Epic
                { TroopRarity.Legendary, 15f }, // 15% Legendary
                { TroopRarity.Mythic, 0f },     // 0% Mythic
                { TroopRarity.Boss, 0f }        // 0% Boss (spawned specially)
            },
            canDeployMythic = false,
            mythicChance = 0f // No mythic deployment for level 4
        };

        // LEVEL 5 - NIGHTMARE (Boss level)
        levelConfigs[5] = new LevelConfig
        {
            startingCoins = 1000,
            coinGenerationMultiplier = 2.0f,
            spawnIntervalMultiplier = 0.83f, // 18 seconds between spawns
            rarityWeights = new Dictionary<TroopRarity, float>
            {
                { TroopRarity.Common, 10f },    // 10% Common
                { TroopRarity.Rare, 20f },      // 20% Rare
                { TroopRarity.Epic, 30f },      // 30% Epic
                { TroopRarity.Legendary, 25f }, // 25% Legendary
                { TroopRarity.Mythic, 15f },    // 15% Mythic
                { TroopRarity.Boss, 0f }        // 0% Boss (spawned specially at 50% HP)
            },
            canDeployMythic = true,
            mythicChance = 100f // Always deploy mythic when timer triggers
        };
    }

    private void ApplyLevelSettings()
    {
        if (_levelSettingsApplied)
        {
            Debug.Log($"[EnemyDeploy] Level settings already applied for level {currentLevel}, skipping");
            return;
        }

        if (!levelConfigs.ContainsKey(currentLevel))
        {
            Debug.LogWarning($"[EnemyDeploy] No config found for level {currentLevel}, using default");
            currentLevel = 1;
        }

        LevelConfig config = levelConfigs[currentLevel];

        // Apply starting coins to AI
        if (CoinManager.Instance != null)
        {
            CoinManager.Instance.AddEnemyCoins(config.startingCoins);
            Debug.Log($"[EnemyDeploy] Level {currentLevel}: AI starts with {config.startingCoins} coins");
        }

        // Apply spawn interval
        currentSpawnInterval = baseSpawnInterval * config.spawnIntervalMultiplier;
        currentTroopCost = baseTroopCost;

        // Boost AI tower coin generation
        Tower aiTower = GameObject.FindObjectsOfType<Tower>()
            .FirstOrDefault(t => t.owner == Tower.TowerOwner.Enemy);

        if (aiTower != null)
        {
            // Access the private field using reflection or make it public
            // For simplicity, we'll add coins periodically instead
            Debug.Log($"[EnemyDeploy] Level {currentLevel}: AI coin generation x{config.coinGenerationMultiplier}");
        }

        Debug.Log($"[EnemyDeploy] Level {currentLevel} configured: " +
                  $"Spawn Interval={currentSpawnInterval:F2}s, " +
                  $"Mythic Enabled={config.canDeployMythic}");
        Debug.Log($"[EnemyDeploy] ⏱️  Enemy spawn timing: Every {currentSpawnInterval:F1} seconds (base: {baseSpawnInterval:F1}s × {levelConfigs[currentLevel].spawnIntervalMultiplier:F1})");
        Debug.Log($"[EnemyDeploy] 💰 Enemy coin cost per spawn: {currentTroopCost} coins");

        _levelSettingsApplied = true;
    }

    private void Update()
    {
            // STOP ENEMY SPAWNING DURING TUTORIAL
         if (tutorialActive)
             return;

        // STOP ENEMY SPAWNING DURING BOSS BATTLES
        if (_bossBattleActive)
        {
            // Check if boss is defeated
            CheckBossDefeat();
            return;
        }

        // DEBUG: Log current level occasionally and refresh level detection if needed
        if (Time.frameCount % 600 == 0) // Every 10 seconds
        {
            Tower enemyTower = GameObject.FindObjectsOfType<Tower>().FirstOrDefault(t => t.owner == Tower.TowerOwner.Enemy);

            // Double-check level detection in case scene loaded after Start()
            string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (sceneName.StartsWith("Level"))
            {
                string levelString = sceneName.Substring(5).Trim(); // Handle both "Level5" and "Level 5"
                if (int.TryParse(levelString, out int levelFromScene))
                {
                    if (levelFromScene != currentLevel)
                    {
                        Debug.Log($"[EnemyDeploy] 🔄 Level mismatch detected! Scene: '{sceneName}' (Level {levelFromScene}), but currentLevel: {currentLevel}. Updating...");
                        currentLevel = levelFromScene;
                        _levelSettingsApplied = false; // Reset flag so settings can be reapplied
                        ApplyLevelSettings(); // Reapply settings for correct level
                    }
                }
            }

            Debug.Log($"[EnemyDeploy] 📊 Current status - Level: {currentLevel}, EnemyTowerHP: {enemyTower?.currentHealth ?? 0}/{enemyTower?.maxHealth ?? 0}, BossMode: {enableBossMode}, BossSpawned: {_bossSpawned}");
        }

        if (GameManager.Instance != null && GameManager.Instance.IsGameOver())
            return;

        if (enemySpawnPoint == null || CoinManager.Instance == null || availableEnemyTroops.Count == 0)
            return;

        // 🔹 DEBUG: want to spawn just 1 troop for testing
        if (GameDebugConfig.IsDebugAllowed && debugUseSingleTroop && debugSpawnOnlyOnce)
        {
            if (!debugHasSpawned)
            {
                TrySpawnEnemy();      
                debugHasSpawned = true;
            }
            return; // stop here, to not run normal AI
        }
        
        // --- AI normal ---
        // Handle wave transitions for Level 4
        if (currentLevel == 4 && enableWaveProgression)
        {
            UpdateWaveState();
        }

        // DEBUG: Press Ctrl+Shift+B to force spawn boss (for testing)
        if (GameDebugConfig.DebugShortcutPressed(KeyCode.B))
        {
            Debug.Log($"[EnemyDeploy] 🎮 DEBUG: B key pressed! Level: {currentLevel}, Should be 5: {currentLevel == 5}, BossSpawned: {_bossSpawned}, BossTroop: {bossTroop?.name ?? "NULL"}");
            if (currentLevel == 5)
            {
                Debug.Log("[EnemyDeploy] 🎮 DEBUG: Force spawning boss with B key!");
                if (!_bossSpawned)
                {
                    SpawnBoss();
                }
                else
                {
                    Debug.Log("[EnemyDeploy] ⚠️ Boss already spawned, cannot force spawn again");
                }
            }
            else
            {
                Debug.Log($"[EnemyDeploy] ⚠️ Not in Level 5 (current: {currentLevel}), cannot force spawn boss");
            }
        }

        // DEBUG: Press Ctrl+Shift+N to manually check boss trigger (for testing HP detection)
        if (GameDebugConfig.DebugShortcutPressed(KeyCode.N))
        {
            Debug.Log($"[EnemyDeploy] 🎮 DEBUG: N key pressed! Level: {currentLevel}, Should be 5: {currentLevel == 5}");
            if (currentLevel == 5)
            {
                Debug.Log("[EnemyDeploy] 🎮 DEBUG: Manually checking boss trigger with N key!");
                CheckBossTrigger();
            }
            else
            {
                Debug.Log($"[EnemyDeploy] ⚠️ Not in Level 5 (current: {currentLevel}), cannot check boss trigger");
            }
        }

        // Handle boss trigger for Level 5
        if (currentLevel == 5 && enableBossMode && !_bossSpawned)
        {
            // Debug: Always log when actively checking (but not too frequently)
            if (Time.frameCount % 30 == 0) // Every ~0.5 seconds at 60 FPS (more frequent)
            {
                Debug.Log($"[EnemyDeploy] 🔍 ACTIVELY checking boss trigger (Level 5, bossMode: {enableBossMode}, spawned: {_bossSpawned})");
            }
            CheckBossTrigger();
        }
        else
        {
            // Debug: Log why boss isn't being checked (only occasionally to avoid spam)
            if (Time.frameCount % 300 == 0) // Every ~5 seconds at 60 FPS
            {
                string reason = currentLevel != 5 ? $"Wrong level ({currentLevel})" :
                                !enableBossMode ? "Boss mode disabled" :
                                _bossSpawned ? "Boss already spawned" : "Unknown";
                Debug.Log($"[EnemyDeploy] ℹ️ Boss check SKIPPED: {reason} - Level: {currentLevel}, BossMode: {enableBossMode}, AlreadySpawned: {_bossSpawned}, BossTroop: {bossTroop?.name ?? "NULL"}");

                if (currentLevel != 5)
                {
                    Debug.Log($"[EnemyDeploy] 💡 TIP: Boss spawning only works in Level 5! Make sure you're in Level 5.");
                }
                else if (!enableBossMode)
                {
                    Debug.Log($"[EnemyDeploy] 💡 TIP: Boss mode is disabled! Check EnemyDeployManager Inspector.");
                }
                else if (_bossSpawned)
                {
                    Debug.Log($"[EnemyDeploy] 💡 TIP: Boss already spawned! Can only spawn once per level.");
                }
            }
        }

        // Regular spawn timer
        _spawnTimer += Time.deltaTime;
        if (_spawnTimer >= currentSpawnInterval)
        {
            _spawnTimer = 0f;
            Debug.Log($"[EnemyDeploy] 🕒 SPAWN TIMER TRIGGERED (Level {currentLevel}, Wave {_currentWave})");
            Debug.Log($"[EnemyDeploy] ⏱️  Spawn interval: {currentSpawnInterval:F1} seconds");
            Debug.Log($"[EnemyDeploy] 🎯 Attempting to spawn enemy unit...");
            TrySpawnEnemy();
        }

        // Mythic spawn timer (only for levels that support it)
        LevelConfig config = levelConfigs[currentLevel];
        if (config.canDeployMythic && mythicTroops.Count > 0)
        {
            _mythicTimer += Time.deltaTime;
            if (_mythicTimer >= mythicSpawnInterval)
            {
                _mythicTimer = 0f;
                
                // Check if we should deploy mythic (based on chance)
                float roll = Random.Range(0f, 100f);
                if (roll < config.mythicChance)
                {
                    TrySpawnMythic();
                }
            }
        }

        // Boost AI coins periodically based on level multiplier
        BoostAICoins();
    }

    private void UpdateWaveState()
    {
        if (currentLevel != 4 || !enableWaveProgression)
        {
            // Hide wave UI if not in level 4
            if (waveIndicatorPanel != null)
                waveIndicatorPanel.SetActive(false);
            return;
        }

        // Show wave UI for level 4
        if (waveIndicatorPanel != null)
            waveIndicatorPanel.SetActive(true);

        float elapsedTime = Time.time - _levelStartTime;

        // Update wave progression
        UpdateProgressiveDifficulty(elapsedTime);

        // Update wave progress bar and text
        UpdateWaveUI(elapsedTime);
    }
    /*
    /// <summary>
    /// Update wave progression (same spawn rate, just wave number increases)
    /// </summary>
    private void UpdateProgressiveDifficulty(float elapsedTime)
    {
        // Calculate current wave number based on time (increases every 60 seconds)
        int waveNumber = Mathf.FloorToInt(elapsedTime / waveTransitionInterval) + 1;

        // Update current wave number for UI display
        _currentWave = waveNumber;

        // Keep spawn interval constant (use level 4 base rate)
        float baseInterval = levelConfigs[4].spawnIntervalMultiplier * baseSpawnInterval;
        currentSpawnInterval = baseInterval; // No changes to spawn rate
    }
    */
    private void UpdateProgressiveDifficulty(float elapsedTime)
    {
        // Calculate current wave number based on time (increases every 60 seconds)
        int waveNumber = Mathf.FloorToInt(elapsedTime / waveTransitionInterval) + 1;
        _currentWave = waveNumber;

        // Calculate progress within current wave cycle
        float timeInCurrentWave = elapsedTime % waveTransitionInterval;
        bool isWaveActive = timeInCurrentWave >= 50f; // Last 10 seconds = active wave

        // Get base spawn interval for Level 4
        float baseInterval = levelConfigs[4].spawnIntervalMultiplier * baseSpawnInterval;

        // ✅ SPEED UP SPAWNS DURING ACTIVE WAVE (1.5x faster = divide interval by 1.5)
        if (isWaveActive)
        {
            currentSpawnInterval = baseInterval / 1.5f; // 1.5x faster spawns
            Debug.Log($"[EnemyDeploy] ⚡ WAVE ACTIVE - Spawn interval: {currentSpawnInterval:F1}s (base: {baseInterval:F1}s, 1.5x faster)");
        }
        else
        {
            currentSpawnInterval = baseInterval; // Normal spawn rate
        }
    }

    /// <summary>
    /// Update the wave indicator UI elements for progressive difficulty
    /// </summary>
    private void UpdateWaveUI(float elapsedTime)
    {
        if (waveIndicatorPanel == null || waveProgressBar == null || currentWaveText == null)
            return;

        // Calculate current wave number and progress within current wave
        int waveNumber = Mathf.FloorToInt(elapsedTime / waveTransitionInterval) + 1;
        float progressInCurrentWave = (elapsedTime % waveTransitionInterval) / waveTransitionInterval;

        // Calculate time in current wave for display
        float timeInCurrentWave = elapsedTime % waveTransitionInterval;
        
        // ✅ NEW LOGIC: Show countdown (50 seconds) then wave active (10 seconds)
        // Each 60-second cycle: 0-50s = countdown, 50-60s = wave active
        bool isWaveActive = timeInCurrentWave >= 50f;

        // ✅ FIX: TRIGGER SCREEN SHAKE when transitioning from countdown to active
        if (isWaveActive && !_lastFrameWasActive)
        {
            _lastFrameWasActive = true; // Mark as triggered
            
            Debug.Log($"[EnemyDeploy] 🌊 WAVE {waveNumber} ACTIVE! at {elapsedTime:F1}s");
            
            // Shake screen for wave activation
            StartCoroutine(ScreenShake(0.5f, 0.2f));
            // ✅ PLAY SMOOTH AUDIO (Level 4 Only)
            if (AudioManager.Instance != null)
            {
                // SFX upgrade cuma buat efek 'teng!', tapi loopnya pakai StartWaveOngoing
                AudioManager.Instance.PlaySFX(AudioManager.Instance.upgradeSFX); 
                
                // Fungsi ini ada Fade-In nya (diatur di AudioManager)
                AudioManager.Instance.StartWaveOngoing(); 
            }
            Debug.Log($"[EnemyDeploy] 🌋 Screen shake triggered for Wave {waveNumber}");
            
        }
        // Reset flag when wave ends
        else if (!isWaveActive && _lastFrameWasActive)
        {
            _lastFrameWasActive = false;
            // ✅ STOP SMOOTH AUDIO
            if (AudioManager.Instance != null)
            {
                // Fungsi ini ada Fade-Out nya (diatur di AudioManager)
                AudioManager.Instance.StopWaveOngoing(); 
            }
        }

        // Update text based on state
        if (isWaveActive)
        {
            // Show current wave number (last 10 seconds of cycle)
            currentWaveText.text = $"Wave {waveNumber}";

            // Set progress bar color to red (active wave)
            if (waveProgressFill != null)
                waveProgressFill.color = Color.red;
        }
        else
        {
            // ✅ Countdown to when wave becomes active (50 seconds from now)
            float timeUntilWaveActive = 50f - timeInCurrentWave;
            currentWaveText.text = $"Time to next wave: {Mathf.CeilToInt(timeUntilWaveActive)}s";

            // Set progress bar color to yellow (waiting)
            if (waveProgressFill != null)
                waveProgressFill.color = Color.yellow;
        }

        // Update progress bar value (shows progress within current wave)
        if (waveProgressBar != null)
        {
            waveProgressBar.value = progressInCurrentWave;
        }
    }

    private float _coinBoostTimer = 0f;
    private const float COIN_BOOST_INTERVAL = 2.5f;

    private void BoostAICoins()
    {
        _coinBoostTimer += Time.deltaTime;
        if (_coinBoostTimer >= COIN_BOOST_INTERVAL)
        {
            _coinBoostTimer = 0f;

            LevelConfig config = levelConfigs[currentLevel];
            int boostAmount = Mathf.RoundToInt(10 * config.coinGenerationMultiplier);

            if (CoinManager.Instance != null)
            {
                CoinManager.Instance.AddEnemyCoins(boostAmount);
            }
        }
    }

    private void TrySpawnEnemy()
    {
        // Check if AI has enough coins
        if (!CoinManager.Instance.TrySpendEnemyCoins(currentTroopCost))
        {
            return;
        }

        TroopData selectedTroop = null;

        // 🔹 MODE TESTING: use 1 troop only
        if (GameDebugConfig.IsDebugAllowed && debugUseSingleTroop && debugSingleTroop != null)
        {
            selectedTroop = debugSingleTroop;
        }
        else
        {
            // Select troop based on rarity weights for current level
            TroopRarity balanced = GetBalancedRarity();
            selectedTroop = GetTroopByRarity(balanced);
            
            //selectedTroop = SelectTroopByRarity();
        }

        // Select troop based on rarity weights for current level
        // TroopData selectedTroop = SelectTroopByRarity();

        if (selectedTroop == null)
        {
            Debug.LogWarning("[EnemyDeploy] No valid troop selected!");
            CoinManager.Instance.AddEnemyCoins(currentTroopCost); // Refund
            return;
        }

        SpawnTroop(selectedTroop);
    }

    private void TrySpawnMythic()
    {
        if (mythicTroops.Count == 0)
            return;

        // Mythic units cost more
        int mythicCost = currentTroopCost * 5;

        if (!CoinManager.Instance.TrySpendEnemyCoins(mythicCost))
        {
            Debug.Log($"[EnemyDeploy] Not enough coins for Mythic (need {mythicCost})");
            return;
        }

        // Pick random mythic
        TroopData mythicTroop = mythicTroops[Random.Range(0, mythicTroops.Count)];
        SpawnTroop(mythicTroop, true);
    }

    private TroopData SelectTroopByRarity()
    {
        LevelConfig config = levelConfigs[currentLevel];

        // Get troops grouped by rarity
        var troopsByRarity = availableEnemyTroops
            .Where(t => t != null)
            .GroupBy(t => t.rarity)
            .ToDictionary(g => g.Key, g => g.ToList());

        // Calculate total weight
        float totalWeight = config.rarityWeights.Values.Sum();
        float roll = Random.Range(0f, totalWeight);

        // Select rarity based on weights
        float cumulative = 0f;
        TroopRarity selectedRarity = TroopRarity.Common;

        foreach (var kvp in config.rarityWeights)
        {
            cumulative += kvp.Value;
            if (roll < cumulative)
            {
                selectedRarity = kvp.Key;
                break;
            }
        }

        // Get troops of selected rarity
        if (troopsByRarity.ContainsKey(selectedRarity) && troopsByRarity[selectedRarity].Count > 0)
        {
            List<TroopData> candidates = troopsByRarity[selectedRarity];
            return candidates[Random.Range(0, candidates.Count)];
        }

        // Fallback to any available troop
        Debug.LogWarning($"[EnemyDeploy] No troops of rarity {selectedRarity}, using fallback");
        return availableEnemyTroops[Random.Range(0, availableEnemyTroops.Count)];
    }

    private void SpawnTroop(TroopData data, bool isMythic = false)
    {
        if (data == null || (data.enemyPrefab == null && data.playerPrefab == null))
        {
            Debug.LogWarning("[EnemyDeploy] Invalid troop data or missing prefabs.");
            return;
        }

        GameObject prefabToUse = data.enemyPrefab != null ? data.enemyPrefab : data.playerPrefab;
        GameObject enemyObj = Instantiate(prefabToUse, enemySpawnPoint.position, Quaternion.identity);

        // ✅ SCALE UP BOSS UNITS
        if (data.rarity == TroopRarity.Boss)
        {
            float bossScaleMultiplier = 5.0f; // Make boss 500% larger (5x bigger)
            enemyObj.transform.localScale *= bossScaleMultiplier;
            Debug.Log($"[EnemyDeploy] 🏰 Boss {data.displayName} scaled up by {bossScaleMultiplier}x (new scale: {enemyObj.transform.localScale})");
        }

        Enemy enemyUnit = enemyObj.GetComponent<Enemy>();
        if (enemyUnit != null)
        {
            enemyUnit.SetTroopData(data);
            enemyUnit.SetTargetTower(playerTower);

            string mythicTag = isMythic ? " 🌟 MYTHIC 🌟" : "";
            Debug.Log($"[EnemyDeploy] Level {currentLevel} spawned {data.displayName} ({data.rarity}){mythicTag}");

            // Record spawn for balancing system
            SpawnRateBalancer.Instance.RecordSpawn(data.rarity);

            // Activate reactive boost if enemy spawns high-rarity unit
            if (data.rarity == TroopRarity.Epic || data.rarity == TroopRarity.Legendary)
            {
                Debug.Log($"[EnemyDeploy] 🔔 HIGH-RARITY ENEMY SPAWN DETECTED: {data.displayName} ({data.rarity})");
                Debug.Log($"[EnemyDeploy] 🎯 This will activate reactive balancing for the player!");
                SpawnRateBalancer.Instance.ActivateReactiveBoost(data.rarity);
            }
        }
        else
        {
            Debug.LogWarning($"[EnemyDeploy] Spawned '{data.displayName}' but no Enemy component found.");
        }
    }

    
   public void SpawnSpecificEnemy(TroopData troop, bool ignoreTutorial = false)
{
    if (!ignoreTutorial && tutorialActive) return; // normal AI block

    if (troop == null || enemySpawnPoint == null) return;

    GameObject prefab = troop.enemyPrefab;
    if (prefab == null)
    {
        Debug.LogWarning($"[EnemyDeployManager] TroopData '{troop.displayName}' has no prefab.");
        return;
    }

    GameObject enemyObj = Instantiate(prefab, enemySpawnPoint.position, Quaternion.identity);
    Enemy enemyUnit = enemyObj.GetComponent<Enemy>();
    if (enemyUnit != null)
    {
        enemyUnit.SetTroopData(troop);

        if (playerTower != null)
            enemyUnit.SetTargetTower(playerTower);
        else
            Debug.LogError("[EnemyDeployManager] Player tower reference is missing!");
    }
}

    // Public method to get current difficulty info (useful for UI)
    public string GetDifficultyInfo()
    {
        if (!levelConfigs.ContainsKey(currentLevel))
            return "Unknown Level";

        LevelConfig config = levelConfigs[currentLevel];
        string mythicStatus = config.canDeployMythic ? "YES" : "NO";

        return $"Level {currentLevel}\n" +
               $"Spawn Speed: {(1f / config.spawnIntervalMultiplier):F1}x\n" +
               $"AI Coins: +{config.coinGenerationMultiplier:F1}x\n" +
               $"Mythic Units: {mythicStatus}";
    }

    private void CheckBossTrigger()
    {
        Debug.Log($"[EnemyDeploy] 🔍 CheckBossTrigger called - _bossSpawned: {_bossSpawned}, bossTroop: {bossTroop?.name ?? "NULL"}");

        if (_bossSpawned)
        {
            Debug.Log("[EnemyDeploy] ⚠️ Boss already spawned, skipping check");
            return; // Boss already spawned
        }

        if (bossTroop == null)
        {
            Debug.LogWarning("[EnemyDeploy] ⚠️ Boss troop not assigned in Inspector! Cannot spawn boss.");
            return;
        }

        // Find the enemy tower
        Tower enemyTower = GameObject.FindObjectsOfType<Tower>()
            .FirstOrDefault(t => t.owner == Tower.TowerOwner.Enemy);

        if (enemyTower == null)
        {
            Debug.LogWarning("[EnemyDeploy] ⚠️ Enemy tower not found for boss trigger check!");
            return;
        }

        // Check if tower HP is at or below the trigger percentage
        float currentHPPercent = (float)enemyTower.currentHealth / enemyTower.maxHealth;
        float currentHPPercentDisplay = currentHPPercent * 100f;
        float triggerPercentDisplay = bossTriggerHPPercent * 100f;

        Debug.Log($"[EnemyDeploy] 👀 Boss HP Check - Tower: {enemyTower.currentHealth}/{enemyTower.maxHealth} ({currentHPPercentDisplay:F1}%), Trigger: {triggerPercentDisplay:F1}%, Condition: {currentHPPercent:F3} <= {bossTriggerHPPercent:F3} = {currentHPPercent <= bossTriggerHPPercent}");

        if (currentHPPercent <= bossTriggerHPPercent)
        {
            Debug.Log($"[EnemyDeploy] 🎯 BOSS TRIGGER ACTIVATED! Tower HP at {currentHPPercentDisplay:F1}% (threshold: {triggerPercentDisplay:F1}%) - IMMEDIATE PAUSE & BOSS SUMMON!");
            SpawnBoss();
        }
        else
        {
            // Only log when HP is close to threshold (every few checks to avoid spam)
            if (currentHPPercent <= bossTriggerHPPercent + 0.1f) // Within 10% of threshold
            {
                Debug.Log($"[EnemyDeploy] ⏳ Boss trigger approaching - need tower HP <= {triggerPercentDisplay:F1}% (currently {currentHPPercentDisplay:F1}%)");
            }
        }
    }

    private void SpawnBoss()
    {
        Debug.Log($"[EnemyDeploy] 👑 SpawnBoss called - _bossSpawned: {_bossSpawned}, bossTroop: {bossTroop?.name ?? "NULL"}");

        if (_bossSpawned || bossTroop == null)
        {
            Debug.Log($"[EnemyDeploy] ⚠️ SpawnBoss aborted - _bossSpawned: {_bossSpawned}, bossTroop null: {bossTroop == null}");
            return;
        }

        _bossSpawned = true;
        _bossBattleActive = true; // Pause enemy deployment during boss battle

        Debug.Log($"[EnemyDeploy] 👑 BOSS SPAWN TRIGGERED! (Level 5) - Enemy deployment PAUSED");
        Debug.Log($"[EnemyDeploy] 🏰 Enemy tower HP dropped to {(bossTriggerHPPercent * 100):F0}%, spawning boss!");
        Debug.Log($"[EnemyDeploy] 🎭 Boss UI - Panel: {bossSummonPanel?.name ?? "NULL"}, Text: {bossSummonText?.name ?? "NULL"}");

        // Dramatic pause when boss spawns
        StartCoroutine(BossSpawnPauseSequence());
    }

    /// <summary>
    /// Check if the boss has been defeated and resume enemy deployment
    /// </summary>
    private void CheckBossDefeat()
    {
        // Check if any boss units are still alive
        bool bossStillAlive = Enemy.aliveEnemies.Any(enemy =>
            enemy != null &&
            enemy.GetTroopData() != null &&
            enemy.GetTroopData().rarity == TroopRarity.Boss);

        if (!bossStillAlive && _bossBattleActive)
        {
            _bossBattleActive = false;
            // Stop Boss Music (Smooth Fade Out)
            if (AudioManager.Instance != null) 
                AudioManager.Instance.StopBossMusic();

            Debug.Log("[EnemyDeploy] 🏆 BOSS DEFEATED! Enemy deployment RESUMED");
        }
    }

    private IEnumerator BossSpawnPauseSequence()
    {
        Debug.Log("[EnemyDeploy] ⏸️ IMMEDIATE BOSS SPAWN SEQUENCE - PAUSING GAME!");

        // IMMEDIATE PAUSE - Game stops instantly
        Time.timeScale = 0f;
        Debug.Log("[EnemyDeploy] 🛑 GAME PAUSED - Time.timeScale = 0");

        // Show boss summon UI instantly
        if (bossSummonPanel != null)
        {
            bossSummonPanel.SetActive(true);
            Debug.Log("[EnemyDeploy] 📋 Boss summon panel displayed IMMEDIATELY");
        }

        if (bossSummonText != null)
        {
            bossSummonText.text = "BOSS SUMMONED";
            bossSummonText.gameObject.SetActive(true);
            Debug.Log("[EnemyDeploy] 📝 Boss summon text displayed IMMEDIATELY: 'BOSS SUMMONED'");
        }

        // Spawn the boss DURING the pause (while screen is frozen)
        Debug.Log("[EnemyDeploy] 🏰 Spawning boss during pause...");
        SpawnTroop(bossTroop, false); // isMythic = false (boss spawns as regular enemy)

        // ✅ PLAY SMOOTH AUDIO (Level 5 Only)
        if (AudioManager.Instance != null)
        {
            // Jangan pakai PlaySFX biasa, pakai fungsi Boss yang sudah ada Fade-In
            AudioManager.Instance.PlayBossSummoned(); 
            Debug.Log("[EnemyDeploy] 🔊 Boss music started (Smooth)");
        }
        

        // Start screen shake effect
        StartCoroutine(ScreenShake(2f, 0.3f));
        Debug.Log("[EnemyDeploy] 🌋 Screen shake effect started");

        // Dramatic 2-second pause with boss on screen
        Debug.Log("[EnemyDeploy] ⏳ Holding pause for 2 seconds with boss visible...");
        yield return new WaitForSecondsRealtime(2f);

        // Hide the summon UI
        if (bossSummonPanel != null)
        {
            bossSummonPanel.SetActive(false);
            Debug.Log("[EnemyDeploy] 📋 Boss summon panel hidden");
        }

        if (bossSummonText != null)
        {
            bossSummonText.gameObject.SetActive(false);
            Debug.Log("[EnemyDeploy] 📝 Boss summon text hidden");
        }

        // RESUME GAME (kembali ke kecepatan pilihan pemain; jangan buka pause kalau game sudah selesai)
        if (GameManager.Instance == null)
            Time.timeScale = 1f;
        else if (!GameManager.Instance.IsGameOver())
            Time.timeScale = GameManager.Instance.GetCurrentSpeedMultiplier();
        Debug.Log("[EnemyDeploy] ▶️ BOSS SPAWN COMPLETE - GAME RESUMED! Boss battle begins!");
    }

    /// <summary>
    /// Creates a screen shake effect by moving the main camera
    /// </summary>
    /// <param name="duration">How long the shake lasts in seconds</param>
    /// <param name="magnitude">How intense the shake is</param>
    private IEnumerator ScreenShake(float duration, float magnitude)
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            Debug.LogWarning("[EnemyDeploy] ⚠️ No main camera found for screen shake effect");
            yield break;
        }

        Vector3 originalPosition = mainCamera.transform.position;
        float elapsed = 0f;

        Debug.Log($"[EnemyDeploy] 🌋 Starting screen shake - Duration: {duration}s, Magnitude: {magnitude}");

        while (elapsed < duration)
        {
            // Generate random shake offset
            float x = Random.Range(-1f, 1f) * magnitude;
            float y = Random.Range(-1f, 1f) * magnitude;

            mainCamera.transform.position = originalPosition + new Vector3(x, y, 0f);

            elapsed += Time.unscaledDeltaTime; // Use unscaled time since game is paused
            yield return null;
        }

        // Reset camera position
        mainCamera.transform.position = originalPosition;
        Debug.Log("[EnemyDeploy] 🌋 Screen shake completed - camera reset to original position");
    }
}