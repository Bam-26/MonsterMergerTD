using System;
using System.IO;
// Compiled WITHOUT BATCH_A_TESTS: exercise the production write paths too.
public static class ProductionSmoke
{
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length != 1 || !Path.GetFileName(args[0]).StartsWith("MonsterMergerTD-BatchA-")) return 2;
            UnityEngine.Application.persistentDataPath = args[0];
            var data = new SaveData { totalGem = 12 };
            if (!SaveSystem.SaveToDisk(data)) throw new Exception("initial save");
            data.totalGem = 34;
            if (!SaveSystem.SaveToDisk(data)) throw new Exception("second save");
            File.WriteAllText(Path.Combine(args[0], "save.json"), "broken");
            if (SaveSystem.LoadFromDisk().totalGem != 12) throw new Exception("backup recovery");
            if (!SaveSystem.ResetProgressOnDisk(new SaveData()) || SaveSystem.LoadFromDisk().totalGem != 0)
                throw new Exception("committed reset");
            Console.WriteLine("PASS production paths without fault-injection symbol");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
