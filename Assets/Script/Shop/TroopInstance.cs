using UnityEngine;
using TMPro;


public class TroopInstance
{
    public TroopData data; 
    public int level;   
    public int currentHealth;
    public int currentAttack;
    public float currentMoveSpeed;

    public TroopInstance(TroopData baseData)
    {
        data = baseData;
        // Load saved level or default to base level

        if (PersistenceManager.Instance != null)
        {
            level = PersistenceManager.Instance.GetTroopLevel(data.id);
        }
        else
        {
            // Fallback kalau test scene tanpa Manager
            level = baseData.level; 
            // Debug.LogWarning("PersistenceManager tidak ditemukan! Menggunakan level default.");
        }

        ApplyLevelStats();
    }

    public void LevelUp()
    {
        if (level >= 5) return;

        level++;

        // Update stats in this object
        ApplyLevelStats();
        
        // Save to JSON
        if (PersistenceManager.Instance != null)
        {
            PersistenceManager.Instance.SetTroopLevel(data.id, level);
            PersistenceManager.Instance.SaveGame();
        }

    }

    public void ResetLevel()
    {
        level = 1;

        // --- UPDATE STATS ---
        ApplyLevelStats();

        // --- Save to JSON ---
        if (PersistenceManager.Instance != null)
        {
            PersistenceManager.Instance.SetTroopLevel(data.id, level);
            PersistenceManager.Instance.SaveGame();
            // Debug.Log($"[TroopInstance] Reset {data.id} to Level 1 (Saved to JSON)");
        }
    }

    private void ApplyLevelStats()
    {
        var stats = GetStatsForLevel(data, level);
        currentHealth = Mathf.RoundToInt(stats.hp);
        currentAttack = Mathf.RoundToInt(stats.atk);
        currentMoveSpeed = stats.spd;
        /*
        // Start from base stats
        currentHealth = data.maxHealth;
        currentAttack = data.attack;
        currentMoveSpeed = data.moveSpeed;

        // Apply cumulative HP & Attack increments
        for (int i = 2; i <= level; i++)
        {
            int incrementIndex = i - 2; // level 2 -> index 0
            if (incrementIndex < statIncrements.Length)
            {
                currentHealth += statIncrements[incrementIndex];
                currentAttack += statIncrements[incrementIndex];
            }

            // Movement speed increments per level above 1
            currentMoveSpeed += moveSpeedIncrementPerLevel;
        }
        */
    }

    public static (float hp, float atk, float spd) GetStatsForLevel(TroopData data, int lvl)
    {
        // Rumus: Base * (1 + (Level - 1) * 20%)
        // Level 1 = 100% (Base)
        // Level 2 = 120%
        // ...
        // Level 5 = 180%
        float multiplier = 1.0f + ((lvl - 1) * 0.2f); 

        float finalHp = data.maxHealth * multiplier;
        float finalAtk = data.attack * multiplier;
        
        // Speed dikasih bonus dikit aja (5% per level) biar animasi jalan gak aneh
        float finalSpd = data.moveSpeed * (1.0f + ((lvl - 1) * 0.05f));

        return (finalHp, finalAtk, finalSpd);
    }
    public int GetUpgradeCost()
    {
        // Boss or max level cannot be upgraded
        if (data.rarity == TroopRarity.Boss || level >= 5)
            return -1;

        // Cost table per rarity (rows = rarity, columns = level 1→2, 2→3, etc.)
        int[,] costTable = new int[5,4]
        {
            // Common
            {1, 5, 10, 20},
            // Rare
            {2, 10, 15, 20},
            // Epic
            {5, 15, 30, 50},
            // Legendary
            {10, 30, 50, 75},
            // Mythic
            {20, 35, 75, 100}
        };

        // Map rarity to row index
        int rarityIndex = data.rarity switch
        {
            TroopRarity.Common => 0,
            TroopRarity.Rare => 1,
            TroopRarity.Epic => 2,
            TroopRarity.Legendary => 3,
            TroopRarity.Mythic => 4,
            _ => 0
        };

        // Current level is 1-4 for upgrade (level 5 = max)
        int cost = costTable[rarityIndex, level - 1]; // level-1 because array starts at index 0
        return cost;
    }


    public bool TryUpgradeWithGems()
    {
        int cost = GetUpgradeCost();

        if (cost < 0)
            return false;

        if (GemManager.Instance == null)
            return false;

        if (!GemManager.Instance.HasEnoughTotalGem(cost))
            return false;

        if (level >= 5)
            return false;

        PersistenceManager pm = PersistenceManager.Instance;
        SaveData saveData = pm != null ? pm.GetData() : null;

        if (saveData != null)
        {
            // Gem berkurang dan level naik harus tersimpan BERSAMAAN dalam satu kali tulis.
            // Sebelumnya: gem disimpan dulu, lalu level disimpan terpisah → kalau tulis kedua
            // gagal / game tertutup di antaranya, gem hilang tanpa level naik.
            if (saveData.troopLevels == null)
                saveData.troopLevels = new System.Collections.Generic.Dictionary<string, int>();

            int oldSavedGem = saveData.totalGem;
            bool hadSavedLevel = saveData.troopLevels.TryGetValue(data.id, out int oldSavedLevel);

            int newGem = GemManager.Instance.totalGem - cost;
            int newLevel = level + 1;

            saveData.totalGem = newGem;
            saveData.troopLevels[data.id] = newLevel;

            if (!pm.SaveGame())
            {
                // Gagal tulis → kembalikan data di memori, jangan potong gem
                saveData.totalGem = oldSavedGem;
                if (hadSavedLevel) saveData.troopLevels[data.id] = oldSavedLevel;
                else saveData.troopLevels.Remove(data.id);

                Debug.LogError($"[TroopInstance] Upgrade {data.id} gagal disimpan - gem tidak dipotong.");
                return false;
            }

            // Tersimpan → baru terapkan ke runtime (setter totalGem memperbarui UI)
            GemManager.Instance.totalGem = newGem;
            level = newLevel;
            ApplyLevelStats();
            return true;
        }

        // Fallback (tanpa PersistenceManager): perilaku lama
        // Spend gems
        if (!GemManager.Instance.SpendTotalGem(cost))
            return false;

        // Upgrade troop
        LevelUp();
        return true;
    }

}
