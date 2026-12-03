using System.Globalization;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Sectigo.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Application;

/// <summary>
/// Order, find, renew and reissue. Buying cannot be undone, so an order is keyed on the host's service reference twice
/// over: it goes to Sectigo as the foreign order number with <c>checkFONIsUnique=Y</c>, so Sectigo itself refuses a
/// second order under it, and WebHostReport is asked for an order under it before every order and after every failed
/// one. A retry after a lost answer therefore finds the first order and answers
/// <see cref="PanelOperationOutcome.AlreadyApplied"/>; it never buys twice. The unique value of the validation token is
/// derived from the reference as well, so a retry sends exactly what the first attempt sent. Nothing logged here holds the
/// CSR, a name, an address or Sectigo's message: only the order number and the status code.
/// </summary>
internal sealed class SectigoOrderOperations
{
    /// <summary>
    /// Structured logger; it never receives a CSR, a name, an address or Sectigo's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The plugin's record of its open orders.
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
    /// <param name="orders">The plugin's record of its open orders.</param>
    /// <param name="reader">Reads the state of an order.</param>
    public SectigoOrderOperations(ILogger logger, ISectigoOrders orders, SectigoOrderReader reader)
    {
        _logger = logger;
        _orders = orders;
        _reader = reader;
    }

    /// <summary>
    /// Places an order, or answers the one already placed under the service reference.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The order.</param>
    /// <param name="test">Whether to place a test order that is not billed.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>As <see cref="IProvisioningCertificatePlugin.OrderAsync"/> promises.</returns>
    /// <exception cref="SectigoApiException">Sectigo answered something that leaves the outcome unknown.</exception>
    public async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> OrderAsync(
        ISectigoApi api,
        CertificateOrderContext context,
        bool test,
        CancellationToken ct)
    {
        var foreignOrderNumber = SectigoForeignOrderNumbers.From(context.ServiceReference);
        var check = SectigoRequestChecks.Check(context.CsrPem, context.CommonName, context.Sans, context.Dcv);
        var plan = check.Request is { } checkedRequest
            ? new SectigoDcvPlan(
                checkedRequest.Method,
                checkedRequest.Domains,
                checkedRequest.Csr.Token(SectigoUniqueValues.ForOrder(foreignOrderNumber)))
            : null;

        // Looked up before anything is refused, so a retry of an order that exists is always answered with it.
        var existing = await FindAsync(api, foreignOrderNumber, plan, ct);
        if (existing.Outcome != PanelOperationOutcome.NotFound)
        {
            return existing.Value is { } found
                ? ValueResult<CertificateOrderState, PanelRefusalReason>.AlreadyDone(found)
                : existing;
        }

        if (!int.TryParse(context.ProductId, NumberStyles.None, CultureInfo.InvariantCulture, out var productCode)
            || productCode <= 0
            || SectigoTerms.DaysOf(context.TermMonths) is not { } days)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.Refused(PanelRefusalReason.ProductUnknown);
        }

