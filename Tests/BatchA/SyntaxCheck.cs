using System;
using System.IO;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
public static class SyntaxCheck
{
    public static int Main(string[] args)
    {
        try { return Run(args); }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
    private static int Run(string[] args)
    {
        int errors = 0, count = 0;
        foreach (string file in Directory.GetFiles(args[0], "*.cs", SearchOption.AllDirectories))
        {
            count++;
            foreach (string symbol in new[] { "RELEASE", "DEVELOPMENT_BUILD", "UNITY_EDITOR" })
            {
                var options = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: new[] { symbol });
                foreach (var diagnostic in CSharpSyntaxTree.ParseText(File.ReadAllText(file), options, file).GetDiagnostics())
                    if (diagnostic.Severity == DiagnosticSeverity.Error) { Console.WriteLine(diagnostic); errors++; }
            }
        }
        Console.WriteLine("Syntax: " + count + " project C# files, 3 configurations, " + errors + " errors.");
        return errors == 0 ? 0 : 1;
    }
}
