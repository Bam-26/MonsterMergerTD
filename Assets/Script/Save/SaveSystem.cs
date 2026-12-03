using System;
using System.IO;
using System.Text;
using System.Globalization;
using UnityEngine;
using System.Collections.Generic;

public static class SaveSystem
{
    private const string FILE_NAME = "save.json";
    private static readonly object FileLock = new object();
    private static readonly HashSet<string> blockedPaths = new HashSet<string>();

    public enum LoadStatus { NotLoaded, Missing, Loaded, RecoveredBackup, RecoveredTemporary, Failed, RecoveredReset }
    private enum ReadStatus { Missing, Valid, Corrupt, IoError }
    public static LoadStatus LastLoadStatus { get; private set; }
    public static bool WritesBlocked => blockedPaths.Contains(GetPath());
    private static string GetPath() => Path.Combine(Application.persistentDataPath, FILE_NAME);

#if BATCH_A_TESTS
    internal static Action<string> FaultPoint;
#endif
    [System.Diagnostics.Conditional("BATCH_A_TESTS")]
    private static void Checkpoint(string step)
    {
#if BATCH_A_TESTS
        FaultPoint?.Invoke(step);
#endif
    }

    public static bool SaveToDisk(SaveData data)
    {
        lock (FileLock)
        {
            string path = GetPath();
            if (!FinishPendingReset(path)) return false;
            if (blockedPaths.Contains(path))
            {
                Debug.LogError("[SaveSystem] Write blocked after load failure. Retry LoadGame or explicitly reset progress.");
                return false;
            }
            try
            {
                SaveData existing;
                string error;
                ReadStatus primary = TryRead(path, out existing, out error);
                if (primary == ReadStatus.IoError)
                {
                    blockedPaths.Add(path);
                    throw new IOException("Primary temporarily unreadable: " + error);
                }
                if (primary != ReadStatus.Valid)
                {
                    ReadStatus backup = ReadBackup(path, out existing, out error);
                    if (backup == ReadStatus.IoError || backup == ReadStatus.Corrupt ||
                        (primary == ReadStatus.Corrupt && backup != ReadStatus.Valid))
                    {
                        blockedPaths.Add(path);
                        throw new IOException("No valid existing save can be preserved: " + error);
                    }
                }
                Stage(data, path + ".tmp");
                Publish(path, primary == ReadStatus.Valid);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[SaveSystem] Save failed; recovery files retained: " + e.Message);
                return false;
            }
        }
    }

    public static SaveData LoadFromDisk()
    {
        lock (FileLock)
        {
            string path = GetPath();
            SaveData result;
            string error;
            ReadStatus reset = TryRead(path + ".reset", out result, out error);
            if (reset == ReadStatus.Valid)
            {
                // The durable journal IS the reset commit. Never fall back to old progress.
                SaveData committedReset = result;
                bool finalized = FinishPendingReset(path);
                LastLoadStatus = LoadStatus.RecoveredReset;
                if (finalized) blockedPaths.Remove(path);
                return committedReset;
            }
            if (reset != ReadStatus.Missing) return FailLoad(path, "Reset journal: " + error);

            ReadStatus primary = TryRead(path, out result, out error);
            if (primary == ReadStatus.Valid) return AcceptLoad(path, result, LoadStatus.Loaded);
            if (primary == ReadStatus.IoError) return FailLoad(path, "Primary I/O failure: " + error);

            ReadStatus backup = ReadBackup(path, out result, out error);
            if (backup == ReadStatus.Valid)
            {
                Debug.LogWarning("[SaveSystem] Primary missing/corrupt; recovered valid backup.");
                return AcceptLoad(path, result, LoadStatus.RecoveredBackup);
            }
            if (backup == ReadStatus.IoError) return FailLoad(path, "Backup I/O failure: " + error);

            ReadStatus temporary = TryRead(path + ".tmp", out result, out error);
            if (primary == ReadStatus.Missing && backup == ReadStatus.Missing && temporary == ReadStatus.Valid)
            {
                try
                {
                    File.Move(path + ".tmp", path);
                    return AcceptLoad(path, result, LoadStatus.RecoveredTemporary);
                }
                catch (Exception e) { return FailLoad(path, "Temporary promotion failed: " + e.Message); }
            }
            if (primary == ReadStatus.Missing && backup == ReadStatus.Missing && temporary == ReadStatus.Missing)
                return AcceptLoad(path, new SaveData(), LoadStatus.Missing);
            return FailLoad(path, "No readable, structurally valid save. " + error);
        }
    }