        if (check.Request is not { } request || plan is null)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.Refused(check.Refusal ?? PanelRefusalReason.Other);
        }

        var order = new SectigoNewOrder(
            productCode,
            days,
            request.Csr,
            request.Domains,
            request.Method,
            request.Approvers,
            plan.Token.UniqueValue,
            foreignOrderNumber,
            context.Organization,
            test);
        var placed = await api.PlaceOrderAsync(order, ct);
        if (placed.Value is not { } accepted)
        {
            return await AfterFailedOrderAsync(api, foreignOrderNumber, plan, placed.Code, ct);
        }

        await _orders.SaveAsync(new SectigoOrderRecord(accepted.OrderNumber, plan, false, false), ct);
        _logger.LogInformation("Sectigo placed order {OrderNumber} (status code {Code}).", accepted.OrderNumber, placed.Code);
        var status = accepted.AwaitingPayment ? CertificateStatus.Pending : CertificateStatus.Validating;
        return ValueResult<CertificateOrderState, PanelRefusalReason>.Done(
            new CertificateOrderState(
                SectigoOrderNumbers.Format(accepted.OrderNumber),
                status,
                SectigoValidationSteps.Build(plan, status, null, [])));
    }

    /// <summary>
    /// Finds the order placed under a service reference.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>As <see cref="IProvisioningCertificatePlugin.FindOrderAsync"/> promises.</returns>
    /// <exception cref="SectigoApiException">Sectigo answered something that leaves the outcome unknown.</exception>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> FindOrderAsync(
        ISectigoApi api,
        CertificateFindContext context,
        CancellationToken ct)
    {
        return FindAsync(api, SectigoForeignOrderNumbers.From(context.ServiceReference), null, ct);
    }

    /// <summary>
    /// Renews an order. Sectigo's reseller API renews by placing a new order, so this is an order under the new service
    /// reference, idempotent exactly like <see cref="OrderAsync"/>. The previous order is not changed.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The new order and the reference of the order it renews.</param>
    /// <param name="test">Whether to place a test order that is not billed.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>As <see cref="OrderAsync"/>.</returns>
    /// <exception cref="SectigoApiException">Sectigo answered something that leaves the outcome unknown.</exception>
    public async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> RenewAsync(
        ISectigoApi api,
        CertificateRenewContext context,
        bool test,
        CancellationToken ct)
    {
        var result = await OrderAsync(api, context.Order, test, ct);
        if (result.Outcome == PanelOperationOutcome.Succeeded
            && result.Value is { } state
            && SectigoOrderNumbers.TryParse(context.PreviousProvisioningRef) is { } previous)
        {
            _logger.LogInformation("Sectigo order {OrderNumber} renews order {PreviousOrderNumber}.", state.ProvisioningRef, previous);
        }

        return result;
    }

    /// <summary>
    /// Reissues the certificate of an issued order with a new CSR.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="context">The order, the new CSR, the names and the validation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>As <see cref="IProvisioningCertificatePlugin.ReissueAsync"/> promises.</returns>
    /// <exception cref="SectigoApiException">Sectigo answered something that leaves the outcome unknown.</exception>
    public async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> ReissueAsync(
        ISectigoApi api,
        CertificateReissueContext context,
        CancellationToken ct)
    {
        if (SectigoOrderNumbers.TryParse(context.Service.ProvisioningRef) is not { } orderNumber)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.NotFound();
        }

        var check = SectigoRequestChecks.Check(context.CsrPem, context.CommonName, context.Sans, context.Dcv);
        if (check.Request is not { } request)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.Refused(check.Refusal ?? PanelRefusalReason.Other);
        }

        var current = await _reader.ReadAsync(api, orderNumber, ct);
        if (current.Value is not { } state)
        {
            return current;
        }

        if (state.Status != CertificateStatus.Issued)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.Refused(
                state.Status == CertificateStatus.Expired ? PanelRefusalReason.Other : PanelRefusalReason.NotIssuedYet);
        }

        var plan = new SectigoDcvPlan(request.Method, request.Domains, request.Csr.Token(SectigoUniqueValues.Create()));

        // Written before the call: if Sectigo takes the reissue and the answer is lost, the steps still show the token of
        // the new CSR. It is marked as a reissue, so reading the order (still issued with its current certificate) keeps
        // it until Sectigo completes the new validation. A refusal removes it again; the order then has its certificate
        // and needs no plan.
        await _orders.SaveAsync(new SectigoOrderRecord(orderNumber, plan, false, true), ct);
        var replacement = new SectigoReplacement(
            orderNumber,
            request.Csr,
            request.Domains,
            request.Method,
            request.Approvers,
            plan.Token.UniqueValue);
        var replaced = await api.ReplaceAsync(replacement, ct);
        if (replaced.Succeeded)
        {
            _logger.LogInformation("Sectigo reissue of order {OrderNumber} accepted.", orderNumber);
            return ValueResult<CertificateOrderState, PanelRefusalReason>.Done(
                new CertificateOrderState(
                    SectigoOrderNumbers.Format(orderNumber),
                    CertificateStatus.Validating,
                    SectigoValidationSteps.Build(plan, CertificateStatus.Validating, null, [])));
        }

        if (SectigoRefusals.OfOrder(replaced.Code) is { } reason)
        {
            await _orders.RemoveAsync(orderNumber, ct);
            _logger.LogWarning("Sectigo refused the reissue of order {OrderNumber} (error code {Code}).", orderNumber, replaced.Code);
            return ValueResult<CertificateOrderState, PanelRefusalReason>.Refused(reason);
        }

        throw new SectigoApiException(SectigoApiFailureKind.Unexpected, "replace certificate", $"error code {replaced.Code}");
    }

    /// <summary>
    /// Finds the order placed under a foreign order number through WebHostReport and reads its state. When the plugin has
    /// the validation plan of the order (an order call carries the CSR) and no record of it yet, the record is written,
    /// so an order whose first answer was lost still shows its validation steps.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="foreignOrderNumber">The foreign order number.</param>
    /// <param name="plan">The validation plan of the order, or <see langword="null"/> when the caller has none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c> with the state, <c>NotFound</c>, or <c>Refused</c> with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    /// <exception cref="SectigoApiException">Sectigo answered something that leaves the outcome unknown.</exception>
    private async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> FindAsync(
        ISectigoApi api,
        string foreignOrderNumber,
        SectigoDcvPlan? plan,
        CancellationToken ct)
    {
        var report = await api.FindByForeignOrderNumberAsync(foreignOrderNumber, ct);
        if (report.Code == SectigoErrorCodes.PermissionDenied)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
        }

        if (report.Value is not { } entries)
        {
            throw new SectigoApiException(SectigoApiFailureKind.Unexpected, "web host report", $"error code {report.Code}");
        }

        // The report was asked for this one reference, so an entry that does not repeat it still belongs to it; one that
        // names another reference does not.
        var entry = entries.FirstOrDefault(order => order.ForeignOrderNumber == foreignOrderNumber)
            ?? entries.FirstOrDefault(order => order.ForeignOrderNumber is null);
        if (entry is null)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.NotFound();
        }

        if (plan is not null && await _orders.FindAsync(entry.OrderNumber, ct) is null)
        {
            await _orders.SaveAsync(new SectigoOrderRecord(entry.OrderNumber, plan, false, false), ct);
        }

        return await _reader.ReadAsync(api, entry.OrderNumber, ct);
    }

    /// <summary>
    /// Decides the answer of an order Sectigo did not take. The order may still exist (a first attempt whose answer was
    /// lost, which <c>checkFONIsUnique</c> now refuses a second time), so the report is asked once more before anything
    /// is called a refusal.
    /// </summary>
    /// <param name="api">The account.</param>
    /// <param name="foreignOrderNumber">The foreign order number.</param>
    /// <param name="plan">The validation plan of the order.</param>
    /// <param name="code">The status code AutoApplyOrder answered.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>AlreadyApplied</c> with the order found, or <c>Refused</c> with the reason of the code.</returns>
    /// <exception cref="SectigoApiException">The code is not a final refusal and no order was found.</exception>
    private async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> AfterFailedOrderAsync(
        ISectigoApi api,
        string foreignOrderNumber,
        SectigoDcvPlan plan,
        int code,
        CancellationToken ct)
    {
        if (code != SectigoErrorCodes.PermissionDenied)
        {
            var found = await FindAsync(api, foreignOrderNumber, plan, ct);
            if (found.Value is { } state)
            {
                return ValueResult<CertificateOrderState, PanelRefusalReason>.AlreadyDone(state);
            }
        }

        // Sectigo answers a repeated foreign order number with the generic invalid-argument code, and its report can lag
        // behind the order it took. With no order found, that code may still mean the order exists: refusing it would end
        // the service while a certificate is bought, so the outcome is unknown and the host retries.
        if (code != SectigoErrorCodes.InvalidArgument && SectigoRefusals.OfOrder(code) is { } reason)
        {
            _logger.LogWarning("Sectigo refused an order (error code {Code}).", code);
            return ValueResult<CertificateOrderState, PanelRefusalReason>.Refused(reason);
        }

        throw new SectigoApiException(SectigoApiFailureKind.Unexpected, "place order", $"error code {code}");
    }
}
