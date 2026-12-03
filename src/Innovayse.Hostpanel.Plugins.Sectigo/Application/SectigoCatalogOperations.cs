using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Sectigo.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Application;

/// <summary>
/// The product catalogue of the reseller account and the connection test. Both only read.
/// </summary>
internal sealed class SectigoCatalogOperations
{
    /// <summary>
    /// Lists the TLS products and prices the account can order.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>As <see cref="IProvisioningCertificatePlugin.ListProductsAsync"/> promises.</returns>
    /// <exception cref="SectigoApiException">Sectigo answered something that leaves the list unknown.</exception>
    public async Task<ValueResult<IReadOnlyList<CertificateProduct>, PanelRefusalReason>> ListProductsAsync(
        ISectigoApi api,
        CancellationToken ct)
    {
        var prices = await api.GetPriceListAsync(ct);
        if (prices.Value is { } list)
        {
            return ValueResult<IReadOnlyList<CertificateProduct>, PanelRefusalReason>.Done(SectigoCatalog.Products(list));
        }

        return prices.Code == SectigoErrorCodes.PermissionDenied
            ? ValueResult<IReadOnlyList<CertificateProduct>, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied)
            : throw new SectigoApiException(SectigoApiFailureKind.Unexpected, "available products", $"error code {prices.Code}");
    }

    /// <summary>
    /// Checks that the saved login reaches the account. It never throws for a service that cannot be reached: that is
    /// the answer it gives.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Connected</c>, <c>AuthenticationFailed</c> for a refused login, or <c>Unreachable</c>.</returns>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(ISectigoApi api, CancellationToken ct)
    {
        try
        {
            var login = await api.CheckLoginAsync(ct);
            if (login.Succeeded)
            {
                return PanelConnectionTestResult.Connected(null, null);
            }

            return PanelConnectionTestResult.Failed(
                login.Code == SectigoErrorCodes.PermissionDenied
                    ? PanelConnectionOutcome.AuthenticationFailed
                    : PanelConnectionOutcome.Unreachable);
        }
        catch (SectigoApiException)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }
}
