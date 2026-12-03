using System.Net;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure;

/// <summary>
/// An answer of the reseller API, read completely within the limits. The text can hold a certificate or Sectigo's
/// message, so <see cref="ToString"/> prints only the status.
/// </summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Text">The body; empty for an answer without one.</param>
internal sealed record SectigoHttpReply(HttpStatusCode Status, string Text)
{
    /// <summary>
    /// Describes the answer without its body.
    /// </summary>
    /// <returns>The masked description.</returns>
    public override string ToString()
    {
        return $"SectigoHttpReply {{ Status = {(int)Status}, Text = *** }}";
    }
}
