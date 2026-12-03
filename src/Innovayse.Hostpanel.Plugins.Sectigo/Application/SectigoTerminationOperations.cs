using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Sectigo.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Application;

/// <summary>
/// Cancel and revoke. Sectigo has one call for both, AutoRevokeSSL: it revokes an issued certificate and rejects an order
/// that is not issued. So the plugin reads the order first and sends the call only for the state the operation is meant
/// for: a cancel never revokes an issued certificate, and a revoke never rejects an order that is being validated. A
/// cancel marks the order as cancelled in the plugin store before the call, then asks for the refund Sectigo grants
/// within its refund period; a refund Sectigo refuses is logged and does not undo the cancel.
/// </summary>
internal sealed class SectigoTerminationOperations
{
    /// <summary>
    /// The longest comment AutoRevokeSSL keeps, in characters.
    /// </summary>
    private const int MaxCommentLength = 1024;

    /// <summary>
    /// Structured logger; it never receives Sectigo's text.
    /// </summary>
    private readonly ILogger _logger;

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
    /// <param name="logger">Structured logger.</param>
    /// <param name="orders">The plugin's record of its orders.</param>
    /// <param name="reader">Reads the state of an order.</param>
    public SectigoTerminationOperations(ILogger logger, ISectigoOrders orders, SectigoOrderReader reader)
    {
        _logger = logger;
        _orders = orders;
        _reader = reader;
    }

