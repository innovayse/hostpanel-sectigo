using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Application;

/// <summary>
/// The answer of <see cref="SectigoRequestChecks"/>: the accepted request, or the reason it was refused.
/// </summary>
/// <param name="Request">The accepted request, or <see langword="null"/> when it was refused.</param>
/// <param name="Refusal">The reason of a refusal, or <see langword="null"/> when the request was accepted.</param>
internal sealed record SectigoRequestCheck(SectigoCheckedRequest? Request, PanelRefusalReason? Refusal)
{
    /// <summary>
    /// Builds the answer for an accepted request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    public static SectigoRequestCheck Accept(SectigoCheckedRequest request)
    {
        return new SectigoRequestCheck(request, null);
    }

    /// <summary>
    /// Builds the answer for a refused request.
    /// </summary>
    /// <param name="reason">Why.</param>
    /// <returns>The answer.</returns>
    public static SectigoRequestCheck Refuse(PanelRefusalReason reason)
    {
        return new SectigoRequestCheck(null, reason);
    }
}
