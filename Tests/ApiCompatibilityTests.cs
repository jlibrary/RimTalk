#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Xunit;

namespace RimTalk.Tests;

public class ApiCompatibilityTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "RimTalk.csproj")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("Could not find RimTalk repository root.");
    }

    private static string? GetCurrentAssemblyPath(string repoRoot)
    {
        var candidates = new[]
        {
            Path.Combine(repoRoot, "1.6", "Assemblies", "RimTalk.dll"),
            Path.Combine(repoRoot, "Release_Mod", "1.6", "Assemblies", "RimTalk.dll"),
            Path.Combine(repoRoot, "obj", "Release", "RimTalk.dll"),
            "/Users/chris/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorldMac.app/Mods/RimTalk/1.6/Assemblies/RimTalk.dll"
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    private static string? GetBaselineAssemblyPath(string repoRoot)
    {
        string lastVersionRoot = Path.Combine(repoRoot, "LastVersion");
        if (Directory.Exists(lastVersionRoot))
        {
            var versionDirs = Directory.GetDirectories(lastVersionRoot)
                .Select(d => new DirectoryInfo(d).Name)
                .Where(name => name != "1.5" && name != "1.6" && Version.TryParse(name.TrimStart('v', 'V'), out _))
                .OrderByDescending(name => Version.Parse(name.TrimStart('v', 'V')))
                .ToList();

            foreach (var ver in versionDirs)
            {
                string candidate = Path.Combine(lastVersionRoot, ver, "1.6", "RimTalk.dll");
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        string flatCandidate = Path.Combine(repoRoot, "LastVersion", "1.6", "RimTalk.dll");
        if (File.Exists(flatCandidate))
            return flatCandidate;

        return null;
    }

    // Intentional overloads on non-hooked utility/data methods safe from Harmony collisions
    private static readonly HashSet<string> AllowedOverloads = new(StringComparer.Ordinal)
    {
        "RimTalk.Data.Constant.GetJsonInstruction",
        "RimTalk.Service.TopicService.TryGetTopic",
        "RimTalk.Data.TalkHistory.GetMessageHistory",
    };

    // Types removed with maintainer approval (no addon should patch them)
    private static readonly HashSet<string> AllowedRemovedTypes = new(StringComparer.Ordinal)
    {
        "RimTalk.Client.Player2.Player2StreamHandler",
        "RimTalk.Client.Player2.Player2StreamChunk",
        "RimTalk.Compatibility.PersonaDirectorCompatibilityPatch",
    };

    [Fact]
    public void VerifyPublicApiBackwardCompatibility_WithLastVersion()
    {
        string repoRoot = FindRepoRoot();
        string? baselinePath = GetBaselineAssemblyPath(repoRoot);
        Assert.True(baselinePath != null && File.Exists(baselinePath), $"Baseline assembly not found in LastVersion.");

        string? currentPath = GetCurrentAssemblyPath(repoRoot);
        Assert.True(currentPath != null && File.Exists(currentPath),
            "Current 1.6 RimTalk.dll not found. Please build the project (or run ./build.sh) before running ABI tests.");

        using var baselineAssembly = AssemblyDefinition.ReadAssembly(baselinePath);
        using var currentAssembly = AssemblyDefinition.ReadAssembly(currentPath);

        var baselineTypes = baselineAssembly.MainModule.Types
            .Where(t => t.IsPublic || t.IsNestedPublic)
            .ToDictionary(t => t.FullName);

        var currentTypes = currentAssembly.MainModule.Types
            .Where(t => t.IsPublic || t.IsNestedPublic)
            .ToDictionary(t => t.FullName);

        var breakingChanges = new List<string>();

        foreach (var (typeName, baseType) in baselineTypes)
        {
            // UI classes and internal utilities are not part of third-party addon public contracts
            if (typeName.StartsWith("RimTalk.UI.") || typeName.StartsWith("RimTalk.Util."))
                continue;

            if (!currentTypes.TryGetValue(typeName, out var currType))
            {
                if (AllowedRemovedTypes.Contains(typeName)) continue;
                breakingChanges.Add($"Missing Type: Public type '{typeName}' was removed or made non-public.");
                continue;
            }

            // Check enum values
            if (baseType.IsEnum)
            {
                var baseEnumFields = baseType.Fields.Where(f => f.IsStatic && f.IsLiteral).ToList();
                var currEnumFields = currType.Fields.Where(f => f.IsStatic && f.IsLiteral).ToDictionary(f => f.Name);

                // TalkType shifted in v1.2.0 when Interaction was added, which has already shipped.
                // We pin its exact v1.2.x layout here to ensure it NEVER changes again in future versions.
                if (typeName == "RimTalk.Source.Data.TalkType")
                {
                    var expectedTalkTypes = new Dictionary<string, int>
                    {
                        ["Urgent"] = 0,
                        ["Hediff"] = 1,
                        ["LevelUp"] = 2,
                        ["Chitchat"] = 3,
                        ["Interaction"] = 4,
                        ["Event"] = 5,
                        ["QuestOffer"] = 6,
                        ["QuestEnd"] = 7,
                        ["Thought"] = 8,
                        ["User"] = 9,
                        ["Announcement"] = 10,
                        ["Sleep"] = 11,
                        ["Other"] = 12
                    };

                    foreach (var (name, expectedVal) in expectedTalkTypes)
                    {
                        if (!currEnumFields.TryGetValue(name, out var currField))
                        {
                            breakingChanges.Add($"Missing Enum Member: '{typeName}.{name}' was removed.");
                        }
                        else if ((int)currField.Constant != expectedVal)
                        {
                            breakingChanges.Add($"Enum Value Changed: '{typeName}.{name}' is currently {(int)currField.Constant}, but must remain {expectedVal} to preserve v1.2.x compatibility.");
                        }
                    }
                    continue;
                }

                foreach (var baseField in baseEnumFields)
                {
                    if (!currEnumFields.TryGetValue(baseField.Name, out var currField))
                    {
                        breakingChanges.Add($"Missing Enum Member: '{typeName}.{baseField.Name}' was removed.");
                    }
                    else if (!Equals(baseField.Constant, currField.Constant))
                    {
                        breakingChanges.Add($"Enum Value Changed: '{typeName}.{baseField.Name}' changed value from {baseField.Constant} to {currField.Constant}.");
                    }
                }
                continue;
            }

            // Check public methods
            var baseMethods = baseType.Methods.Where(m => m.IsPublic && !m.IsSpecialName).ToList();
            foreach (var baseMethod in baseMethods)
            {
                string methodSig = GetMethodSignature(baseMethod);
                bool matchFound = currType.Methods.Any(currMethod =>
                    currMethod.IsPublic &&
                    !currMethod.IsSpecialName &&
                    currMethod.Name == baseMethod.Name &&
                    SignaturesMatch(baseMethod, currMethod));

                if (!matchFound)
                {
                    breakingChanges.Add($"Missing/Modified Method: '{typeName}.{methodSig}' was removed or its parameter/return types changed.");
                }
            }

            // Check for newly introduced overloads on previously unique methods.
            // Harmony patches that omit argument types (e.g. [HarmonyPatch(type, "MethodName")])
            // throw AmbiguousMatchException if a method that was unique in LastVersion now has multiple overloads.
            var baseMethodGroups = baseMethods.GroupBy(m => m.Name);
            foreach (var group in baseMethodGroups)
            {
                if (group.Count() == 1)
                {
                    string fullMethodKey = $"{typeName}.{group.Key}";
                    if (AllowedOverloads.Contains(fullMethodKey))
                        continue;

                    int currCount = currType.Methods.Count(m => m.IsPublic && !m.IsSpecialName && m.Name == group.Key);
                    if (currCount > 1)
                    {
                        breakingChanges.Add($"Ambiguous Harmony Overload: '{fullMethodKey}' was unique in LastVersion but now has {currCount} overloads. This causes third-party parameterless Harmony patches to throw AmbiguousMatchException.");
                    }
                }
            }

            // Check public constructors
            var baseConstructors = baseType.Methods.Where(m => m.IsPublic && m.IsConstructor);
            foreach (var baseCtor in baseConstructors)
            {
                string ctorSig = GetMethodSignature(baseCtor);
                bool matchFound = currType.Methods.Any(currCtor =>
                    currCtor.IsPublic &&
                    currCtor.IsConstructor &&
                    SignaturesMatch(baseCtor, currCtor));

                if (!matchFound)
                {
                    breakingChanges.Add($"Missing/Modified Constructor: '{typeName}.{ctorSig}' was removed or modified.");
                }
            }

            // Check public fields
            var baseFields = baseType.Fields.Where(f => f.IsPublic);
            foreach (var baseField in baseFields)
            {
                var currField = currType.Fields.FirstOrDefault(f => f.IsPublic && f.Name == baseField.Name);
                if (currField == null)
                {
                    breakingChanges.Add($"Missing Field: Public field '{typeName}.{baseField.Name}' was removed.");
                }
                else if (baseField.FieldType.FullName != currField.FieldType.FullName)
                {
                    breakingChanges.Add($"Field Type Changed: '{typeName}.{baseField.Name}' changed type from {baseField.FieldType.FullName} to {currField.FieldType.FullName}.");
                }
            }
        }

        Assert.True(breakingChanges.Count == 0,
            $"Found {breakingChanges.Count} ABI breaking changes compared to LastVersion:\n" +
            string.Join("\n", breakingChanges));
    }

    // Addons Harmony-patch and reflect on private and UI members too, so every member shipped in a release is frozen.
    // After each release, regenerate the snapshot: RIMTALK_UPDATE_ABI_BASELINE=1 dotnet test --filter VerifyAllMembersPreserved
    [Theory]
    [InlineData("1.5")]
    [InlineData("1.6")]
    public void VerifyAllMembersPreserved_SinceLastRelease(string gameVersion)
    {
        string repoRoot = FindRepoRoot();
        string currentPath = Path.Combine(repoRoot, gameVersion, "Assemblies", "RimTalk.dll");
        Assert.True(File.Exists(currentPath), $"{currentPath} not found. Build RimWorld {gameVersion} before running ABI tests.");
        string baselinePath = Path.Combine(repoRoot, "Tests", "AbiBaseline", $"members-{gameVersion}.txt");

        using var assembly = AssemblyDefinition.ReadAssembly(currentPath);
        var current = GetMemberSignatures(assembly.MainModule);

        if (Environment.GetEnvironmentVariable("RIMTALK_UPDATE_ABI_BASELINE") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(baselinePath)!);
            File.WriteAllLines(baselinePath, current);
            return;
        }

        Assert.True(File.Exists(baselinePath), $"ABI snapshot not found: {baselinePath}");
        var baseline = File.ReadAllLines(baselinePath);
        var currentSet = new HashSet<string>(current, StringComparer.Ordinal);
        var breakingChanges = baseline
            .Where(line => !currentSet.Contains(line))
            .Select(line => $"Removed or changed: {line}")
            .ToList();

        // Name-only Harmony patches throw AmbiguousMatchException when a unique method gains an overload
        var baseCounts = CountMethodsByName(baseline);
        var currCounts = CountMethodsByName(current);
        foreach (var (key, count) in baseCounts)
        {
            if (count == 1 && currCounts.TryGetValue(key, out int currCount) && currCount > 1 && !AllowedOverloads.Contains(key))
                breakingChanges.Add($"Ambiguous Harmony Overload: '{key}' was unique but now has {currCount} overloads.");
        }

        Assert.True(breakingChanges.Count == 0,
            $"Found {breakingChanges.Count} breaking changes for RimWorld {gameVersion} compared to the last release snapshot:\n" +
            string.Join("\n", breakingChanges));
    }

    private static List<string> GetMemberSignatures(ModuleDefinition module)
    {
        var lines = new List<string>();
        var pending = new Stack<TypeDefinition>(module.Types.Where(t => t.FullName.StartsWith("RimTalk")));
        while (pending.Count > 0)
        {
            var type = pending.Pop();
            if (IsCompilerGenerated(type.Name)) continue;

            lines.Add($"T {type.FullName}");
            foreach (var method in type.Methods)
                if (!IsCompilerGenerated(method.Name)) lines.Add($"M {method.FullName}");
            // Only enum values are contract; other constants (e.g. prompt text) may change freely
            foreach (var field in type.Fields)
                if (!IsCompilerGenerated(field.Name)) lines.Add(type.IsEnum && field.HasConstant ? $"F {field.FullName} = {field.Constant}" : $"F {field.FullName}");
            foreach (var nested in type.NestedTypes)
                pending.Push(nested);
        }
        lines.Sort(StringComparer.Ordinal);
        return lines;
    }

    // Lambdas, closures, iterators, backing fields, and local functions have unstable names like "<Method>b__0_0"
    private static bool IsCompilerGenerated(string name) => name.Contains('<');

    // Keys match AllowedOverloads format: "Namespace.Type.Method"
    private static Dictionary<string, int> CountMethodsByName(IEnumerable<string> lines)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            if (!line.StartsWith("M ")) continue;
            string signature = line.Substring(line.IndexOf(' ', 2) + 1);
            string key = signature.Substring(0, signature.IndexOf('(')).Replace("::", ".");
            if (key.EndsWith(".ctor") || key.EndsWith(".cctor")) continue;
            counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
        }
        return counts;
    }

    private static bool SignaturesMatch(MethodDefinition a, MethodDefinition b)
    {
        if (a.ReturnType.FullName != b.ReturnType.FullName) return false;
        if (a.Parameters.Count != b.Parameters.Count) return false;

        for (int i = 0; i < a.Parameters.Count; i++)
        {
            if (a.Parameters[i].ParameterType.FullName != b.Parameters[i].ParameterType.FullName)
                return false;
        }

        return true;
    }

    private static string GetMethodSignature(MethodDefinition m)
    {
        var paramTypes = string.Join(", ", m.Parameters.Select(p => p.ParameterType.Name));
        return $"{m.ReturnType.Name} {m.Name}({paramTypes})";
    }

    [Fact]
    public void VerifyHarmonyReferencesCompatibility_ForRimWorld15()
    {
        string repoRoot = FindRepoRoot();
        var candidates15 = new[]
        {
            Path.Combine(repoRoot, "1.5", "Assemblies", "RimTalk.dll"),
            Path.Combine(repoRoot, "Release_Mod", "1.5", "Assemblies", "RimTalk.dll"),
        };
        string? rimTalk15Path = candidates15.FirstOrDefault(File.Exists);
        if (rimTalk15Path == null)
            return; // 1.5 build not present, skip

        var harmonyCandidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages", "lib.harmony.ref", "2.3.3", "ref", "netstandard2.0", "0Harmony.dll"),
            "/Users/chris/Library/Application Support/Steam/steamapps/common/RimWorld_1.5/RimWorldMac.app/Mods/2009463077/1.5/Assemblies/0Harmony.dll"
        };
        string? harmony15Path = harmonyCandidates.FirstOrDefault(File.Exists);
        if (harmony15Path == null)
            return; // Harmony 2.3.3 reference not available locally, skip

        using var rimTalkAsm = AssemblyDefinition.ReadAssembly(rimTalk15Path);
        using var harmonyAsm = AssemblyDefinition.ReadAssembly(harmony15Path);

        var missingRefs = new List<string>();

        foreach (var mr in rimTalkAsm.MainModule.GetMemberReferences())
        {
            if (mr.DeclaringType.Scope.Name == "0Harmony")
            {
                string typeName = mr.DeclaringType.FullName;
                var t = harmonyAsm.MainModule.GetType(typeName);
                if (t == null)
                {
                    missingRefs.Add($"Missing Type in Harmony 2.3.3: {typeName}");
                    continue;
                }

                if (mr is MethodReference mref)
                {
                    bool found = t.Methods.Any(m => m.Name == mref.Name && m.Parameters.Count == mref.Parameters.Count);
                    if (!found)
                    {
                        missingRefs.Add($"Missing Method in Harmony 2.3.3: {typeName}::{mref.Name} with {mref.Parameters.Count} parameters");
                    }
                }
                else if (mr is FieldReference fref)
                {
                    bool found = t.Fields.Any(f => f.Name == fref.Name);
                    if (!found)
                    {
                        missingRefs.Add($"Missing Field in Harmony 2.3.3: {typeName}::{fref.Name}");
                    }
                }
            }
        }

        Assert.True(missingRefs.Count == 0,
            $"Found {missingRefs.Count} unresolved Harmony 2.3.3 references in RimWorld 1.5 build:\n" +
            string.Join("\n", missingRefs));
    }
}

