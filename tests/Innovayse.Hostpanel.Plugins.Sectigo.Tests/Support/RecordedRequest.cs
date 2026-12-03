namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

/// <summary>
/// One request the fake Sectigo received, captured for assertions.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Path">The absolute path, such as <c>/products/!AutoApplyOrder</c>.</param>
/// <param name="Query">The query of the address; the plugin sends none.</param>
/// <param name="Body">The raw form body.</param>
/// <param name="Fields">The decoded form fields, the last value of each name.</param>
internal sealed record RecordedRequest(
    string Method,
    string Path,
    string Query,
    string Body,
    IReadOnlyDictionary<string, string> Fields)
{
    /// <summary>
    /// Reads a field.
    /// </summary>
    /// <param name="name">The field name.</param>
    /// <returns>The value, or <see langword="null"/> when the request did not carry it.</returns>
    public string? Field(string name)
    {
        return Fields.TryGetValue(name, out var value) ? value : null;
    }
}
