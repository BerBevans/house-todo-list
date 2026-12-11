using System.Xml.Linq;

namespace HouseTodoList.ArchitectureTests;

/// <summary>
/// The test key and the local stub issuer sign tokens the app trusts, so only the test projects listed here may
/// reference them (ARCHITECTURE.md, Identity). The rule reads every project file in the repository, so a project
/// added later is checked without changing this file, and a product project referencing either one fails.
/// </summary>
public sealed class TestIssuerRules
{
    private const string TestIssuerName = "HouseTodoList.TestIssuer";
    private const string StubIssuerName = "HouseTodoList.StubIssuer";

    private static readonly char[] Separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    private static readonly Dictionary<string, string[]> AllowedReferrers = new(StringComparer.OrdinalIgnoreCase)
    {
        [TestIssuerName] = ["HouseTodoList.UnitTests", "HouseTodoList.ArchitectureTests", StubIssuerName],
        [StubIssuerName] = ["HouseTodoList.UnitTests"],
    };

    [Fact]
    public void OnlyListedTestProjectsReferenceTheTestKeyOrTheStubIssuer()
    {
        var offenders = ProjectReferences()
            .Where(reference => AllowedReferrers.TryGetValue(reference.Referenced, out var allowed)
                && !allowed.Contains(reference.Project, StringComparer.OrdinalIgnoreCase))
            .Select(reference => $"{reference.Project} -> {reference.Referenced}")
            .ToList();

        Assert.True(
            offenders.Count == 0,
            $"Only the test projects ARCHITECTURE.md lists may reference {TestIssuerName} or {StubIssuerName}, which sign tokens the app trusts. Offending references: {string.Join(", ", offenders)}");
    }

    [Fact]
    public void TheRuleFindsTheKnownReferences()
    {
        var references = ProjectReferences();

        Assert.Contains(("HouseTodoList.UnitTests", StubIssuerName), references);
        Assert.Contains((StubIssuerName, TestIssuerName), references);
    }

    private static List<(string Project, string Referenced)> ProjectReferences() =>
        Directory.EnumerateFiles(RepositoryRoot(), "*.csproj", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path))
            .SelectMany(path => XDocument.Load(path).Descendants("ProjectReference")
                .Select(reference => (
                    Project: Path.GetFileNameWithoutExtension(path),
                    Referenced: Path.GetFileNameWithoutExtension(((string?)reference.Attribute("Include") ?? string.Empty).Replace('\\', '/')))))
            .ToList();

    private static bool IsBuildOutput(string path) =>
        path.Split(Separators).Any(part => part is "bin" or "obj");

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "HouseTodoList.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("HouseTodoList.slnx wasn't found above the test's output folder, so the project files can't be read.");
    }
}
