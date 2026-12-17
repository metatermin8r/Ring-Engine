namespace Tests;

internal static class Repository
{
    /// <summary>The top folder of the repository, found by looking upward from the tests.</summary>
    public static string Root { get; } = FindRoot();

    private static string FindRoot()
    {
        for (string? folder = AppContext.BaseDirectory; folder is not null; folder = Path.GetDirectoryName(folder))
        {
            if (File.Exists(Path.Combine(folder, "global.json")))
            {
                return folder;
            }
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
