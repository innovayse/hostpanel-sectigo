using System.Globalization;
using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure;

/// <summary>
/// The reseller API of one Sectigo account, as <see cref="ISectigoApi"/>. It builds the form fields of each documented
/// call, sends them through <see cref="SectigoSender"/> and reads the answer into Domain types. Every form call asks for
/// the URL encoded answer (<c>responseFormat=1</c>) where the call has one. Values the plugin needs and Sectigo did not
/// send (an order number after a successful order, for example) are thrown as an unexpected answer, never guessed.
/// </summary>
internal sealed class SectigoApiClient : ISectigoApi
{
    /// <summary>
    /// The most results of a WebHostReport or entries of GetMDCDomainDetails the plugin reads. A foreign order number or an
    /// order number names one order, so this only bounds an answer that is not what was asked for.
    /// </summary>
    private const int MaxResults = 50;

    /// <summary>
    /// The separator of the names of a multi-domain order in <c>domainNames</c>.
    /// </summary>
    private const string NameSeparator = ",";

    /// <summary>
    /// Sends the calls and reads the answers.
    /// </summary>
    private readonly SectigoSender _sender;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the login.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    public SectigoApiClient(HttpClient http, SectigoEndpoint endpoint, TimeProvider time, ILogger logger, SectigoLimits limits)
    {
        _sender = new SectigoSender(http, endpoint, logger, limits, time);
    }

    /// <inheritdoc/>
    public async Task<SectigoReply<SectigoPriceList>> GetPriceListAsync(CancellationToken ct)
    {
        var call = new SectigoCall(SectigoOperations.Products, SectigoPaths.GetAvailableProducts, []);
        var reply = await _sender.SendAsync(call, ct);
        switch (reply.Status)
        {
            case HttpStatusCode.OK:
                return SectigoReply<SectigoPriceList>.Accept(SectigoErrorCodes.Success, ReadPriceList(reply.Text));
            case HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden:
                // getAvailableProducts answers a refused login, a locked account or a blocked address as 401 or 403.
                return SectigoReply<SectigoPriceList>.Fail(SectigoErrorCodes.PermissionDenied);
            default:
                throw new SectigoApiException(SectigoSender.KindOf(reply.Status), call.Operation, $"HTTP {(int)reply.Status}");
        }
    }

    /// <inheritdoc/>
    public async Task<SectigoReply> CheckLoginAsync(CancellationToken ct)
    {
        var form = await _sender.SendFormAsync(
            Report(
                Field(SectigoFields.FirstResultNo, "1"),
                Field(SectigoFields.LastResultNo, "1")),
            ct);
        return new SectigoReply(form.Code);
    }

    /// <inheritdoc/>
    public async Task<SectigoReply<IReadOnlyList<SectigoReportEntry>>> FindByForeignOrderNumberAsync(
        string foreignOrderNumber,
        CancellationToken ct)
    {
        var form = await _sender.SendFormAsync(Report(Field(SectigoFields.ForeignOrderNumber, foreignOrderNumber)), ct);
        return ReadReport(form);
    }

    /// <inheritdoc/>
    public async Task<SectigoReply<IReadOnlyList<SectigoReportEntry>>> FindByOrderNumberAsync(long orderNumber, CancellationToken ct)
    {
        var form = await _sender.SendFormAsync(Report(Field(SectigoFields.OrderNumber, SectigoOrderNumbers.Format(orderNumber))), ct);
        return ReadReport(form);
    }

