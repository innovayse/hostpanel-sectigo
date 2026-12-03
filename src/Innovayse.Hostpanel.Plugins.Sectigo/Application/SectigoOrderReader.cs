using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Sectigo.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Application;

/// <summary>
/// Reads where an order stands: its status from CollectSSL, its validation steps from the plugin's plan and, for a
/// multi-domain order still being validated, from GetMDCDomainDetails. A status code that says nothing about the order is
/// explained by asking WebHostReport for the order number: no such order is <see cref="PanelOperationOutcome.NotFound"/>,
/// anything else is thrown, so an order is never reported in a state Sectigo did not state. Once an order has a
/// certificate its record is removed from the plugin store, because its validation plan is no longer needed. A reissue is
/// the exception: Sectigo keeps answering the order as issued with its current certificate while the new CSR is
/// validated, so the record of a reissue is kept, and its steps show that validation, until Sectigo reports it complete.
/// </summary>
internal sealed class SectigoOrderReader
{
    /// <summary>
    /// The plugin's record of its orders, for the validation plan and the cancelled mark.
    /// </summary>
    private readonly ISectigoOrders _orders;

    /// <summary>
    /// The clock an expiry is measured on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the reader.
    /// </summary>
    /// <param name="orders">The plugin's record of its orders.</param>
    /// <param name="time">The clock an expiry is measured on.</param>
    public SectigoOrderReader(ISectigoOrders orders, TimeProvider time)
    {
        _orders = orders;
        _time = time;
    }

    /// <summary>
    /// Reads the state of an order.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c> with the state, <c>NotFound</c>, or <c>Refused</c> with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    /// <exception cref="SectigoApiException">Sectigo answered something that leaves the state unknown.</exception>
    public async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> ReadAsync(
        ISectigoApi api,
        long orderNumber,
        CancellationToken ct)
    {
        var collected = await api.CollectAsync(orderNumber, false, ct);
        var record = await _orders.FindAsync(orderNumber, ct);
        var status = StatusOf(collected, record);
        if (status is not { } known)
        {
            return await ExplainAsync<CertificateOrderState>(api, orderNumber, collected.Code, ct);
        }

        var dcvStatus = collected.Value?.DcvStatus;
        var reissuing = record is { Reissuing: true }
            && known == CertificateStatus.Issued
            && !SectigoValidationSteps.IsComplete(dcvStatus);

        // The order stays issued (its current certificate is valid and can be downloaded or revoked); only the steps
        // follow the validation of the reissue.
        var stepsStatus = reissuing ? CertificateStatus.Validating : known;
        var names = await NamesAsync(api, orderNumber, record?.Dcv, stepsStatus, ct);
        var steps = SectigoValidationSteps.Build(record?.Dcv, stepsStatus, dcvStatus, names);
        if (record is not null && SectigoStatuses.WasIssued(known) && !reissuing)
        {
            // The plan only serves validation, which is over: dropping it keeps the store's key quota for open orders.
            await _orders.RemoveAsync(orderNumber, ct);
        }

        return ValueResult<CertificateOrderState, PanelRefusalReason>.Done(
            new CertificateOrderState(SectigoOrderNumbers.Format(orderNumber), known, steps)
            {
                NotAfter = collected.Value?.NotAfter,
            });
    }

    /// <summary>
    /// Reads the status of an order from an answer of CollectSSL.
    /// </summary>
    /// <param name="collected">The answer.</param>
    /// <param name="record">The plugin's record of the order, or <see langword="null"/>.</param>
    /// <returns>The status, or <see langword="null"/> when the code is not a status of the order.</returns>
    public CertificateStatus? StatusOf(SectigoReply<SectigoCollected> collected, SectigoOrderRecord? record)
    {
        return SectigoStatuses.Of(
            collected.Code,
            collected.Value?.NotAfter,
            record?.Cancelled ?? false,
            _time.GetUtcNow());
    }

    /// <summary>
    /// Explains a status code of CollectSSL that is not a status of the order.
    /// </summary>
    /// <typeparam name="T">The value of the operation that read the order.</typeparam>
    /// <param name="api">The account.</param>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="code">The status code CollectSSL answered.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Refused</c> with <see cref="PanelRefusalReason.AccessDenied"/> for a refused login, or <c>NotFound</c> when the account holds no such order.</returns>
    /// <exception cref="SectigoApiException">The account holds the order, or the report could not tell.</exception>
    public async Task<ValueResult<T, PanelRefusalReason>> ExplainAsync<T>(
        ISectigoApi api,
        long orderNumber,
        int code,
        CancellationToken ct)
        where T : class
    {
        if (code == SectigoErrorCodes.PermissionDenied)
        {
            return ValueResult<T, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
        }

        var report = await api.FindByOrderNumberAsync(orderNumber, ct);
        if (report.Code == SectigoErrorCodes.PermissionDenied)
        {
            return ValueResult<T, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
        }

        if (report.Value is { Count: 0 })
        {
            return ValueResult<T, PanelRefusalReason>.NotFound();
        }

        throw new SectigoApiException(
            SectigoApiFailureKind.Unexpected,
            "collect certificate",
            $"error code {code} for an order the account holds");
    }

    /// <summary>
    /// Reads the validation of each name of a multi-domain order that is still being validated.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="plan">The plugin's plan, or <see langword="null"/>.</param>
    /// <param name="status">The status of the order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The names; empty for a single name order, an order past validation, or when Sectigo answered an error.</returns>
    private static async Task<IReadOnlyList<SectigoDomainDcv>> NamesAsync(
        ISectigoApi api,
        long orderNumber,
        SectigoDcvPlan? plan,
        CertificateStatus status,
        CancellationToken ct)
    {
        if (plan is null || SectigoDomainNames.IsSingle(plan.Domains) || status != CertificateStatus.Validating)
        {
            return [];
        }

        // The per name detail only refines the steps; the order's own status already came from CollectSSL, so an error
        // here leaves the steps at the order's dcvStatus instead of failing the read.
        var names = await api.GetDomainValidationAsync(orderNumber, ct);
        return names.Value ?? [];
    }
}