    private static SaveData FailLoad(string path, string error)
    {
        blockedPaths.Add(path);
        LastLoadStatus = LoadStatus.Failed;
        Debug.LogError("[SaveSystem] " + error + " Files preserved; writes blocked.");
        return null;
    }

    private static SaveData AcceptLoad(string path, SaveData data, LoadStatus status)
    {
        blockedPaths.Remove(path);
        LastLoadStatus = status;
        return data;
    }

    public static bool ResetProgressOnDisk(SaveData resetData)
    {
        lock (FileLock)
        {
            string path = GetPath();
            if (!FinishPendingReset(path)) return false;
            bool committed = false;
            try
            {
                // Before this move, every existing progress/recovery file is untouched.
                Stage(resetData, path + ".reset.tmp");
                Checkpoint("reset.prepared");
                File.Move(path + ".reset.tmp", path + ".reset");
                committed = true;
                Checkpoint("reset.committed");
                CompleteReset(path, resetData);
                blockedPaths.Remove(path);
                LastLoadStatus = LoadStatus.Loaded;
                return true;
            }
            catch (Exception e)
            {
                blockedPaths.Add(path);
                if (committed)
                {
                    // Reset already durable: report success to synchronize live state.
                    // Cleanup is retryable; the journal overrides every pre-reset backup.
                    LastLoadStatus = LoadStatus.RecoveredReset;
                    Debug.LogWarning("[SaveSystem] Reset committed; cleanup pending: " + e.Message);
                    return true;
                }
                Debug.LogError("[SaveSystem] Reset not committed; existing progress retained: " + e.Message);
                return false;
            }
        }
    }

    private static bool FinishPendingReset(string path)
    {
        SaveData resetData;
        string error;
        ReadStatus status = TryRead(path + ".reset", out resetData, out error);
        if (status == ReadStatus.Missing) return true;
        if (status == ReadStatus.Valid)
        {
            try
            {
                CompleteReset(path, resetData);
                blockedPaths.Remove(path);
                return true;
            }
            catch (Exception e) { error = e.Message; }
        }
        blockedPaths.Add(path);
        Debug.LogError("[SaveSystem] Pending reset cannot be finalized; old progress will not be loaded: " + error);
        return false;
    }

    private static void CompleteReset(string path, SaveData resetData)
    {
        Stage(resetData, path + ".tmp");
        Publish(path, false);
        Checkpoint("reset.published");
        File.Delete(path + ".bak");
        File.Delete(path + ".bak.previous");
        File.Delete(path + ".bak.tmp");
        File.Delete(path + ".reset.tmp");
        // Remove authority only AFTER primary is reset and every old backup is gone.
        File.Delete(path + ".reset");
    }

    public static bool DeleteSave()
    {
        lock (FileLock)
        {
            string path = GetPath();
            // Make deletion crash-safe through the same reset authority first.
            if (!ResetProgressOnDisk(new SaveData()) || !FinishPendingReset(path)) return false;
            try
            {
                File.Delete(path + ".tmp");
                File.Delete(path + ".reset.tmp");
                File.Delete(path);
                blockedPaths.Remove(path);
                LastLoadStatus = LoadStatus.Missing;
                return true;
            }
            catch (Exception e)
            {
                blockedPaths.Add(path);
                Debug.LogError("[SaveSystem] Delete incomplete; only reset data can recover: " + e.Message);
                return false;
            }
        }
    }

