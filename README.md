# Monster Merger TD 1

A 2D tower-defense game in Unity where you summon creatures through a gacha system, merge them into stronger and rarer units, and defend your tower across levels, bosses and changing weather.

![Gameplay](docs/gameplay.gif)
<!-- TODO: add a short GIF or screenshot at docs/gameplay.gif, or drag a trailer video into this README on GitHub -->

▶ **[Watch the trailer](#)** · 🎮 **[Play on itch.io](#)** <!-- TODO: add links -->

---

## Features

- **Gacha summons:** spend coins to summon troops across rarity tiers.
- **Merging:** combine troops into stronger units, including Mythic recipes.
- **Tower defense combat:** deploy troops, fight enemy waves and boss battles.
- **Dynamic weather:** Sunny, Fog and Acid Rain change how a level plays.
- **Progression:** coins, gems, a troop shop with upgrades, level select, tutorial and story dialogue.
- **Persistent saves:** progress, upgrades and audio settings are saved between sessions.

## Built with

- Unity 2022.3.62f2 (LTS)
- C#
- TextMesh Pro

## How to run

1. Install **Unity 2022.3.62f2** through Unity Hub.
2. Clone this repository and open the project folder in Unity Hub.
3. Open the main menu scene in `Assets/Scenes` and press **Play**.

---

## Project history

This project has two stints.

### Stint 1 · Team project (Nov 2025 – Jan 2026) · tag `v1.0`

Built as a 4-person team final project. The original repository is
[knshielim/GAMEDEV](https://github.com/knshielim/GAMEDEV); tag [`v1.0`](../../tree/v1.0) in this fork is that version, unchanged.

### Stint 2 · Solo update (2026) · Beatrice Aurelia

After the course ended I came back to the project to make the save system reliable and the code safer:

- **Rewrote the save system** (`SaveSystem`, `PersistenceManager`): atomic writes through temp files, validated backups with recovery, and a reset journal so a crash mid-reset can never bring back old progress or wipe valid data.
- **Save file validation:** schema checks before loading (types, duplicate keys, number limits, legacy defaults), so a corrupted file is rejected and a valid backup is used instead.
- **Safer singletons:** managers clean up on destroy, and reset logic skips destroyed Unity objects, removing `MissingReferenceException` crashes after leaving the shop.
- **Debug tools** limited to the Editor and Development builds (weather, coins, boss and reset shortcuts behind `Ctrl+Shift`).
- **Automated tests** in [`Tests/BatchA`](Tests/BatchA): 56 scenarios run in Release, Development and Editor configurations (168 runs), plus syntax checks across 53 scripts and fault-injection tests for interrupted writes and locked files.

Run the tests from the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tests/BatchA/Run.ps1
```

---

## Credits

| Contributor | Role |
|---|---|
| [@knshielim](https://github.com/knshielim) | <!-- TODO: role, e.g. project setup, environment, sprites and animations --> |
| [@GlazeProgramming](https://github.com/GlazeProgramming) | <!-- TODO: role --> |
| Beatrice Aurelia ([@Bam-26](https://github.com/Bam-26)) | <!-- TODO: role in the team version -->; solo update (save system, tests) |
| [@Benlyst](https://github.com/Benlyst) | <!-- TODO: role --> |
