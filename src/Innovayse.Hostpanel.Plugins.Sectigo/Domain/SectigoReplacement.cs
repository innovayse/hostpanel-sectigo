using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// A reissue as the plugin sends it to AutoReplaceSSL: the order, the new CSR, the names and the validation. It carries
/// the CSR and the approver address, so <see cref="ToString"/> prints neither.
/// </summary>
/// <param name="OrderNumber">The order whose certificate is replaced.</param>
/// <param name="Csr">The checked new CSR.</param>
/// <param name="Domains">The names, the common name first.</param>
/// <param name="Method">The validation method.</param>
/// <param name="Approvers">The approver address of each name, in the order of the names, for e-mail validation; empty for a token method.</param>
/// <param name="UniqueValue">The new unique value of the request token.</param>
public sealed record SectigoReplacement(
    long OrderNumber,
    SectigoCsr Csr,
    IReadOnlyList<string> Domains,
    CertificateDcvMethod Method,
    IReadOnlyList<string> Approvers,
    string UniqueValue)
{
    /// <summary>
    /// Gets whether the reissue goes to Sectigo as a single name order.
    /// </summary>
    public bool IsSingle => SectigoDomainNames.IsSingle(Domains);

    /// <summary>
    /// Describes the reissue without the CSR, the names or the approver address.
    /// </summary>
    /// <returns>The masked description.</returns>
    public override string ToString()
    {
        return $"SectigoReplacement {{ OrderNumber = {OrderNumber}, Method = {Method}, Csr = *** }}";
    }
}
