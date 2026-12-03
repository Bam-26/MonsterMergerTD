using UnityEngine;
using TMPro;

public class CoinManager : MonoBehaviour
{
    // Singleton biar gampang diakses dari Tower dan script lain
    public static CoinManager Instance { get; private set; }

    [Header("Player Coins")]
    public int playerCoins = 0;
    public TextMeshProUGUI playerCoinText;   // UI buat player 

    [Header("AI Coins (no UI)")]
    public int enemyCoins = 0;               

    private void Awake()
    {
        // Setup singleton
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        UpdatePlayerUI();
        // AddPlayerCoins(99999); // Removed initial coin boost - player starts with 0 coins
    }

    // player coin
    public void AddPlayerCoins(int amount)
    {
        if (amount <= 0) return;

        playerCoins += amount;

        // Debug di console
        // Debug.Log($"[PLAYER COIN] +{amount} → total: {playerCoins}");

        UpdatePlayerUI();

        if (GachaManager.Instance != null)
            GachaManager.Instance.UpdateUpgradeUI();
    }

    public bool TrySpendPlayerCoins(int cost)
    {
        if (playerCoins < cost)
        {
            Debug.Log($"[PLAYER COIN] NOT ENOUGH (need {cost}, has {playerCoins})");
            return false;
        }

        playerCoins -= cost;
        // Debug.Log($"[PLAYER COIN] SPEND {cost} → remaining: {playerCoins}");
        UpdatePlayerUI();

        if (GachaManager.Instance != null)
            GachaManager.Instance.UpdateUpgradeUI();

        return true;
    }

    private void UpdatePlayerUI()
    {
        if (playerCoinText != null)
        {
            playerCoinText.text = playerCoins.ToString();
        }
    }

    // ai coin
    public void AddEnemyCoins(int amount)
    {
        if (amount <= 0) return;

        enemyCoins += amount;

        // buat liat cara kerja AI
        // Debug.Log($"[AI COIN] +{amount} → total: {enemyCoins}");
    }

    public bool TrySpendEnemyCoins(int cost)
    {
        if (enemyCoins < cost)
        {
            Debug.Log($"[AI COIN] NOT ENOUGH (need {cost}, has {enemyCoins})");
            return false;
        }

        enemyCoins -= cost;
        // Debug.Log($"[AI COIN] SPEND {cost} → remaining: {enemyCoins}");
        return true;
    }

    /// <summary>
    /// Reset hanya koin pemain. Dipakai saat tutorial selesai → gameplay sungguhan dimulai,
    /// supaya koin awal AI (diberikan EnemyDeployManager saat Start) tidak ikut terhapus.
    /// </summary>
    public void ResetPlayerCoins()
    {
        playerCoins = 0;
        UpdatePlayerUI();
        Debug.Log("[COIN] Reset player coins");
    }

    public void ResetCoins()
    {
        playerCoins = 0;
        enemyCoins = 0;
        UpdatePlayerUI();
        Debug.Log("[COIN] Reset coins for new game/level");
    }
}
