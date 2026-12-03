using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Application;

/// <summary>
/// The certificate part of an order or a reissue after <see cref="SectigoRequestChecks"/> accepted it. It carries the CSR
/// and the approver address, so <see cref="ToString"/> prints neither.
/// </summary>
/// <param name="Csr">The checked CSR.</param>
/// <param name="Domains">The names, the common name first, lower case, each once.</param>
/// <param name="Method">The validation method.</param>
/// <param name="Approvers">The approver address of each name, in the order of <paramref name="Domains"/>, for e-mail validation; empty for a token method.</param>
internal sealed record SectigoCheckedRequest(
    SectigoCsr Csr,
    IReadOnlyList<string> Domains,
    CertificateDcvMethod Method,
    IReadOnlyList<string> Approvers)
{
    /// <summary>
    /// Describes the request without the CSR, the names or the approver address.
    /// </summary>
    /// <returns>The masked description.</returns>
    public override string ToString()
    {
        return $"SectigoCheckedRequest {{ Method = {Method}, Names = {Domains.Count}, Csr = *** }}";
    }
}
