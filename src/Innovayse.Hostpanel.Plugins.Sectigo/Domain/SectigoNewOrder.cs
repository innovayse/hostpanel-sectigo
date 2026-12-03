using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// An order as the plugin sends it to AutoApplyOrder, checked and in Sectigo's terms. It carries the CSR, the approver
/// address and the organization contact, so <see cref="ToString"/> prints none of them.
/// </summary>
/// <param name="ProductCode">Sectigo's product code (<c>product</c>).</param>
/// <param name="Days">The validity in days (<c>days</c>), one of <see cref="SectigoTerms"/>.</param>
/// <param name="Csr">The checked CSR.</param>
/// <param name="Domains">The names, the common name first, as <see cref="SectigoDomainNames.Of"/> lists them.</param>
/// <param name="Method">The validation method.</param>
/// <param name="Approvers">The approver address of each name, in the order of the names, for e-mail validation; empty for a token method.</param>
/// <param name="UniqueValue">The unique value of the request token.</param>
/// <param name="ForeignOrderNumber">The reseller reference Sectigo keeps unique on the order.</param>
/// <param name="Organization">The organization of an OV or EV order, or <see langword="null"/> for DV.</param>
/// <param name="Test">Whether the order is a test order that is not billed.</param>
public sealed record SectigoNewOrder(
    int ProductCode,
    int Days,
    SectigoCsr Csr,
    IReadOnlyList<string> Domains,
    CertificateDcvMethod Method,
    IReadOnlyList<string> Approvers,
    string UniqueValue,
    string ForeignOrderNumber,
    CertificateOrganizationContact? Organization,
    bool Test)
{
    /// <summary>
    /// Gets whether the order goes to Sectigo as a single name order.
    /// </summary>
    public bool IsSingle => SectigoDomainNames.IsSingle(Domains);

    /// <summary>
    /// Describes the order without the CSR, the names, the approver address or the organization.
    /// </summary>
    /// <returns>The masked description.</returns>
    public override string ToString()
    {
        return $"SectigoNewOrder {{ ProductCode = {ProductCode}, Days = {Days}, Method = {Method}, Test = {Test}, Csr = *** }}";
    }
}
