using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Application;

/// <summary>
/// Reissuing the certificate of an order with a new CSR.
/// </summary>
public sealed class SectigoReissueTests
{
    /// <summary>
    /// The path of AutoReplaceSSL.
    /// </summary>
    private const string ReplacePath = "/products/!AutoReplaceSSL";

    /// <summary>
    /// Builds a reissue of an order with a new CSR.
    /// </summary>
    /// <param name="reference">The order number.</param>
    /// <param name="csr">The new CSR.</param>
    /// <returns>The context.</returns>
    private static CertificateReissueContext Reissue(string reference, string csr)
    {
        return new CertificateReissueContext(
            ProviderHarness.Server(),
            new PanelService(42, reference),
            csr,
            ProviderHarness.CommonName,
            ["www." + ProviderHarness.CommonName],
            new CertificateDcvChoice(CertificateDcvMethod.Http, null));
    }

    /// <summary>
    /// An issued order is reissued with the new CSR, a new unique value and the chosen method, and answers Validating with
    /// the steps of the new CSR under the same order number.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ReissueAsync_Issued_SendsTheNewCsrAndAnswersValidating()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-300");
        harness.Issue(reference);
        var newCsr = TestCertificates.Csr(ProviderHarness.CommonName, "www." + ProviderHarness.CommonName);

        var result = await harness.Provider.ReissueAsync(Reissue(reference, newCsr), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(reference, result.Value?.ProvisioningRef);
        Assert.Equal(CertificateStatus.Validating, result.Value?.Status);
        var sent = Assert.Single(harness.Sectigo.Requests, request => request.Path == ReplacePath);
        Assert.Equal(reference, sent.Field("orderNumber"));
        Assert.Equal("HTTP_CSR_HASH", sent.Field("dcvMethod"));
        Assert.Equal(newCsr.Split('\n')[1], (sent.Field("csr") ?? string.Empty).Split('\n')[1]);
        Assert.NotEqual(
            harness.Sectigo.Requests.Single(request => request.Path == "/products/!AutoApplyOrder").Field("uniqueValue"),
            sent.Field("uniqueValue"));
        Assert.Equal(1, harness.Sectigo.Order(long.Parse(reference, System.Globalization.CultureInfo.InvariantCulture)).Replacements);
    }

    /// <summary>
    /// An order that is not issued is refused with NotIssuedYet and nothing is sent.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ReissueAsync_NotIssued_IsRefusedAndNothingIsSent()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-301");

