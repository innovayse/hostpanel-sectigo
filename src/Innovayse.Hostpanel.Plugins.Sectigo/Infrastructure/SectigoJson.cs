using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure;

/// <summary>
/// How the plugin reads Sectigo's JSON (getAvailableProducts). The options are the plain defaults: member names match
/// exactly, as the Wire records pin them with <c>JsonPropertyName</c>, and a number is read from a number only.
/// </summary>
internal static class SectigoJson
{
    /// <summary>
    /// The options every read uses.
    /// </summary>
    public static readonly JsonSerializerOptions Options = new();
}
