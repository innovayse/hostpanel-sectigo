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
/// The reads of an order: its status with the validation steps, and the download of the issued certificate and its chain.
/// Both are safe to repeat. A certificate is answered only when CollectSSL says it is issued and its content decodes as a
/// certificate; an order that is not issued is refused with <see cref="PanelRefusalReason.NotIssuedYet"/>, never answered
/// with an empty certificate.
/// </summary>
internal sealed class SectigoStatusOperations
{
    /// <summary>
    /// The plugin's record of its orders, for the cancelled mark.
    /// </summary>
    private readonly ISectigoOrders _orders;

    /// <summary>
    /// Reads the state of an order.
    /// </summary>
    private readonly SectigoOrderReader _reader;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="orders">The plugin's record of its orders.</param>
    /// <param name="reader">Reads the state of an order.</param>
    public SectigoStatusOperations(ISectigoOrders orders, SectigoOrderReader reader)
    {
        _orders = orders;
        _reader = reader;
    }

    /// <summary>
    /// Reads where an order stands.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="service">The order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>As <see cref="IProvisioningCertificatePlugin.GetStatusAsync"/> promises.</returns>
    /// <exception cref="SectigoApiException">Sectigo answered something that leaves the state unknown.</exception>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> GetStatusAsync(
        ISectigoApi api,
        PanelService service,
        CancellationToken ct)
    {
        return SectigoOrderNumbers.TryParse(service.ProvisioningRef) is { } orderNumber
            ? _reader.ReadAsync(api, orderNumber, ct)
            : Task.FromResult(ValueResult<CertificateOrderState, PanelRefusalReason>.NotFound());
    }

    /// <summary>
    /// Downloads the issued certificate and its chain.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="service">The order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>As <see cref="IProvisioningCertificatePlugin.DownloadAsync"/> promises.</returns>
    /// <exception cref="SectigoApiException">Sectigo said the certificate is issued but sent none that decodes, or answered something else that leaves the outcome unknown.</exception>
    public async Task<ValueResult<IssuedCertificate, PanelRefusalReason>> DownloadAsync(
        ISectigoApi api,
        PanelService service,
        CancellationToken ct)
    {
        if (SectigoOrderNumbers.TryParse(service.ProvisioningRef) is not { } orderNumber)
        {
            return ValueResult<IssuedCertificate, PanelRefusalReason>.NotFound();
        }

        var collected = await api.CollectAsync(orderNumber, true, ct);
        var record = await _orders.FindAsync(orderNumber, ct);
        switch (_reader.StatusOf(collected, record))
        {
            case null:
                return await _reader.ExplainAsync<IssuedCertificate>(api, orderNumber, collected.Code, ct);
            case CertificateStatus.Issued or CertificateStatus.Expired:
                var issued = collected.Value is { Certificate: { } certificate } value
                    ? SectigoIssuedCertificates.Build(certificate, value.CaCertificates)
                    : null;
                return issued is not null
                    ? ValueResult<IssuedCertificate, PanelRefusalReason>.Done(issued)
                    : throw new SectigoApiException(
                        SectigoApiFailureKind.Unexpected,
                        "collect certificate",
                        "the certificate of an issued order is missing or does not decode");
            case CertificateStatus.Pending or CertificateStatus.Validating:
                return ValueResult<IssuedCertificate, PanelRefusalReason>.Refused(PanelRefusalReason.NotIssuedYet);
            default:
                // Rejected, cancelled or revoked: there is no certificate to hand over.
                return ValueResult<IssuedCertificate, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }
    }
}
