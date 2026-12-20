namespace HouseTodoList.UnitTests;

/// <summary>Finds the Web project in the source tree by walking up from the test's folder to the solution file.</summary>
internal static class SourceTree
{
    internal static string Root { get; } = FindRoot();

    internal static string WebProject { get; } = Path.Combine(Root, "src", "HouseTodoList.Web");

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "HouseTodoList.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("The solution file was not found above the test's folder.");
    }
}