    /// <summary>
    /// Cancels an order that is not issued.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The order and the host's reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>As <see cref="IProvisioningCertificatePlugin.CancelAsync"/> promises; <c>Pending</c> while Sectigo is issuing the certificate.</returns>
    /// <exception cref="SectigoApiException">Sectigo answered something that leaves the outcome unknown.</exception>
    public async Task<PanelActionResult> CancelAsync(ISectigoApi api, CertificateActionContext context, CancellationToken ct)
    {
        if (SectigoOrderNumbers.TryParse(context.Service.ProvisioningRef) is not { } orderNumber)
        {
            return PanelActionResult.NotFound();
        }

        var current = await _reader.ReadAsync(api, orderNumber, ct);
        if (current.Value is not { } state)
        {
            return current.Outcome == PanelOperationOutcome.NotFound
                ? PanelActionResult.NotFound()
                : PanelActionResult.Refused(current.Reason ?? PanelRefusalReason.Other);
        }

        switch (state.Status)
        {
            case CertificateStatus.Rejected or CertificateStatus.Cancelled or CertificateStatus.Revoked:
                return PanelActionResult.AlreadyDone();
            case CertificateStatus.Issued or CertificateStatus.Expired:
                // An issued certificate is not cancelled: the host decides whether to revoke it.
                return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var record = await _orders.FindAsync(orderNumber, ct) ?? new SectigoOrderRecord(orderNumber, null, false, false);

        // Marked first, because Sectigo shows the cancelled order as rejected and only this mark tells the two apart.
        await _orders.SaveAsync(record with { Cancelled = true }, ct);
        var revoked = await api.RevokeAsync(orderNumber, Comment(context.Reason), ct);
        switch (revoked.Code)
        {
            case SectigoErrorCodes.Success or SectigoErrorCodes.Rejected:
                await RefundAsync(api, orderNumber, ct);
                return PanelActionResult.Done();
            case SectigoErrorCodes.Revoked:
                return PanelActionResult.AlreadyDone();
            case SectigoErrorCodes.BeingIssued or SectigoErrorCodes.BeingIssuedWithoutReason:
                await _orders.SaveAsync(record, ct);
                return PanelActionResult.Pending();
            case SectigoErrorCodes.PermissionDenied:
                await _orders.SaveAsync(record, ct);
                return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
            default:
                throw new SectigoApiException(SectigoApiFailureKind.Unexpected, "cancel order", $"error code {revoked.Code}");
        }
    }

    /// <summary>
    /// Revokes an issued certificate. An expired certificate is refused without a call to Sectigo.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The order and the host's reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>As <see cref="IProvisioningCertificatePlugin.RevokeAsync"/> promises.</returns>
    /// <exception cref="SectigoApiException">Sectigo answered something that leaves the outcome unknown.</exception>
    public async Task<PanelActionResult> RevokeAsync(ISectigoApi api, CertificateActionContext context, CancellationToken ct)
    {
        if (SectigoOrderNumbers.TryParse(context.Service.ProvisioningRef) is not { } orderNumber)
        {
            return PanelActionResult.NotFound();
        }

        var current = await _reader.ReadAsync(api, orderNumber, ct);
        if (current.Value is not { } state)
        {
            return current.Outcome == PanelOperationOutcome.NotFound
                ? PanelActionResult.NotFound()
                : PanelActionResult.Refused(current.Reason ?? PanelRefusalReason.Other);
        }

        if (state.Status == CertificateStatus.Revoked)
        {
            return PanelActionResult.AlreadyDone();
        }

        if (state.Status == CertificateStatus.Expired)
        {
            // An expired certificate is no longer trusted, so there is nothing to revoke, and it is not "not issued yet"
            // either: the contract leaves no closer reason than Other, and no call is sent.
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        if (state.Status != CertificateStatus.Issued)
        {
            // Sending the call now would reject the order instead: that is a cancel, which the host asks for separately.
            return PanelActionResult.Refused(PanelRefusalReason.NotIssuedYet);
        }

        var revoked = await api.RevokeAsync(orderNumber, Comment(context.Reason), ct);
        switch (revoked.Code)
        {
            case SectigoErrorCodes.Success:
                _logger.LogInformation("Sectigo revoked the certificate of order {OrderNumber}.", orderNumber);
                return PanelActionResult.Done();
            case SectigoErrorCodes.Revoked:
                return PanelActionResult.AlreadyDone();
            case SectigoErrorCodes.Rejected or SectigoErrorCodes.BeingIssued or SectigoErrorCodes.BeingIssuedWithoutReason:
                return PanelActionResult.Refused(PanelRefusalReason.NotIssuedYet);
            case SectigoErrorCodes.PermissionDenied:
                return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
            default:
                throw new SectigoApiException(SectigoApiFailureKind.Unexpected, "revoke certificate", $"error code {revoked.Code}");
        }
    }

    /// <summary>
    /// Builds the comment AutoRevokeSSL keeps for the reseller's records from the host's reason.
    /// </summary>
    /// <param name="reason">The host's reason.</param>
    /// <returns>The reason without control characters, at most 1024 characters, or a fixed text when it is empty.</returns>
    private static string Comment(string reason)
    {
        var clean = new string(reason.Where(character => !char.IsControl(character)).ToArray()).Trim();
        if (clean.Length == 0)
        {
            return "Service terminated";
        }

        return clean.Length <= MaxCommentLength ? clean : clean[..MaxCommentLength];
    }

    /// <summary>
    /// Asks for the refund of a cancelled order. Sectigo grants it only within its refund period, so a refusal is logged
    /// with its code and the cancel stands.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when Sectigo answered.</returns>
    private async Task RefundAsync(ISectigoApi api, long orderNumber, CancellationToken ct)
    {
        SectigoReply refund;
        try
        {
            refund = await api.RefundAsync(orderNumber, ct);
        }
        catch (SectigoApiException exception)
        {
            // The order is already cancelled at Sectigo; throwing now would make the host retry a cancel that answers
            // AlreadyApplied and never asks again, so the operator learns of the missing refund from this line instead.
            _logger.LogWarning(
                "Sectigo cancelled order {OrderNumber} but the refund outcome is unknown ({Kind}).",
                orderNumber,
                exception.Kind);
            return;
        }

        if (refund.Succeeded)
        {
            _logger.LogInformation("Sectigo cancelled and refunded order {OrderNumber}.", orderNumber);
        }
        else
        {
            _logger.LogWarning(
                "Sectigo cancelled order {OrderNumber} but refused the refund (error code {Code}).",
                orderNumber,
                refund.Code);
        }
    }
}
