using Innovayse.Hostpanel.Plugins.Sectigo.Domain;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one Sectigo reseller account. Every method returns Sectigo's status code with the value
/// of a success; the caller decides what a negative code means for its operation. An answer that leaves the outcome
/// unknown (a call limit, an internal error, a request Sectigo calls malformed, an answer that is not the shape of the
/// call, too large or too slow, or a service that cannot be reached) is thrown as a
/// <see cref="Domain.Exceptions.SectigoApiException"/>. Sectigo's messages are never returned.
/// </summary>
public interface ISectigoApi
{
    /// <summary>
    /// Reads the products and prices of the account (getAvailableProducts).
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The price list, or <see cref="SectigoErrorCodes.PermissionDenied"/> when the login is refused.</returns>
    Task<SectigoReply<SectigoPriceList>> GetPriceListAsync(CancellationToken ct);

    /// <summary>
    /// Checks the login with the smallest report Sectigo can answer (WebHostReport of one order, statuses only).
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Zero when the login works, <see cref="SectigoErrorCodes.PermissionDenied"/> when it is refused.</returns>
    Task<SectigoReply> CheckLoginAsync(CancellationToken ct);

    /// <summary>
    /// Finds the orders placed with a foreign order number (WebHostReport by <c>foreignOrderNumber</c>).
    /// </summary>
    /// <param name="foreignOrderNumber">The reseller reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The orders; empty when there is none.</returns>
    Task<SectigoReply<IReadOnlyList<SectigoReportEntry>>> FindByForeignOrderNumberAsync(string foreignOrderNumber, CancellationToken ct);

    /// <summary>
    /// Finds an order by its number (WebHostReport by <c>orderNumber</c>), to tell an order the account does not hold from
    /// any other error.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or an empty list when the account holds none under the number.</returns>
    Task<SectigoReply<IReadOnlyList<SectigoReportEntry>>> FindByOrderNumberAsync(long orderNumber, CancellationToken ct);

    /// <summary>
    /// Places an order (AutoApplyOrder). Not idempotent by itself: the caller looks the order up first and sends a
    /// foreign order number Sectigo keeps unique.
    /// </summary>
    /// <param name="order">The order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order Sectigo took, or a negative status code.</returns>
    Task<SectigoReply<SectigoPlacedOrder>> PlaceOrderAsync(SectigoNewOrder order, CancellationToken ct);

    /// <summary>
    /// Reads the status of an order and, when asked, its certificate and CA certificates (CollectSSL).
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="withCertificate">Whether to ask for the certificate and the CA certificates.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status code (2, 1 and 0 with what was collected, or a negative code such as rejected or revoked).</returns>
    Task<SectigoReply<SectigoCollected>> CollectAsync(long orderNumber, bool withCertificate, CancellationToken ct);

    /// <summary>
    /// Reads the validation of each name of a multi-domain order (GetMDCDomainDetails).
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One entry per name, or a negative status code.</returns>
    Task<SectigoReply<IReadOnlyList<SectigoDomainDcv>>> GetDomainValidationAsync(long orderNumber, CancellationToken ct);

    /// <summary>
    /// Replaces the certificate of an order with a new CSR (AutoReplaceSSL).
    /// </summary>
    /// <param name="replacement">The reissue.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Zero, or a negative status code.</returns>
    Task<SectigoReply> ReplaceAsync(SectigoReplacement replacement, CancellationToken ct);

    /// <summary>
    /// Revokes the certificate of an order (AutoRevokeSSL with reason code 5, cessation of operation). Sectigo marks an
    /// order that is not issued as rejected instead, which is how the plugin cancels one.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="comment">The reseller's comment for its own records, at most 1024 characters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Zero, or a negative status code (-21 already revoked, -20 rejected, -26 being issued).</returns>
    Task<SectigoReply> RevokeAsync(long orderNumber, string comment, CancellationToken ct);

    /// <summary>
    /// Asks for the refund of an order (AutoRefund with reason code 11, other). Sectigo grants it only within its refund
    /// period.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Zero, or a negative status code.</returns>
    Task<SectigoReply> RefundAsync(long orderNumber, CancellationToken ct);
}
