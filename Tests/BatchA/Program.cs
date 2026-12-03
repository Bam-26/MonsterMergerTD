using System;
using System.IO;
using System.Reflection;
using UnityEngine;

public static class Program
{
    private static string root;
    private static int count;
    private static string SavePath => Path.Combine(Application.persistentDataPath, "save.json");
    private static SaveData Progress(int gems)
    {
        var d = new SaveData { totalGem = gems, maxUnlockedLevel = 4, isTutorialCompleted = true,
            masterVolume = 0.2f, musicVolume = 0.4f, sfxVolume = 0.6f };
        d.troopLevels["Slime_Blue"] = 3;
        d.seenDialogues.Add("Backstory");
        d.completedLevels.Add(1);
        return d;
    }
    private static void Check(bool value, string message)
    { if (!value) throw new Exception(message); }
    private static void Case(string name, Action test)
    {
        Application.persistentDataPath = Path.Combine(root, (++count).ToString());
        Directory.CreateDirectory(Application.persistentDataPath);
        SaveSystem.FaultPoint = null;
        GemManager.Instance = null; TroopDatabase.Instance = null; AudioManager.Instance = null;
        typeof(ShopManager).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { null });
        try { test(); Console.WriteLine("PASS " + name); }
        finally { SaveSystem.FaultPoint = null; }
    }
    private static void Call(object target, string method)
    { target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null); }
    public static int Main(string[] args)
    {
        try { return Run(args); }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { SaveSystem.FaultPoint = null; }
    }
    private static int Run(string[] args)
    {
        if (args.Length != 1 || !Path.GetFileName(args[0]).StartsWith("MonsterMergerTD-BatchA-"))
            throw new Exception("An isolated BatchA temporary directory is required.");
        root = Path.GetFullPath(args[0]);
        Case("missing differs from failed", () => {
            Check(SaveSystem.LoadFromDisk().totalGem == 0, "fresh data");
            Check(SaveSystem.LastLoadStatus == SaveSystem.LoadStatus.Missing && !SaveSystem.WritesBlocked, "status");
        });
        Case("round trip existing version-1 fields", () => {
            Check(SaveSystem.SaveToDisk(Progress(123)), "save");
            var d = SaveSystem.LoadFromDisk();
            Check(d.totalGem == 123 && d.troopLevels["Slime_Blue"] == 3 && d.completedLevels[0] == 1 && d.isTutorialCompleted, "progress");
            Check(d.masterVolume == 0.2f && d.seenDialogues[0] == "Backstory", "preferences");
        });
        Case("second save retains previous valid primary", () => {
            Check(SaveSystem.SaveToDisk(Progress(12)) && SaveSystem.SaveToDisk(Progress(34)), "saves");
            Check(File.Exists(SavePath + ".bak") && !File.Exists(SavePath + ".tmp"), "artifacts");
            Check(File.ReadAllText(SavePath + ".bak").Contains("12"), "backup value");
        });
        Case("corrupt primary recovers backup and preserves it on next write", () => {
            SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34));
            File.WriteAllText(SavePath, "{broken");
            Check(SaveSystem.LoadFromDisk().totalGem == 12 && SaveSystem.LastLoadStatus == SaveSystem.LoadStatus.RecoveredBackup, "recovery");
            Check(SaveSystem.SaveToDisk(Progress(56)), "post-recovery save");
            File.WriteAllText(SavePath, "null");
            Check(SaveSystem.LoadFromDisk().totalGem == 12, "backup must not contain corrupt primary");
        });
        Case("missing primary recovers backup", () => {
            SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34)); File.Delete(SavePath);
            Check(SaveSystem.LoadFromDisk().totalGem == 12, "missing primary recovery");
        });
        Case("both corrupt block default and later valid writes", () => {
            File.WriteAllText(SavePath, "{}"); File.WriteAllText(SavePath + ".bak", "bad");
            Check(SaveSystem.LoadFromDisk() == null && SaveSystem.LastLoadStatus == SaveSystem.LoadStatus.Failed, "failed load");
            Check(!SaveSystem.SaveToDisk(new SaveData()) && !SaveSystem.SaveToDisk(Progress(99)), "blocked");
            Check(File.ReadAllText(SavePath) == "{}" && File.ReadAllText(SavePath + ".bak") == "bad", "preserved");
        });
        Case("primary read sharing failure never becomes new game", () => {
            SaveSystem.SaveToDisk(Progress(12));
            using (var locked = new FileStream(SavePath, FileMode.Open, FileAccess.Read, FileShare.None))
                Check(SaveSystem.LoadFromDisk() == null && SaveSystem.WritesBlocked, "sharing failure");
            Check(SaveSystem.LoadFromDisk().totalGem == 12 && !SaveSystem.WritesBlocked, "retry");
        });
        Case("locked temporary write leaves primary and backup intact", () => {
            SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34));
            var original = File.ReadAllText(SavePath); var backup = File.ReadAllText(SavePath + ".bak");
            using (var locked = new FileStream(SavePath + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
                Check(!SaveSystem.SaveToDisk(Progress(56)), "write should fail");
            Check(File.ReadAllText(SavePath) == original && File.ReadAllText(SavePath + ".bak") == backup, "preserved");
        });
        Case("locked primary replacement leaves primary readable", () => {
            SaveSystem.SaveToDisk(Progress(12));
            using (var locked = new FileStream(SavePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                Check(!SaveSystem.SaveToDisk(Progress(34)), "replace failure");
            Check(SaveSystem.LoadFromDisk().totalGem == 12, "old primary");
        });
        Case("legacy save without completedLevels loads", () => {
            SaveSystem.SaveToDisk(Progress(12));
            var json = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(SavePath)); json.Remove("completedLevels");
            File.WriteAllText(SavePath, json.ToString());
            Check(SaveSystem.LoadFromDisk().completedLevels.Count == 0, "optional legacy field");
        });
        Case("mismatched troop arrays are corruption", () => {
            SaveSystem.SaveToDisk(Progress(12));
            var json = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(SavePath)); json["troopLvls"] = new Newtonsoft.Json.Linq.JArray();
            File.WriteAllText(SavePath, json.ToString());
            Check(SaveSystem.LoadFromDisk() == null && SaveSystem.WritesBlocked, "reject mismatch");
        });
        Case("unsupported version is preserved", () => {
            var d = Progress(12); d.version = 2;
            Check(!SaveSystem.SaveToDisk(d) && !File.Exists(SavePath), "reject future format");
        });
        Case("orphan valid temp is promoted before next write", () => {
            SaveSystem.SaveToDisk(Progress(12)); File.Move(SavePath, SavePath + ".tmp");
            Check(SaveSystem.LoadFromDisk().totalGem == 12 && File.Exists(SavePath), "promote");
            Check(SaveSystem.LastLoadStatus == SaveSystem.LoadStatus.RecoveredTemporary, "status");
        });
        Case("invalid orphan temp is failure, not new data", () => {
            File.WriteAllText(SavePath + ".tmp", "broken");
            Check(SaveSystem.LoadFromDisk() == null && SaveSystem.WritesBlocked, "block");
        });
        Case("explicit reset clears old recovery, retains preferences", () => {
            SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34));
            Check(SaveSystem.ResetProgressOnDisk(new SaveData { masterVolume = 0.2f }), "reset");
            Check(!File.Exists(SavePath + ".bak") && !File.Exists(SavePath + ".tmp"), "old recovery removed");
            Check(SaveSystem.LoadFromDisk().masterVolume == 0.2f && SaveSystem.LoadFromDisk().totalGem == 0, "reset persisted");
            SaveSystem.SaveToDisk(new SaveData()); File.WriteAllText(SavePath, "bad");
            Check(SaveSystem.LoadFromDisk().totalGem == 0 && SaveSystem.LoadFromDisk().troopLevels.Count == 0, "cannot resurrect old progress");
        });
        Case("explicit reset may unblock corrupt saves", () => {
            File.WriteAllText(SavePath, "bad"); SaveSystem.LoadFromDisk();
            Check(SaveSystem.ResetProgressOnDisk(new SaveData()) && !SaveSystem.WritesBlocked, "reset unblocks");
        });
        Case("delete removes primary temp backup", () => {
            SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34)); File.WriteAllText(SavePath + ".tmp", "bad");
            Check(SaveSystem.DeleteSave() && Directory.GetFiles(Application.persistentDataPath).Length == 0, "delete all");
            Check(SaveSystem.LoadFromDisk().totalGem == 0 && SaveSystem.LastLoadStatus == SaveSystem.LoadStatus.Missing, "fresh");
        });
        Case("failed reset retains live data and gem balance", () => {
            SaveSystem.SaveToDisk(Progress(12));
            var pm = new PersistenceManager(); pm.LoadGame(); PersistenceManagerInstance(pm);
            GemManager.Instance = new GemManager { totalGem = 12 };
            using (var locked = new FileStream(SavePath + ".reset.tmp", FileMode.Create, FileAccess.Write, FileShare.None))
                Check(!pm.ResetProgress(), "reset failure");
            Check(pm.GetData().totalGem == 12 && GemManager.Instance.totalGem == 12, "live data unchanged");
        });
        Case("reset synchronizes manager UI events and cache refresh without grants", () => {
            SaveSystem.SaveToDisk(Progress(123));
            var pm = new PersistenceManager(); pm.LoadGame(); PersistenceManagerInstance(pm);
            var gem = new GemManager { totalGem = 123, levelGem = 5 }; GemManager.Instance = gem;
            TroopDatabase.Instance = new TroopDatabase { allTroops = new[] { new TroopData() } };
            var shop = CreateShop(); AudioManager.Instance = new AudioManager();
            Check(shop.GetOrCreateInstance(shop.shopTroops[0]).level == 3, "pre-reset cached troop");
            int total = -1, level = -1;
            Action<int> t = x => total = x, l = x => level = x;
            GemManager.OnTotalGemChanged += t; GemManager.OnLevelGemChanged += l;
            Check(pm.ResetProgress(), "reset");
            GemManager.OnTotalGemChanged -= t; GemManager.OnLevelGemChanged -= l;
            Check(gem.totalGem == 0 && gem.levelGem == 0 && total == 0 && level == 0 && gem.IsInitialized, "gem state/events");
            Call(gem, "Start");
            Check(gem.totalGem == 0, "no reinitialization grant");
            Check(TroopDatabase.Instance.troopInstances["Slime_Blue"].level == 1 &&
                shop.GetOrCreateInstance(shop.shopTroops[0]).level == 1 && !shop.upgradeButton.interactable, "real cache/UI reset");
            Check(pm.GetData().masterVolume == 0.25f && pm.GetData().completedLevels.Count == 0 && !pm.IsTutorialCompleted(), "preferences/progress");
            Check(!gem.SpendTotalGem(1), "old balance cannot be spent");
            pm.SaveGame(); Check(SaveSystem.LoadFromDisk().totalGem == 0, "future save");
        });
        Case("failed reload preserves current in-memory progress", () => {
            SaveSystem.SaveToDisk(Progress(42)); var pm = new PersistenceManager(); pm.LoadGame();
            File.WriteAllText(SavePath, "bad"); pm.LoadGame(); pm.SaveGame();
            Check(pm.GetData().totalGem == 42 && File.ReadAllText(SavePath) == "bad", "memory and failed disk preserved");
        });
        Case("filesystem fallback keeps previous valid save", () => {
            SaveSystem.SaveToDisk(Progress(12));
            typeof(SaveSystem).GetMethod("Stage", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { Progress(34), SavePath + ".tmp" });
            typeof(SaveSystem).GetMethod("PublishWithBackup", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { SavePath, true });
            Check(SaveSystem.LoadFromDisk().totalGem == 34 && File.Exists(SavePath + ".bak"), "fallback commit");
            File.WriteAllText(SavePath, "broken");
            Check(SaveSystem.LoadFromDisk().totalGem == 12, "fallback preserves previous valid data");
        });
        Case("committed reset overrides locked old backup until cleanup can retry", () => {
            SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34));
            using (var locked = new FileStream(SavePath + ".bak", FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Check(SaveSystem.ResetProgressOnDisk(new SaveData()), "durable journal commits reset");
                Check(File.Exists(SavePath + ".reset"), "pending journal retained");
                Check(SaveSystem.LoadFromDisk().totalGem == 0, "never restore locked old backup");
            }
            Check(SaveSystem.LoadFromDisk().totalGem == 0 && !File.Exists(SavePath + ".bak") && !File.Exists(SavePath + ".reset"), "cleanup retry");
        });
        Case("REV-A01 real ShopManager clears singleton and destroyed manager is skipped", () => {
            SaveSystem.SaveToDisk(Progress(123));
            var pm = new PersistenceManager(); pm.LoadGame(); PersistenceManagerInstance(pm);
            GemManager.Instance = new GemManager { totalGem = 123 };
            var shop = CreateShop(); shop.GetOrCreateInstance(shop.shopTroops[0]);
            Call(shop, "OnDestroy");
            Check(ReferenceEquals(ShopManager.Instance, null), "OnDestroy clears singleton");
            UnityEngine.Object.Destroy(shop); UnityEngine.Object.Destroy(shop.troopNameText);
            // Confirm this fake destroyed UI really throws if the unsafe path is taken.
            bool failed = false;
            try { shop.ApplyProgressReset(); } catch (InvalidOperationException) { failed = true; }
            Check(failed, "destroyed UI boundary is enforced");
            typeof(ShopManager).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { shop });
            Check(pm.ResetProgress() && GemManager.Instance.totalGem == 0, "Unity null guard skips stale singleton");
            var reopened = CreateShop();
            Check(reopened.GetOrCreateInstance(reopened.shopTroops[0]).level == 1, "reopened shop sees reset progress");
        });
        Case("REV-A02 nested name cannot replace a required root field", () => {
            SaveSystem.SaveToDisk(Progress(123)); SaveSystem.SaveToDisk(Progress(234));
            File.WriteAllText(SavePath, "{\"version\":1,\"maxUnlockedLevel\":5,\"troopIds\":[],\"troopLvls\":[],\"unrelated\":{\"totalGem\":500}}");
            Check(SaveSystem.LoadFromDisk().totalGem == 123 && SaveSystem.LastLoadStatus == SaveSystem.LoadStatus.RecoveredBackup, "reject malformed structure and use backup");
        });
        foreach (string invalid in new[] {
            "{\"version\":1,\"maxUnlockedLevel\":1,\"troopIds\":[],\"troopLvls\":[]}",
            "{\"version\":1,\"totalGem\":\"12\",\"maxUnlockedLevel\":1,\"troopIds\":[],\"troopLvls\":[]}",
            "{\"version\":1,\"totalGem\":12,\"maxUnlockedLevel\":1,\"troopIds\":null,\"troopLvls\":[]}",
            "{\"version\":1,\"totalGem\":12,\"maxUnlockedLevel\":1,\"troopIds\":[12],\"troopLvls\":[1]}",
            "{\"version\":1,\"totalGem\":12,\"totalGem\":99,\"maxUnlockedLevel\":1,\"troopIds\":[],\"troopLvls\":[]}",
            "{\"version\":1,\"totalGem\":12,\"total\u0047em\":99,\"maxUnlockedLevel\":1,\"troopIds\":[],\"troopLvls\":[]}",
            "{\"version\":1,\"totalGem\":1.5,\"maxUnlockedLevel\":1,\"troopIds\":[],\"troopLvls\":[]}",
            "{\"version\":1,\"totalGem\":2147483648,\"maxUnlockedLevel\":1,\"troopIds\":[],\"troopLvls\":[]}",
            "{\"version\":1,\"totalGem\":01,\"maxUnlockedLevel\":1,\"troopIds\":[],\"troopLvls\":[]}",
            "{\"version\":1,\"totalGem\":12,\"maxUnlockedLevel\":1,\"troopIds\":[],\"troopLvls\":[],\"isTutorialCompleted\":1}",
            "{\"version\":1,\"totalGem\":12,\"maxUnlockedLevel\":1,\"troopIds\":[],\"troopLvls\":[],\"masterVolume\":1e999}",
            "{\"version\":1,\"totalGem\":12,\"maxUnlockedLevel\":1,\"troopIds\":[],\"troopLvls\":[],}"
        }) Case("REV-A02 rejects invalid schema/JSON " + count, () => {
            File.WriteAllText(SavePath, invalid);
            Check(SaveSystem.LoadFromDisk() == null && SaveSystem.WritesBlocked, "invalid schema must fail closed");
            Check(!SaveSystem.SaveToDisk(new SaveData()) && File.ReadAllText(SavePath) == invalid, "no default overwrite");
        });
        Case("legacy literal version-1 schema preserves all fields", () => {
            File.WriteAllText(SavePath, "{\"version\":1,\"totalGem\":123,\"maxUnlockedLevel\":4,\"masterVolume\":0.2,\"musicVolume\":0.4,\"sfxVolume\":0.6,\"isTutorialCompleted\":true,\"seenDialogues\":[\"Backstory\"],\"completedLevels\":[1],\"troopIds\":[\"Slime_Blue\"],\"troopLvls\":[3]}");
            var data = SaveSystem.LoadFromDisk();
            Check(data.totalGem == 123 && data.isTutorialCompleted && data.completedLevels[0] == 1 && data.troopLevels["Slime_Blue"] == 3, "legacy progress");
            Check(data.masterVolume == 0.2f && SaveSystem.SaveToDisk(data), "legacy preferences and subsequent save");
        });
        Case("legacy missing optional audio gets explicit defaults", () => {
            File.WriteAllText(SavePath, "{\"version\":1,\"totalGem\":12,\"maxUnlockedLevel\":1,\"troopIds\":[],\"troopLvls\":[]}");
            var data = SaveSystem.LoadFromDisk();
            Check(data.totalGem == 12 && data.masterVolume == 1f && data.musicVolume == 0.7f && data.sfxVolume == 0.8f, "serializer-independent defaults");
        });
        Case("escaped Unicode and string values round trip", () => {
            var data = Progress(12); data.troopLevels.Clear(); data.troopLevels["test-\"\\\n?"] = 2;
            Check(SaveSystem.SaveToDisk(data) && SaveSystem.LoadFromDisk().troopLevels["test-\"\\\n?"] == 2, "JSON escapes");
        });
        Case("REV-A03 pre-commit failure retains only valid backup with corrupt primary", () => {
            SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34)); File.WriteAllText(SavePath, "broken");
            string backup = File.ReadAllText(SavePath + ".bak");
            SaveSystem.FaultPoint = step => { if (step == "reset.prepared") throw new IOException("injected before commit"); };
            Check(!SaveSystem.ResetProgressOnDisk(new SaveData()), "not committed"); SaveSystem.FaultPoint = null;
            Check(File.ReadAllText(SavePath) == "broken" && File.ReadAllText(SavePath + ".bak") == backup && !File.Exists(SavePath + ".reset"), "old files untouched");
            RestartPersistence(); Check(SaveSystem.LoadFromDisk().totalGem == 12, "restart recovers old valid backup");
        });
        foreach (string stop in new[] { "reset.committed", "reset.published" })
            Case("REV-A03 restart after " + stop + " cannot revive old progress", () => {
                SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34));
                SaveSystem.FaultPoint = step => { if (step == stop) throw new IOException("injected interruption"); };
                Check(SaveSystem.ResetProgressOnDisk(new SaveData()), "journal commit is successful reset"); SaveSystem.FaultPoint = null;
                Check(File.Exists(SavePath + ".reset"), "durable authority remains");
                RestartPersistence(); var data = SaveSystem.LoadFromDisk();
                Check(data.totalGem == 0 && data.troopLevels.Count == 0 && !File.Exists(SavePath + ".bak") && !File.Exists(SavePath + ".reset"), "resume committed reset");
            });
        Case("REV-A03 corrupt primary locked during reset keeps backup until commit cleanup", () => {
            SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34)); File.WriteAllText(SavePath, "broken");
            string backup = File.ReadAllText(SavePath + ".bak");
            using (var locked = new FileStream(SavePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Check(SaveSystem.ResetProgressOnDisk(new SaveData()), "journal commits even when primary publish fails");
                Check(File.ReadAllText(SavePath + ".bak") == backup && File.Exists(SavePath + ".reset"), "backup retained until finalization");
                Check(SaveSystem.LoadFromDisk().totalGem == 0 && SaveSystem.WritesBlocked, "committed reset authoritative while writes blocked");
            }
            RestartPersistence(); Check(SaveSystem.LoadFromDisk().totalGem == 0, "restart sees reset, never old backup");
        });
        Case("corrupt reset journal blocks recovery from pre-reset primary", () => {
            SaveSystem.SaveToDisk(Progress(34)); File.WriteAllText(SavePath + ".reset", "broken");
            Check(SaveSystem.LoadFromDisk() == null && SaveSystem.WritesBlocked, "do not resurrect pre-reset progress");
        });
        Case("uncommitted reset temporary does not replace current progress", () => {
            SaveSystem.SaveToDisk(Progress(34));
            typeof(SaveSystem).GetMethod("Stage", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { new SaveData(), SavePath + ".reset.tmp" });
            RestartPersistence(); Check(SaveSystem.LoadFromDisk().totalGem == 34, "no commit, no reset");
        });
        Case("REV-A04 transient primary lock with older backup never rolls back", () => {
            SaveSystem.SaveToDisk(Progress(90)); SaveSystem.SaveToDisk(Progress(100));
            string primary = File.ReadAllText(SavePath), backup = File.ReadAllText(SavePath + ".bak");
            using (var locked = new FileStream(SavePath, FileMode.Open, FileAccess.Read, FileShare.None))
                Check(SaveSystem.LoadFromDisk() == null && SaveSystem.WritesBlocked, "I/O error must not accept old backup");
            Check(!SaveSystem.SaveToDisk(Progress(90)), "no write before explicit successful reload");
            Check(File.ReadAllText(SavePath) == primary && File.ReadAllText(SavePath + ".bak") == backup, "both unchanged");
            Check(SaveSystem.LoadFromDisk().totalGem == 100 && SaveSystem.SaveToDisk(Progress(101)), "reload latest and resume");
        });
        Case("REV-A04 unreadable backup blocks older fallback", () => {
            SaveSystem.SaveToDisk(Progress(90)); SaveSystem.SaveToDisk(Progress(100));
            File.Copy(SavePath + ".bak", SavePath + ".bak.previous"); File.WriteAllText(SavePath, "broken");
            using (var locked = new FileStream(SavePath + ".bak", FileMode.Open, FileAccess.Read, FileShare.None))
                Check(SaveSystem.LoadFromDisk() == null && SaveSystem.WritesBlocked, "no rollback on backup I/O failure");
        });
        Case("REV-A05 normal replace IOException does not enter destructive fallback", () => {
            SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34));
            string backup = File.ReadAllText(SavePath + ".bak");
            using (var locked = new FileStream(SavePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                Check(!SaveSystem.SaveToDisk(Progress(56)), "replace must fail closed");
            Check(File.ReadAllText(SavePath + ".bak") == backup && !File.Exists(SavePath + ".bak.tmp"), "backup untouched, no fallback staging");
        });
        foreach (string stop in new[] { "backup.partial", "backup.copied", "backup.rotated", "backup.installed", "publish.removed" })
            Case("REV-A05 fallback interruption at " + stop, () => {
                SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34));
                typeof(SaveSystem).GetMethod("Stage", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { Progress(56), SavePath + ".tmp" });
                string primary = File.ReadAllText(SavePath), backup = File.ReadAllText(SavePath + ".bak");
                SaveSystem.FaultPoint = step => { if (step == stop) throw new IOException("injected disk/copy failure"); };
                bool failed = false;
                try { typeof(SaveSystem).GetMethod("PublishWithBackup", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { SavePath, true }); }
                catch (TargetInvocationException e) { failed = e.InnerException is IOException; }
                SaveSystem.FaultPoint = null; Check(failed, "fault point reached");
                if (stop == "backup.partial" || stop == "backup.copied")
                    Check(File.ReadAllText(SavePath) == primary && File.ReadAllText(SavePath + ".bak") == backup, "copy failure preserves both valid originals");
                RestartPersistence(); Check(SaveSystem.LoadFromDisk().totalGem == 34, "latest committed progress recoverable");
            });
        Case("REV-A05 interrupted backup rotation retains previous recovery file", () => {
            SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34));
            File.Move(SavePath + ".bak", SavePath + ".bak.previous"); File.WriteAllText(SavePath, "broken");
            Check(SaveSystem.LoadFromDisk().totalGem == 12, "previous backup remains usable");
        });
        Case("simulated full disk during staging preserves primary and backup", () => {
            SaveSystem.SaveToDisk(Progress(12)); SaveSystem.SaveToDisk(Progress(34));
            string primary = File.ReadAllText(SavePath), backup = File.ReadAllText(SavePath + ".bak");
            SaveSystem.FaultPoint = step => { if (step == "stage.partial") throw new IOException("simulated disk full"); };
            Check(!SaveSystem.SaveToDisk(Progress(56)), "partial staging fails"); SaveSystem.FaultPoint = null;
            Check(File.ReadAllText(SavePath) == primary && File.ReadAllText(SavePath + ".bak") == backup, "originals intact");
        });
        Case("debug gate and one-shot modifier input", () => {
            GameDebugConfig.Instance = new GameDebugConfig { enableDebugging = false };
            Input.Held.Add(KeyCode.LeftControl); Input.Held.Add(KeyCode.LeftShift); Input.Down.Add(KeyCode.F9); Time.frameCount++;
            Check(!GameDebugConfig.DebugShortcutPressed(KeyCode.F9), "disabled config");
            GameDebugConfig.Instance.enableDebugging = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Check(GameDebugConfig.IsDebugAllowed && GameDebugConfig.DebugShortcutPressed(KeyCode.F9), "enabled debug");
            Check(!GameDebugConfig.DebugShortcutPressed(KeyCode.F9), "deduplicate same frame");
            Time.frameCount++; Input.Down.Clear();
            Check(!GameDebugConfig.DebugShortcutPressed(KeyCode.F9), "holding does not retrigger");
            Input.Down.Add(KeyCode.F9); Input.Held.Clear();
            Check(!GameDebugConfig.DebugShortcutPressed(KeyCode.F9), "modifiers required");
#else
            Check(!GameDebugConfig.IsDebugAllowed && !GameDebugConfig.DebugShortcutPressed(KeyCode.F9), "release blocked despite enabled prefab");
#endif
        });
        Console.WriteLine("Completed " + count + " cases.");
        return 0;
    }
    private static void RestartPersistence()
    {
        SaveSystem.FaultPoint = null;
        ((System.Collections.Generic.HashSet<string>)typeof(SaveSystem).GetField("blockedPaths", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)).Clear();
    }
    private static ShopManager CreateShop()
    {
        var shop = new ShopManager
        {
            troopSlots = new[] { new TroopSlot() }, shopTroops = new[] { new TroopData() },
            troopNameText = new TMPro.TextMeshProUGUI(), statsText = new TMPro.TextMeshProUGUI(), priceText = new TMPro.TextMeshProUGUI(),
            troopImageBig = new UnityEngine.UI.Image(), upgradeButton = new UnityEngine.UI.Button()
        };
        typeof(ShopManager).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { shop });
        return shop;
    }
    private static void PersistenceManagerInstance(PersistenceManager pm)
    { typeof(PersistenceManager).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { pm }); }
}