        var result = await harness.Provider.ReissueAsync(Reissue(reference, ProviderHarness.Csr), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.NotIssuedYet, result.Reason);
        Assert.Equal(0, harness.Sectigo.CountOf(ReplacePath));
    }

    /// <summary>
    /// A new CSR Sectigo refuses is the host's CsrInvalid, and no plan of the refused CSR is kept.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ReissueAsync_VendorRefusesTheCsr_IsRefusedWithCsrInvalid()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-302");
        harness.Issue(reference);
        harness.Sectigo.ReplaceCode = -10;

        var result = await harness.Provider.ReissueAsync(Reissue(reference, ProviderHarness.Csr), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.CsrInvalid, result.Reason);
        Assert.Null(await harness.Store.GetAsync("order:" + reference, CancellationToken.None));
    }

    /// <summary>
    /// A new CSR that holds a private key is refused before anything is read or sent.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ReissueAsync_PrivateKey_IsRefusedWithoutACall()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.ReissueAsync(Reissue("1234567801", TestCertificates.PrivateKeyPem), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.CsrInvalid, result.Reason);
        Assert.Empty(harness.Sectigo.Requests);
    }

    /// <summary>
    /// An order the account does not hold is NotFound.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ReissueAsync_UnknownOrder_IsNotFound()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.ReissueAsync(Reissue("987654321", ProviderHarness.Csr), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// DNS TXT validation is refused with DcvMethodNotAllowed and nothing is sent, as it is for an order.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ReissueAsync_DnsTxt_IsRefusedAndNothingIsSent()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-303");
        harness.Issue(reference);
        var context = Reissue(reference, ProviderHarness.Csr) with { Dcv = new CertificateDcvChoice(CertificateDcvMethod.DnsTxt, null) };

        var result = await harness.Provider.ReissueAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.DcvMethodNotAllowed, result.Reason);
        Assert.Equal(0, harness.Sectigo.CountOf(ReplacePath));
    }

    /// <summary>
    /// E-mail validation of a reissue sends the approver chosen for each name, in the order of the names, and the
    /// address never reaches a log line.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ReissueAsync_EmailWithAnApproverPerName_SendsEachApproverAndLogsNone()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-304");
        harness.Issue(reference);
        var other = "api." + ProviderHarness.CommonName;
        var context = Reissue(reference, ProviderHarness.Csr) with
        {
            Sans = [other],
            Dcv = new CertificateDcvChoice(CertificateDcvMethod.Email, ProviderHarness.Approver)
            {
                ApproverEmails = new Dictionary<string, string> { [other.ToUpperInvariant()] = "hostmaster@example.test" },
            },
        };

        var result = await harness.Provider.ReissueAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var sent = Assert.Single(harness.Sectigo.Requests, request => request.Path == ReplacePath);
        Assert.Equal(ProviderHarness.Approver + ",hostmaster@example.test", sent.Field("dcvEmailAddresses"));
        Assert.DoesNotContain(harness.Log.Lines, line => line.Contains("example.test", StringComparison.Ordinal) && line.Contains("@", StringComparison.Ordinal));
        Assert.DoesNotContain(harness.Log.Lines, line => line.Contains(FakeSectigo.Password, StringComparison.Ordinal));
        Assert.DoesNotContain(harness.Log.Lines, line => line.Contains(ProviderHarness.Csr.Split('\n')[1], StringComparison.Ordinal));
    }

    /// <summary>
    /// An error of Sectigo that leaves the outcome unknown is thrown, never reported as a refusal or as validating, and
    /// the message holds neither the CSR nor the password.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ReissueAsync_VendorInternalError_ThrowsWithoutSecrets()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-305");
        harness.Issue(reference);
        harness.Sectigo.ReplaceCode = -14;

        var failure = await Assert.ThrowsAsync<SectigoApiException>(
            () => harness.Provider.ReissueAsync(Reissue(reference, ProviderHarness.Csr), CancellationToken.None));

        Assert.Equal(SectigoApiFailureKind.ServerError, failure.Kind);
        Assert.DoesNotContain(FakeSectigo.Password, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderHarness.Csr.Split('\n')[1], failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// While Sectigo validates a reissue, the order still reads as issued (its current certificate stays valid) but the
    /// plan of the new CSR is kept and its steps are pending with what to publish, however often the status is read.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatusAsync_ReissueBeingValidated_KeepsThePlanAndShowsPendingSteps()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-306");
        harness.Issue(reference);
        await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);
        await harness.Provider.ReissueAsync(Reissue(reference, ProviderHarness.Csr), CancellationToken.None);
        var uniqueValue = harness.Sectigo.Requests.Single(request => request.Path == ReplacePath).Field("uniqueValue");

        await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);
        var result = await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);

        Assert.Equal(CertificateStatus.Issued, result.Value?.Status);
        Assert.NotNull(await harness.Store.GetAsync("order:" + reference, CancellationToken.None));
        var steps = result.Value?.ValidationSteps ?? [];
        Assert.Equal(2, steps.Count);
        Assert.All(steps, step =>
        {
            Assert.Equal(CertificateDcvMethod.Http, step.Method);
            Assert.Equal(CertificateValidationStepStatus.Pending, step.Status);
            Assert.EndsWith("\n" + uniqueValue, step.HttpContent, StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// Once Sectigo reports the validation of a reissue complete, its steps are passed and the plan is removed.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatusAsync_ReissueValidated_RemovesThePlan()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-307");
        harness.Issue(reference);
        await harness.Provider.ReissueAsync(Reissue(reference, ProviderHarness.Csr), CancellationToken.None);
        harness.Sectigo.Order(long.Parse(reference, System.Globalization.CultureInfo.InvariantCulture)).DcvStatus = 1;

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);

        Assert.Equal(CertificateStatus.Issued, result.Value?.Status);
        Assert.All(result.Value?.ValidationSteps ?? [], step => Assert.Equal(CertificateValidationStepStatus.Passed, step.Status));
        Assert.Null(await harness.Store.GetAsync("order:" + reference, CancellationToken.None));
    }
}