    /// <inheritdoc/>
    public async Task<SectigoReply<SectigoPlacedOrder>> PlaceOrderAsync(SectigoNewOrder order, CancellationToken ct)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            Field(SectigoFields.Product, order.ProductCode.ToString(CultureInfo.InvariantCulture)),
            Field(SectigoFields.Days, order.Days.ToString(CultureInfo.InvariantCulture)),
            Field(SectigoFields.Csr, order.Csr.Pem),
            Field(SectigoFields.ServerSoftware, SectigoFields.OtherServerSoftware),
            Field(SectigoFields.IsCustomerValidated, SectigoFields.No),
            Field(SectigoFields.UniqueValue, order.UniqueValue),
            Field(SectigoFields.ForeignOrderNumber, order.ForeignOrderNumber),
            Field(SectigoFields.CheckFonIsUnique, SectigoFields.Yes),
            Field(SectigoFields.Test, order.Test ? SectigoFields.Yes : SectigoFields.No),
            Field(SectigoFields.ResponseFormat, SectigoFields.UrlEncoded),
        };
        fields.AddRange(NameFields(order.Domains, order.IsSingle, order.Method, order.Approvers));
        if (order.Organization is { } organization)
        {
            var (forename, surname) = SectigoContactNames.Of(organization);
            fields.Add(Field(SectigoFields.OrganizationName, organization.OrganizationName));
            fields.Add(Field(SectigoFields.StreetAddress1, organization.AddressLine));
            fields.Add(Field(SectigoFields.LocalityName, organization.City));
            AddWhenPresent(fields, SectigoFields.StateOrProvinceName, organization.Region);
            AddWhenPresent(fields, SectigoFields.PostalCode, organization.PostalCode);
            fields.Add(Field(SectigoFields.CountryName, organization.CountryCode));
            fields.Add(Field(SectigoFields.AppRepEmailAddress, organization.ContactEmail));
            fields.Add(Field(SectigoFields.AppRepForename, forename));
            fields.Add(Field(SectigoFields.AppRepSurname, surname));
            fields.Add(Field(SectigoFields.AppRepTelephone, organization.ContactPhone));
        }

        var call = new SectigoCall(SectigoOperations.PlaceOrder, SectigoPaths.AutoApplyOrder, fields);
        var form = await _sender.SendFormAsync(call, ct);
        if (form.Code < SectigoErrorCodes.Success)
        {
            return SectigoReply<SectigoPlacedOrder>.Fail(form.Code);
        }

        if (form.Code > SectigoErrorCodes.AwaitingPaymentOrAvailable || form.Number(SectigoFields.OrderNumber) is not { } orderNumber || orderNumber <= 0)
        {
            // The order may have been taken: throwing lets the host retry, and the retry finds it by its reference.
            throw new SectigoApiException(SectigoApiFailureKind.Unexpected, call.Operation, "the answer of a placed order has no order number");
        }

        return SectigoReply<SectigoPlacedOrder>.Accept(
            form.Code,
            new SectigoPlacedOrder(orderNumber, form.Code == SectigoErrorCodes.AwaitingPaymentOrAvailable));
    }

    /// <inheritdoc/>
    public async Task<SectigoReply<SectigoCollected>> CollectAsync(long orderNumber, bool withCertificate, CancellationToken ct)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            Field(SectigoFields.OrderNumber, SectigoOrderNumbers.Format(orderNumber)),
            Field(SectigoFields.QueryType, withCertificate ? SectigoFields.StatusAndCertificates : SectigoFields.StatusOnly),
            Field(SectigoFields.ShowValidityPeriod, SectigoFields.Yes),
            Field(SectigoFields.ShowStatusDetails, SectigoFields.Yes),
            Field(SectigoFields.ResponseFormat, SectigoFields.UrlEncoded),
        };
        if (withCertificate)
        {
            fields.Add(Field(SectigoFields.ResponseType, SectigoFields.IndividuallyEncoded));
            fields.Add(Field(SectigoFields.ResponseEncoding, SectigoFields.Base64));
        }

        var call = new SectigoCall(SectigoOperations.Collect, SectigoPaths.CollectSsl, fields);
        var form = await _sender.SendFormAsync(call, ct);
        if (form.Code < SectigoErrorCodes.Success)
        {
            return SectigoReply<SectigoCollected>.Fail(form.Code);
        }

        if (form.Code > SectigoErrorCodes.CertificateAttached)
        {
            throw new SectigoApiException(SectigoApiFailureKind.Unexpected, call.Operation, $"status code {form.Code}");
        }

        var notAfter = form.Number(SectigoFields.NotAfter) is { } seconds ? DateTimeOffset.FromUnixTimeSeconds(seconds) : (DateTimeOffset?)null;
        var dcvStatus = form.Number(SectigoFields.DcvStatus) is { } status ? (int)status : (int?)null;
        return SectigoReply<SectigoCollected>.Accept(
            form.Code,
            new SectigoCollected(
                withCertificate ? form.Text(SectigoFields.Certificate) : null,
                withCertificate ? form.Texts(SectigoFields.CaCertificate) : [],
                dcvStatus,
                notAfter));
    }

    /// <inheritdoc/>
    public async Task<SectigoReply<IReadOnlyList<SectigoDomainDcv>>> GetDomainValidationAsync(long orderNumber, CancellationToken ct)
    {
        var call = new SectigoCall(
            SectigoOperations.DomainDetails,
            SectigoPaths.GetMdcDomainDetails,
            [
                Field(SectigoFields.OrderNumber, SectigoOrderNumbers.Format(orderNumber)),
                Field(SectigoFields.ResponseFormat, SectigoFields.UrlEncoded),
            ]);
        var form = await _sender.SendFormAsync(call, ct);
        if (form.Code < SectigoErrorCodes.Success)
        {
            return SectigoReply<IReadOnlyList<SectigoDomainDcv>>.Fail(form.Code);
        }

        var names = new List<SectigoDomainDcv>();
        for (var index = 1; index <= MaxResults; index++)
        {
            var prefix = index.ToString(CultureInfo.InvariantCulture);
            if (form.Text(prefix + SectigoFields.DomainNameSuffix) is not { } domain)
            {
                break;
            }

            names.Add(new SectigoDomainDcv(
                domain.Trim().ToLowerInvariant(),
                form.Text(prefix + SectigoFields.DcvMethodSuffix),
                form.Text(prefix + SectigoFields.DcvStatusSuffix)));
        }

        return SectigoReply<IReadOnlyList<SectigoDomainDcv>>.Accept(form.Code, names);
    }

    /// <inheritdoc/>
    public async Task<SectigoReply> ReplaceAsync(SectigoReplacement replacement, CancellationToken ct)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            Field(SectigoFields.OrderNumber, SectigoOrderNumbers.Format(replacement.OrderNumber)),
            Field(SectigoFields.Csr, replacement.Csr.Pem),
            Field(SectigoFields.ServerSoftware, SectigoFields.OtherServerSoftware),
            Field(SectigoFields.UniqueValue, replacement.UniqueValue),
            Field(SectigoFields.ResponseFormat, SectigoFields.UrlEncoded),
        };
        fields.AddRange(NameFields(replacement.Domains, replacement.IsSingle, replacement.Method, replacement.Approvers));
        var form = await _sender.SendFormAsync(new SectigoCall(SectigoOperations.Replace, SectigoPaths.AutoReplaceSsl, fields), ct);
        return new SectigoReply(form.Code);
    }

    /// <inheritdoc/>
    public async Task<SectigoReply> RevokeAsync(long orderNumber, string comment, CancellationToken ct)
    {
        var call = new SectigoCall(
            SectigoOperations.Revoke,
            SectigoPaths.AutoRevokeSsl,
            [
                Field(SectigoFields.OrderNumber, SectigoOrderNumbers.Format(orderNumber)),
                Field(SectigoFields.RevocationReason, comment),
                Field(SectigoFields.CodeReason, SectigoFields.CessationOfOperation),
                Field(SectigoFields.ResponseFormat, SectigoFields.UrlEncoded),
            ]);
        var form = await _sender.SendFormAsync(call, ct);
        return new SectigoReply(form.Code);
    }

    /// <inheritdoc/>
    public Task<SectigoReply> RefundAsync(long orderNumber, CancellationToken ct)
    {
        // AutoRefund documents no responseFormat: its answer is always plain text with the status code first.
        var call = new SectigoCall(
            SectigoOperations.Refund,
            SectigoPaths.AutoRefund,
            [
                Field(SectigoFields.OrderNumber, SectigoOrderNumbers.Format(orderNumber)),
                Field(SectigoFields.RefundReasonCode, SectigoFields.RefundOther),
            ]);
        return _sender.SendLinesAsync(call, ct);
    }

    /// <summary>
    /// Builds a form field.
    /// </summary>
    /// <param name="name">The field name.</param>
    /// <param name="value">The value.</param>
    /// <returns>The field.</returns>
    private static KeyValuePair<string, string> Field(string name, string value)
    {
        return new KeyValuePair<string, string>(name, value);
    }

    /// <summary>
    /// Adds a field when it has a value.
    /// </summary>
    /// <param name="fields">The fields.</param>
    /// <param name="name">The field name.</param>
    /// <param name="value">The value, or <see langword="null"/> or white space to leave the field out.</param>
    private static void AddWhenPresent(List<KeyValuePair<string, string>> fields, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            fields.Add(Field(name, value));
        }
    }

    /// <summary>
    /// Builds the name and validation fields of an order or a reissue: <c>commonName</c> and <c>dcvMethod</c> (with the
    /// approver address of e-mail validation) for a single name, or <c>domainNames</c>, <c>primaryDomainName</c> and
    /// <c>dcvEmailAddresses</c> for several names: the approver of each name in the order of the names, or the <c>ALL…</c>
    /// token of a token method.
    /// </summary>
    /// <param name="domains">The names, the common name first.</param>
    /// <param name="single">Whether the names fit a single name order.</param>
    /// <param name="method">The validation method.</param>
    /// <param name="approvers">The approver of each name for e-mail validation.</param>
    /// <returns>The fields.</returns>
    /// <exception cref="ArgumentException">E-mail validation without an approver for every name, which the checks refuse before.</exception>
    private static List<KeyValuePair<string, string>> NameFields(
        IReadOnlyList<string> domains,
        bool single,
        CertificateDcvMethod method,
        IReadOnlyList<string> approvers)
    {
        var email = method == CertificateDcvMethod.Email;
        if (email && approvers.Count != domains.Count)
        {
            throw new ArgumentException("E-mail validation needs an approver for every name.", nameof(approvers));
        }

        if (single)
        {
            var fields = new List<KeyValuePair<string, string>>
            {
                Field(SectigoFields.CommonName, domains[0]),
                Field(SectigoFields.DcvMethod, SectigoDcvMethods.WordOf(method)),
            };
            if (email)
            {
                fields.Add(Field(SectigoFields.DcvEmailAddress, approvers[0]));
            }

            return fields;
        }

        var validation = email
            ? string.Join(NameSeparator, approvers)
            : SectigoDcvMethods.AllTokenOf(method) ?? throw new ArgumentException("The method has no token for several names.", nameof(method));
        return
        [
            Field(SectigoFields.DomainNames, string.Join(NameSeparator, domains)),
            Field(SectigoFields.PrimaryDomainName, domains[0]),
            Field(SectigoFields.DcvEmailAddresses, validation),
        ];
    }

    /// <summary>
    /// Builds a WebHostReport call that answers statuses only.
    /// </summary>
    /// <param name="filters">The filter fields.</param>
    /// <returns>The call.</returns>
    private static SectigoCall Report(params KeyValuePair<string, string>[] filters)
    {
        return new SectigoCall(
            SectigoOperations.Report,
            SectigoPaths.WebHostReport,
            [.. filters, Field(SectigoFields.ShowStatusesOnly, SectigoFields.Yes)]);
    }

    /// <summary>
    /// Reads the orders of a WebHostReport answer.
    /// </summary>
    /// <param name="form">The answer.</param>
    /// <returns>The orders, or the error code.</returns>
    /// <exception cref="SectigoApiException">The answer counts results it does not carry.</exception>
    private static SectigoReply<IReadOnlyList<SectigoReportEntry>> ReadReport(SectigoFormReply form)
    {
        if (form.Code < SectigoErrorCodes.Success)
        {
            return SectigoReply<IReadOnlyList<SectigoReportEntry>>.Fail(form.Code);
        }

        var count = form.Number(SectigoFields.NoOfResults) ?? 0;
        var entries = new List<SectigoReportEntry>();
        for (var index = 1; index <= Math.Min(count, MaxResults); index++)
        {
            var prefix = index.ToString(CultureInfo.InvariantCulture);
            if (form.Number(prefix + SectigoFields.OrderNumberSuffix) is not { } orderNumber || orderNumber <= 0)
            {
                throw new SectigoApiException(SectigoApiFailureKind.Unexpected, SectigoOperations.Report, "a result has no order number");
            }

            var foreign = form.Text(prefix + SectigoFields.ForeignOrderNumberSuffix);
            entries.Add(new SectigoReportEntry(orderNumber, string.IsNullOrEmpty(foreign) ? null : foreign));
        }

        return SectigoReply<IReadOnlyList<SectigoReportEntry>>.Accept(form.Code, entries);
    }

    /// <summary>
    /// Reads the JSON of getAvailableProducts into the price list.
    /// </summary>
    /// <param name="text">The body.</param>
    /// <returns>The price list; a product without an id or a term without its numbers is left out.</returns>
    /// <exception cref="SectigoApiException">The body is not the expected JSON.</exception>
    private static SectigoPriceList ReadPriceList(string text)
    {
        SectigoPriceListWire? wire;
        try
        {
            wire = JsonSerializer.Deserialize<SectigoPriceListWire>(text, SectigoJson.Options);
        }
        catch (JsonException)
        {
            wire = null;
        }

        if (wire?.Products is not { } products)
        {
            throw new SectigoApiException(SectigoApiFailureKind.Unexpected, SectigoOperations.Products, "the answer is not the expected JSON");
        }

        var priced = products
            .Where(product => product.ProductId is not null)
            .Select(product => new SectigoPricedProduct(
                product.ProductId ?? 0,
                product.PoweredProductName ?? product.DefaultProductName ?? string.Empty,
                product.ProductType,
                (product.ProductDetails ?? [])
                    .Where(detail => detail.ProductTermDays is not null && detail.Price is not null)
                    .Select(detail => new SectigoPricedTerm(
                        detail.ProductTermDays ?? 0,
                        detail.MinSeats ?? 1,
                        detail.MaxSeats ?? 1,
                        detail.Price ?? 0))
                    .ToList()))
            .ToList();
        return new SectigoPriceList(wire.PricingBandCurrency, priced);
    }
}