    private static void Stage(SaveData data, string temporaryPath)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        string json = JsonUtility.ToJson(new SaveDataWrapper(data), true);
        Parse(json);
        Directory.CreateDirectory(Path.GetDirectoryName(temporaryPath));
        byte[] bytes = new UTF8Encoding(false).GetBytes(json);
        using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
#if BATCH_A_TESTS
            int half = bytes.Length / 2;
            stream.Write(bytes, 0, half);
            Checkpoint("stage.partial");
            stream.Write(bytes, half, bytes.Length - half);
#else
            stream.Write(bytes, 0, bytes.Length);
#endif
            stream.Flush(true);
        }
        SaveData verified;
        string error;
        if (TryRead(temporaryPath, out verified, out error) != ReadStatus.Valid)
            throw new IOException("Staged save validation failed: " + error);
    }

    private static void Publish(string path, bool preservePrimary)
    {
        if (!File.Exists(path)) { File.Move(path + ".tmp", path); return; }
        try { File.Replace(path + ".tmp", path, preservePrimary ? path + ".bak" : null); }
        catch (PlatformNotSupportedException) { PublishWithBackup(path, preservePrimary); }
        catch (NotSupportedException) { PublishWithBackup(path, preservePrimary); }
        // Other I/O failures (full disk, locks, device errors) must fail closed.
    }

    private static void PublishWithBackup(string path, bool preservePrimary)
    {
        if (preservePrimary) InstallBackup(path);
        File.Delete(path);
        Checkpoint("publish.removed");
        File.Move(path + ".tmp", path);
    }

    private static void InstallBackup(string path)
    {
        string backup = path + ".bak", staged = path + ".bak.tmp", previous = path + ".bak.previous";
        // Never overwrite the existing backup while copying/flushing/validating.
        using (var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var target = new FileStream(staged, FileMode.Create, FileAccess.Write, FileShare.None))
        {
#if BATCH_A_TESTS
            byte[] half = new byte[Math.Max(1, (int)(source.Length / 2))];
            int read = source.Read(half, 0, half.Length);
            target.Write(half, 0, read);
            Checkpoint("backup.partial");
#endif
            source.CopyTo(target);
            Checkpoint("backup.copied");
            target.Flush(true);
        }
        SaveData verified;
        string error;
        if (TryRead(staged, out verified, out error) != ReadStatus.Valid)
            throw new IOException("Backup staging failed: " + error);
        ReadStatus existing = TryRead(backup, out verified, out error);
        if (existing == ReadStatus.IoError) throw new IOException("Backup unreadable: " + error);
        if (File.Exists(previous))
        {
            if (existing == ReadStatus.Valid) File.Delete(previous);
            else if (existing == ReadStatus.Corrupt) File.Delete(backup);
        }
        if (File.Exists(backup)) File.Move(backup, previous);
        Checkpoint("backup.rotated");
        File.Move(staged, backup);
        Checkpoint("backup.installed");
        // Keep .previous on cleanup failure; both it and the primary remain recoverable.
        try { File.Delete(previous); }
        catch (IOException e) { Debug.LogWarning("[SaveSystem] Backup cleanup pending: " + e.Message); }
        catch (UnauthorizedAccessException e) { Debug.LogWarning("[SaveSystem] Backup cleanup pending: " + e.Message); }
    }

    private static ReadStatus ReadBackup(string path, out SaveData data, out string error)
    {
        ReadStatus backup = TryRead(path + ".bak", out data, out error);
        if (backup == ReadStatus.Valid || backup == ReadStatus.IoError) return backup;
        ReadStatus previous = TryRead(path + ".bak.previous", out data, out error);
        if (previous == ReadStatus.Valid || previous == ReadStatus.IoError) return previous;
        return backup == ReadStatus.Missing && previous == ReadStatus.Missing ? ReadStatus.Missing : ReadStatus.Corrupt;
    }

    private static ReadStatus TryRead(string path, out SaveData data, out string error)
    {
        data = null;
        string json;
        try { json = File.ReadAllText(path, new UTF8Encoding(false, true)); }
        catch (FileNotFoundException) { error = "file not found"; return ReadStatus.Missing; }
        catch (DirectoryNotFoundException) { error = "directory not found"; return ReadStatus.Missing; }
        catch (DecoderFallbackException e) { error = e.Message; return ReadStatus.Corrupt; }
        catch (Exception e) { error = e.Message; return ReadStatus.IoError; }
        try { data = Parse(json); error = null; return ReadStatus.Valid; }
        catch (Exception e) { error = e.Message; return ReadStatus.Corrupt; }
    }

    private static SaveData Parse(string json)
    {
        var fields = new SaveJsonReader(json).Validate();
        var wrapper = JsonUtility.FromJson<SaveDataWrapper>(json);
        if (wrapper == null) throw new FormatException("Empty save object.");
        // Older version-1 saves may omit these fields. Do not depend on serializer constructors.
        if (!fields.Contains("masterVolume")) wrapper.masterVolume = 1f;
        if (!fields.Contains("musicVolume")) wrapper.musicVolume = 0.7f;
        if (!fields.Contains("sfxVolume")) wrapper.sfxVolume = 0.8f;
        return wrapper.ToSaveData();
    }

    // Validate the flat version-1 schema before JsonUtility can substitute defaults
    // or coerce field types. Nested fields and duplicate keys cannot satisfy it.
    private sealed class SaveJsonReader
    {
        private readonly string json;
        private int index;
        public SaveJsonReader(string value) { json = value ?? ""; }

        public HashSet<string> Validate()
        {
            var fields = new HashSet<string>();
            Expect('{');
            if (!Take('}'))
            {
                do
                {
                    string key = ReadString();
                    if (!fields.Add(key)) throw new FormatException("Duplicate save field: " + key);
                    Expect(':');
                    switch (key)
                    {
                        case "version": case "totalGem": case "maxUnlockedLevel": ReadNumber(true); break;
                        case "masterVolume": case "musicVolume": case "sfxVolume": ReadNumber(false); break;
                        case "isTutorialCompleted": ReadBoolean(); break;
                        case "troopIds": case "seenDialogues": ReadArray(true); break;
                        case "troopLvls": case "completedLevels": ReadArray(false); break;
                        default: throw new FormatException("Unknown save field: " + key);
                    }
                } while (Take(','));
                Expect('}');
            }
            WhiteSpace();
            if (index != json.Length) throw new FormatException("Unexpected data after save object.");
            foreach (string key in new[] { "version", "totalGem", "maxUnlockedLevel", "troopIds", "troopLvls" })
                if (!fields.Contains(key)) throw new FormatException("Missing root save field: " + key);
            return fields;
        }

        private void ReadArray(bool strings)
        {
            Expect('[');
            if (Take(']')) return;
            do { if (strings) ReadString(); else ReadNumber(true); } while (Take(','));
            Expect(']');
        }

        private string ReadString()
        {
            Expect('"');
            var value = new StringBuilder();
            while (index < json.Length)
            {
                char c = json[index++];
                if (c == '"') return value.ToString();
                if (c < 32) throw new FormatException("Control character in JSON string.");
                if (c != '\\') { value.Append(c); continue; }
                if (index >= json.Length) break;
                switch (json[index++])
                {
                    case '"': value.Append('"'); break;
                    case '\\': value.Append('\\'); break;
                    case '/': value.Append('/'); break;
                    case 'b': value.Append('\b'); break;
                    case 'f': value.Append('\f'); break;
                    case 'n': value.Append('\n'); break;
                    case 'r': value.Append('\r'); break;
                    case 't': value.Append('\t'); break;
                    case 'u':
                        int code;
                        if (index + 4 > json.Length || !int.TryParse(json.Substring(index, 4),
                            NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code))
                            throw new FormatException("Invalid Unicode escape.");
                        value.Append((char)code); index += 4; break;
                    default: throw new FormatException("Invalid JSON escape.");
                }
            }
            throw new FormatException("Unterminated JSON string.");
        }

        private void ReadNumber(bool integer)
        {
            WhiteSpace();
            int start = index;
            if (index < json.Length && json[index] == '-') index++;
            if (index >= json.Length || !Digit(json[index])) throw new FormatException("Expected JSON number.");
            if (json[index] == '0') index++;
            else while (index < json.Length && Digit(json[index])) index++;
            if (index < json.Length && json[index] == '.')
            {
                index++;
                Digits();
            }
            if (index < json.Length && (json[index] == 'e' || json[index] == 'E'))
            {
                index++;
                if (index < json.Length && (json[index] == '+' || json[index] == '-')) index++;
                Digits();
            }
            string number = json.Substring(start, index - start);
            int intValue;
            float floatValue;
            if (integer)
            {
                if (!int.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out intValue))
                    throw new FormatException("Expected Int32 save value.");
            }
            else if (!float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out floatValue) ||
                float.IsNaN(floatValue) || float.IsInfinity(floatValue))
                throw new FormatException("Expected finite save value.");
        }

        private void Digits()
        {
            int start = index;
            while (index < json.Length && Digit(json[index])) index++;
            if (start == index) throw new FormatException("Missing number digits.");
        }
        private static bool Digit(char c) => c >= '0' && c <= '9';
        private void ReadBoolean()
        {
            WhiteSpace();
            foreach (string value in new[] { "true", "false" })
                if (string.CompareOrdinal(json, index, value, 0, value.Length) == 0)
                { index += value.Length; return; }
            throw new FormatException("Expected JSON boolean.");
        }
        private void WhiteSpace()
        {
            while (index < json.Length && (json[index] == ' ' || json[index] == '\r' || json[index] == '\n' || json[index] == '\t')) index++;
        }
        private bool Take(char c)
        {
            WhiteSpace();
            if (index >= json.Length || json[index] != c) return false;
            index++; return true;
        }
        private void Expect(char c)
        {
            if (!Take(c)) throw new FormatException("Expected JSON token: " + c);
        }
    }

    [Serializable]
    private class SaveDataWrapper
    {
        public int totalGem;
        public int maxUnlockedLevel;
        public int version;
        
        public float masterVolume;
        public float musicVolume;
        public float sfxVolume;
        
        public bool isTutorialCompleted;
        public List<string> seenDialogues = new List<string>();
        public List<int> completedLevels = new List<int>();

        public List<string> troopIds = new List<string>();
        public List<int> troopLvls = new List<int>();

        public SaveDataWrapper(SaveData d)
        {
            totalGem = d.totalGem;
            maxUnlockedLevel = d.maxUnlockedLevel;
            version = d.version;
            
            masterVolume = d.masterVolume;
            musicVolume = d.musicVolume;
            sfxVolume = d.sfxVolume;

            isTutorialCompleted = d.isTutorialCompleted;
            if (d.seenDialogues != null)
                seenDialogues = new List<string>(d.seenDialogues);
            if (d.completedLevels != null)
                completedLevels = new List<int>(d.completedLevels);

            foreach (var kvp in d.troopLevels)
            {
                troopIds.Add(kvp.Key);
                troopLvls.Add(kvp.Value);
            }
        }

        public SaveData ToSaveData()
        {
            if (version != 1 || totalGem < 0 || maxUnlockedLevel < 1 || maxUnlockedLevel > 5)
                throw new FormatException("Invalid save version, gems, or unlocked level.");
            if (troopIds == null || troopLvls == null || troopIds.Count != troopLvls.Count)
                throw new FormatException("Invalid troop level lists.");
            foreach (float volume in new[] { masterVolume, musicVolume, sfxVolume })
                if (float.IsNaN(volume) || float.IsInfinity(volume) || volume < 0f || volume > 1f)
                    throw new FormatException("Invalid audio settings.");
            var ids = new HashSet<string>();
            for (int i = 0; i < troopIds.Count; i++)
                if (string.IsNullOrWhiteSpace(troopIds[i]) || !ids.Add(troopIds[i]) || troopLvls[i] < 1 || troopLvls[i] > 5)
                    throw new FormatException("Invalid or duplicate troop entry.");
            if (completedLevels != null)
                foreach (int level in completedLevels)
                    if (level < 1 || level > 5) throw new FormatException("Invalid completed level.");

            var d = new SaveData
            {
                totalGem = totalGem,
                maxUnlockedLevel = maxUnlockedLevel,
                version = version,
                
                masterVolume = masterVolume,
                musicVolume = musicVolume,
                sfxVolume = sfxVolume,
                
                isTutorialCompleted = isTutorialCompleted,
                seenDialogues = new List<string>(seenDialogues ?? new List<string>()),
                completedLevels = new List<int>(completedLevels ?? new List<int>())
            };

            int n = Mathf.Min(troopIds.Count, troopLvls.Count);
            for (int i = 0; i < n; i++)
                d.troopLevels[troopIds[i]] = troopLvls[i];

            return d;
        }
    }
}
