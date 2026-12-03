using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

/// <summary>
/// The files of the repository the tests read as they are written there. It is the one place that finds the repository
/// root and reads the manifest.
/// </summary>
internal static class RepositoryFiles
{
    /// <summary>
    /// The folder of the plugin project below <c>src</c>.
    /// </summary>
    public const string ProjectFolder = "Innovayse.Hostpanel.Plugins.Sectigo";

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    /// <exception cref="InvalidOperationException">No solution file lies above the test output.</exception>
    public static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>
    /// Builds the path of a file below the repository root.
    /// </summary>
    /// <param name="parts">The folders and the file name.</param>
    /// <returns>The absolute path.</returns>
    public static string FilePath(params string[] parts)
    {
        return Path.Combine([Root(), .. parts]);
    }

    /// <summary>
    /// Builds the path of a file of the plugin project.
    /// </summary>
    /// <param name="parts">The folders and the file name below the project folder.</param>
    /// <returns>The absolute path.</returns>
    public static string ProjectFilePath(params string[] parts)
    {
        return Path.Combine([Root(), "src", ProjectFolder, .. parts]);
    }

    /// <summary>
    /// Reads the manifest as written in the repository.
    /// </summary>
    /// <returns>The text of <c>plugin.json</c>.</returns>
    public static string ReadManifestText()
    {
        return File.ReadAllText(ProjectFilePath("plugin.json"));
    }

    /// <summary>
    /// Parses the manifest as written in the repository.
    /// </summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ReadManifest()
    {
        return JsonDocument.Parse(ReadManifestText());
    }
}
