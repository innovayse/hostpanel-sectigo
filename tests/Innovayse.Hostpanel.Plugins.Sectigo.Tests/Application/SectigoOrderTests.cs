using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Application;

/// <summary>
/// Placing an order: what is sent, the idempotency on the service reference, the refusals and failing safely.
/// </summary>
public sealed class SectigoOrderTests
{
    /// <summary>
    /// The path of AutoApplyOrder.
    /// </summary>
    private const string OrderPath = "/products/!AutoApplyOrder";

    /// <summary>
    /// A new single name order sends the reseller reference with the uniqueness check, the product, the term, the CSR
    /// and the CNAME method, and answers Validating with the order number.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_NewOrder_SendsTheReferenceAndAnswersTheOrder()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-100"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        Assert.Equal(CertificateStatus.Validating, result.Value.Status);
        Assert.Equal("1234567801", result.Value.ProvisioningRef);
        var sent = Assert.Single(harness.Sectigo.Requests, request => request.Path == OrderPath);
        Assert.Equal("POST", sent.Method);
        Assert.Equal(string.Empty, sent.Query);
        Assert.Equal("svc-100", sent.Field("foreignOrderNumber"));
        Assert.Equal("Y", sent.Field("checkFONIsUnique"));
        Assert.Equal("287", sent.Field("product"));
        Assert.Equal("365", sent.Field("days"));
        Assert.Equal("CNAME_CSR_HASH", sent.Field("dcvMethod"));
        Assert.Equal(ProviderHarness.CommonName, sent.Field("commonName"));
        Assert.Equal("N", sent.Field("test"));
        Assert.Equal("1", sent.Field("responseFormat"));
        Assert.StartsWith("-----BEGIN CERTIFICATE REQUEST-----", sent.Field("csr"), StringComparison.Ordinal);
        Assert.Null(sent.Field("domainNames"));
    }

    /// <summary>
    /// The reference is looked up before the order is placed.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_LooksTheReferenceUpBeforeOrdering()
    {
        var harness = new ProviderHarness();

        await harness.Provider.OrderAsync(ProviderHarness.Order("svc-101"), CancellationToken.None);

        var lookup = harness.Sectigo.Requests.FindIndex(request => request.Path == "/products/!WebHostReport" && request.Field("foreignOrderNumber") == "svc-101");
        var order = harness.Sectigo.Requests.FindIndex(request => request.Path == OrderPath);
        Assert.InRange(lookup, 0, order - 1);
    }

    /// <summary>
    /// When the answer of an order is lost, the call throws (the service stays pending), and the retry finds the order
    /// Sectigo took and answers AlreadyApplied without placing a second one.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_AnswerLost_RetryAnswersTheFirstOrderAndNeverBuysTwice()
    {
        var harness = new ProviderHarness();
        harness.Sectigo.LoseNextOrderAnswer = true;

        var lost = await Assert.ThrowsAsync<SectigoApiException>(
            () => harness.Provider.OrderAsync(ProviderHarness.Order("svc-102"), CancellationToken.None));
        var retry = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-102"), CancellationToken.None);

        Assert.Equal(SectigoApiFailureKind.Unreachable, lost.Kind);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal("1234567801", retry.Value?.ProvisioningRef);
        Assert.Single(harness.Sectigo.Orders);
        Assert.Equal(1, harness.Sectigo.CountOf(OrderPath));
    }

    /// <summary>
    /// After a lost answer the retry shows the same validation token as the first attempt sent, because the unique value
    /// is derived from the reference.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_AnswerLost_RetryShowsTheTokenOfTheFirstAttempt()
    {
        var harness = new ProviderHarness();
        harness.Sectigo.LoseNextOrderAnswer = true;
        await Assert.ThrowsAsync<SectigoApiException>(
            () => harness.Provider.OrderAsync(ProviderHarness.Order("svc-103"), CancellationToken.None));
        var sentUnique = harness.Sectigo.Requests.Single(request => request.Path == OrderPath).Field("uniqueValue");

        var retry = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-103"), CancellationToken.None);

        var step = Assert.IsType<CertificateValidationStep>(retry.Value?.ValidationSteps[0]);
        Assert.NotNull(sentUnique);
        Assert.EndsWith("." + sentUnique + ".sectigo.com", step.CnameTarget, StringComparison.Ordinal);
    }

    /// <summary>
    /// When Sectigo refuses a repeated reference although the report did not show the order yet, the plugin asks the
    /// report again and answers the order instead of a refusal.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_ReferenceAlreadyUsed_AnswersTheExistingOrder()
    {
        var harness = new ProviderHarness();
        var existing = harness.Sectigo.Seed("svc-104", ProviderHarness.CommonName);
        harness.Sectigo.HiddenReports = 1;

        var result = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-104"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(existing.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), result.Value?.ProvisioningRef);
        Assert.Equal(1, harness.Sectigo.CountOf(OrderPath));
        Assert.Single(harness.Sectigo.Orders);
    }

    /// <summary>
    /// A CSR text that holds a private key is refused with CsrInvalid; nothing is sent, nothing is stored and the key is
    /// never logged.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_CsrWithPrivateKey_IsRefusedAndNothingIsSent()
    {
        var harness = new ProviderHarness();
        var withKey = ProviderHarness.Csr + "\n" + TestCertificates.PrivateKeyPem;

        var result = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-105", csr: withKey), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.CsrInvalid, result.Reason);
        Assert.Equal(0, harness.Sectigo.CountOf(OrderPath));
        Assert.DoesNotContain(harness.Sectigo.Requests, request => request.Body.Contains("PRIVATE", StringComparison.Ordinal));
        Assert.DoesNotContain(harness.Log.Lines, line => line.Contains("PRIVATE", StringComparison.Ordinal));
    }

    /// <summary>
    /// A text that is not a certificate request is refused with CsrInvalid before anything is sent.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_NotACsr_IsRefused()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-106", csr: "not a request"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.CsrInvalid, result.Reason);
        Assert.Equal(0, harness.Sectigo.CountOf(OrderPath));
    }

    /// <summary>
    /// Sectigo's "not enough credit" is the host's LimitReached.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_NotEnoughCredit_IsRefusedWithLimitReached()
    {
        var harness = new ProviderHarness();
        harness.Sectigo.PlaceOrderCode = -15;

        var result = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-107"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.LimitReached, result.Reason);
    }

    /// <summary>
    /// A CSR Sectigo refuses (its key size) is the host's CsrInvalid.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_VendorRefusesTheCsr_IsRefusedWithCsrInvalid()
    {
        var harness = new ProviderHarness();
        harness.Sectigo.PlaceOrderCode = -13;

        var result = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-108"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.CsrInvalid, result.Reason);
    }

    /// <summary>
    /// An internal error of Sectigo leaves the outcome unknown: it is thrown, never reported as a refusal or an order.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_VendorInternalError_Throws()
    {
        var harness = new ProviderHarness();
        harness.Sectigo.PlaceOrderCode = -14;

        var failure = await Assert.ThrowsAsync<SectigoApiException>(
            () => harness.Provider.OrderAsync(ProviderHarness.Order("svc-109"), CancellationToken.None));

        Assert.Equal(SectigoApiFailureKind.ServerError, failure.Kind);
        Assert.DoesNotContain("Refused by the fake", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An error code the plugin does not know is thrown after the report found no order, never guessed into a refusal.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_UnknownErrorCode_Throws()
    {
        var harness = new ProviderHarness();
        harness.Sectigo.PlaceOrderCode = -999;

        var failure = await Assert.ThrowsAsync<SectigoApiException>(
            () => harness.Provider.OrderAsync(ProviderHarness.Order("svc-110"), CancellationToken.None));

        Assert.Equal(SectigoApiFailureKind.Unexpected, failure.Kind);
    }

    /// <summary>
    /// Sectigo answers a repeated reference with the invalid-argument code. When its report still shows no order, that
    /// is an unknown outcome, thrown so the host retries and then finds the order: it is never a refusal, and never a
    /// second purchase.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_RepeatedReferenceBeforeTheReportShowsIt_ThrowsAndTheRetryFindsTheOrder()
    {
        var harness = new ProviderHarness();
        var existing = harness.Sectigo.Seed("svc-111", ProviderHarness.CommonName);
        harness.Sectigo.HiddenReports = 2;

        var failure = await Assert.ThrowsAsync<SectigoApiException>(
            () => harness.Provider.OrderAsync(ProviderHarness.Order("svc-111"), CancellationToken.None));
        var retry = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-111"), CancellationToken.None);

        Assert.Equal(SectigoApiFailureKind.Unexpected, failure.Kind);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal(existing.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), retry.Value?.ProvisioningRef);
        Assert.Single(harness.Sectigo.Orders);
    }

    /// <summary>
    /// When the record of the order cannot be written after Sectigo took it, the call throws and the retry still finds
    /// the order by its reference and does not place a second one.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_RecordNotWritten_RetryFindsTheOrderAndNeverBuysTwice()
    {
        var harness = new ProviderHarness();
        harness.Store.FailWrites = true;

        await Assert.ThrowsAnyAsync<Exception>(
            () => harness.Provider.OrderAsync(ProviderHarness.Order("svc-112"), CancellationToken.None));
        harness.Store.FailWrites = false;
        var retry = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-112"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal(1, harness.Sectigo.CountOf(OrderPath));
        Assert.Single(harness.Sectigo.Orders);
        Assert.NotNull(await harness.Store.GetAsync("order:" + retry.Value?.ProvisioningRef, CancellationToken.None));
    }

    /// <summary>
    /// When Sectigo cannot be reached the order throws; nothing reads as issued and the message names no host.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_Unreachable_ThrowsWithoutTheAddress()
    {
        var harness = new ProviderHarness();
        harness.Sectigo.Unreachable = true;

        var failure = await Assert.ThrowsAsync<SectigoApiException>(
            () => harness.Provider.OrderAsync(ProviderHarness.Order("svc-111"), CancellationToken.None));

        Assert.Equal(SectigoApiFailureKind.Unreachable, failure.Kind);
        Assert.Null(failure.InnerException);
        Assert.DoesNotContain(ProviderHarness.Host, failure.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A login Sectigo refuses is the host's AccessDenied.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_LoginRefused_IsRefusedWithAccessDenied()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.OrderAsync(
            ProviderHarness.Order("svc-112", server: ProviderHarness.Server("Wrong-pass-1")),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal(0, harness.Sectigo.CountOf(OrderPath));
    }

    /// <summary>
    /// A server record that names another host gets nothing sent and is refused.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_OtherHost_SendsNothing()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.OrderAsync(
            ProviderHarness.Order("svc-113", server: ProviderHarness.Server(host: "collector.example.test")),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(harness.Sectigo.Requests);
    }

    /// <summary>
    /// E-mail validation for several domains sends the approver of each name, in the order of the names.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_EmailForSeveralDomains_SendsOneApproverPerName()
    {
        var harness = new ProviderHarness();
        var order = ProviderHarness.Order(
            "svc-114",
            CertificateDcvMethod.Email,
            sans: ["api.other.test"],
            csr: TestCertificates.Csr(ProviderHarness.CommonName, "api.other.test"));
        order = order with
        {
            Dcv = order.Dcv with { ApproverEmails = new Dictionary<string, string> { ["api.other.test"] = "hostmaster@other.test" } },
        };

        await harness.Provider.OrderAsync(order, CancellationToken.None);

        var sent = harness.Sectigo.Requests.Single(request => request.Path == OrderPath);
        Assert.Equal(ProviderHarness.Approver + ",hostmaster@other.test", sent.Field("dcvEmailAddresses"));
    }

    /// <summary>
    /// E-mail validation with a name that has no approver is refused with DcvMethodNotAllowed before anything is placed.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_EmailWithoutAnApprover_IsRefused()
    {
        var harness = new ProviderHarness();
        var order = ProviderHarness.Order("svc-114b", CertificateDcvMethod.Email);
        order = order with { Dcv = new CertificateDcvChoice(CertificateDcvMethod.Email, null) };

        var result = await harness.Provider.OrderAsync(order, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.DcvMethodNotAllowed, result.Reason);
        Assert.Equal(0, harness.Sectigo.CountOf(OrderPath));
    }

    /// <summary>
    /// DNS TXT validation is refused with DcvMethodNotAllowed, because Sectigo's TXT value cannot be read back to show.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_DnsTxt_IsRefused()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-114c", CertificateDcvMethod.DnsTxt), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.DcvMethodNotAllowed, result.Reason);
        Assert.Equal(0, harness.Sectigo.CountOf(OrderPath));
    }

    /// <summary>
    /// HTTP validation of a wildcard name is refused with DcvMethodNotAllowed.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_HttpForAWildcard_IsRefused()
    {
        var harness = new ProviderHarness();
        var order = ProviderHarness.Order("svc-115", CertificateDcvMethod.Http, sans: []) with
        {
            CommonName = "*.example.test",
            CsrPem = TestCertificates.Csr("*.example.test"),
        };

        var result = await harness.Provider.OrderAsync(order, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.DcvMethodNotAllowed, result.Reason);
    }

    /// <summary>
    /// A term Sectigo does not sell is refused with ProductUnknown before anything is placed.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_UnknownTerm_IsRefusedWithProductUnknown()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-116", termMonths: 7), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.ProductUnknown, result.Reason);
        Assert.Equal(0, harness.Sectigo.CountOf(OrderPath));
    }

    /// <summary>
    /// An order for several domains sends them as domainNames with the primary name and the CNAME token for all.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_SeveralDomains_SendsAMultiDomainOrder()
    {
        var harness = new ProviderHarness();
        var order = ProviderHarness.Order(
            "svc-117",
            sans: ["api.example.test"],
            csr: TestCertificates.Csr(ProviderHarness.CommonName, "api.example.test"));

        await harness.Provider.OrderAsync(order, CancellationToken.None);

        var sent = harness.Sectigo.Requests.Single(request => request.Path == OrderPath);
        Assert.Equal(ProviderHarness.CommonName + ",api.example.test", sent.Field("domainNames"));
        Assert.Equal(ProviderHarness.CommonName, sent.Field("primaryDomainName"));
        Assert.Equal("ALLCNAMECSRHASH", sent.Field("dcvEmailAddresses"));
        Assert.Null(sent.Field("commonName"));
    }

    /// <summary>
    /// An OV order sends the organization and the applicant representative, and none of it reaches a log line.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_Organization_SendsTheApplicantAndLogsNoneOfIt()
    {
        var harness = new ProviderHarness();

        await harness.Provider.OrderAsync(
            ProviderHarness.Order("svc-118", organization: ProviderHarness.Organization()),
            CancellationToken.None);

        var sent = harness.Sectigo.Requests.Single(request => request.Path == OrderPath);
        Assert.Equal("Example Trading Ltd", sent.Field("organizationName"));
        Assert.Equal("AM", sent.Field("countryName"));
        Assert.Equal("verifier@example.test", sent.Field("appRepEmailAddress"));
        Assert.Equal("Ann Marie", sent.Field("appRepForename"));
        Assert.Equal("Example", sent.Field("appRepSurname"));
        Assert.Null(sent.Field("stateOrProvinceName"));
        Assert.Null(sent.Field("organizationalUnitName"));
        Assert.DoesNotContain(harness.Log.Lines, line => line.Contains("verifier@", StringComparison.Ordinal) || line.Contains("Sample Street", StringComparison.Ordinal));
    }

    /// <summary>
    /// The given and family name of the contact are preferred over splitting the full name.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_GivenAndFamilyName_AreSentAsTheyAre()
    {
        var harness = new ProviderHarness();
        var organization = ProviderHarness.Organization() with { GivenName = "Ann", FamilyName = "Marie Example" };

        await harness.Provider.OrderAsync(ProviderHarness.Order("svc-118b", organization: organization), CancellationToken.None);

        var sent = harness.Sectigo.Requests.Single(request => request.Path == OrderPath);
        Assert.Equal("Ann", sent.Field("appRepForename"));
        Assert.Equal("Marie Example", sent.Field("appRepSurname"));
    }

    /// <summary>
    /// E-mail validation of a single name sends the approver address.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_Email_SendsTheApprover()
    {
        var harness = new ProviderHarness();

        await harness.Provider.OrderAsync(ProviderHarness.Order("svc-119", CertificateDcvMethod.Email), CancellationToken.None);

        var sent = harness.Sectigo.Requests.Single(request => request.Path == OrderPath);
        Assert.Equal("EMAIL", sent.Field("dcvMethod"));
        Assert.Equal(ProviderHarness.Approver, sent.Field("dcvEmailAddress"));
    }

    /// <summary>
    /// Neither the password, the CSR nor the approver address reaches a log line, whatever the outcome.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_LogsNoSecretAndNoCsr()
    {
        var harness = new ProviderHarness();
        harness.Sectigo.PlaceOrderCode = -15;
        await harness.Provider.OrderAsync(ProviderHarness.Order("svc-120", CertificateDcvMethod.Email), CancellationToken.None);
        harness.Sectigo.PlaceOrderCode = null;
        await harness.Provider.OrderAsync(ProviderHarness.Order("svc-121", CertificateDcvMethod.Email), CancellationToken.None);

        var csrBody = ProviderHarness.Csr.Split('\n')[1];
        Assert.NotEmpty(harness.Log.Lines);
        Assert.DoesNotContain(harness.Log.Lines, line => line.Contains(FakeSectigo.Password, StringComparison.Ordinal));
        Assert.DoesNotContain(harness.Log.Lines, line => line.Contains(csrBody, StringComparison.Ordinal));
        Assert.DoesNotContain(harness.Log.Lines, line => line.Contains(ProviderHarness.Approver, StringComparison.Ordinal));
        Assert.DoesNotContain(harness.Log.Lines, line => line.Contains("Refused by the fake", StringComparison.Ordinal));
    }

    /// <summary>
    /// With the test orders setting on, the order is sent as a test order.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_TestOrdersOn_SendsATestOrder()
    {
        var harness = new ProviderHarness("true");

        await harness.Provider.OrderAsync(ProviderHarness.Order("svc-122"), CancellationToken.None);

        Assert.Equal("Y", harness.Sectigo.Requests.Single(request => request.Path == OrderPath).Field("test"));
    }

    /// <summary>
    /// An order that waits for payment is answered Pending.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderAsync_AwaitingPayment_AnswersPending()
    {
        var harness = new ProviderHarness();
        harness.Sectigo.OrdersAwaitPayment = true;

        var result = await harness.Provider.OrderAsync(ProviderHarness.Order("svc-123"), CancellationToken.None);

        Assert.Equal(CertificateStatus.Pending, result.Value?.Status);
    }

    /// <summary>
    /// A renewal is a new order under the new reference; the previous order is not touched.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task RenewAsync_PlacesANewOrderUnderTheNewReference()
    {
        var harness = new ProviderHarness();
        var previous = await harness.PlaceAsync("svc-124");

        var renewal = await harness.Provider.RenewAsync(
            new CertificateRenewContext(ProviderHarness.Order("svc-124-r1"), previous),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, renewal.Outcome);
        Assert.NotEqual(previous, renewal.Value?.ProvisioningRef);
        Assert.Equal("svc-124-r1", harness.Sectigo.Requests.Last(request => request.Path == OrderPath).Field("foreignOrderNumber"));
    }
}
