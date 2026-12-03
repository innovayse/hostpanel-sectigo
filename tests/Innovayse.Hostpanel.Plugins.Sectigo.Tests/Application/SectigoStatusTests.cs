using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Application;

/// <summary>
/// Reading where an order stands, the validation steps the client sees, and the download.
/// </summary>
public sealed class SectigoStatusTests
{
    /// <summary>
    /// A CNAME order being validated shows one pending step per name with the record to create, built from the hashes of
    /// the DER CSR and the unique value.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatusAsync_PendingCnameValidation_ShowsTheRecordToCreate()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-200");
        var der = TestCertificates.CsrDer(ProviderHarness.Csr);
        var md5 = Convert.ToHexString(MD5.HashData(der)).ToLowerInvariant();
        var sha256 = Convert.ToHexString(SHA256.HashData(der)).ToLowerInvariant();

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        Assert.Equal(CertificateStatus.Validating, result.Value.Status);
        Assert.Equal(2, result.Value.ValidationSteps.Count);
        var step = result.Value.ValidationSteps[0];
        Assert.Equal(ProviderHarness.CommonName, step.Name);
        Assert.Equal(CertificateDcvMethod.Cname, step.Method);
        Assert.Equal(CertificateValidationStepStatus.Pending, step.Status);
        Assert.Equal("_" + md5 + "." + ProviderHarness.CommonName, step.CnameHost);
        Assert.NotNull(step.CnameTarget);
        Assert.StartsWith(sha256[..32] + "." + sha256[32..] + ".", step.CnameTarget, StringComparison.Ordinal);
        Assert.EndsWith(".sectigo.com", step.CnameTarget, StringComparison.Ordinal);
    }

    /// <summary>
    /// An HTTP order shows the address of the validation file and its three lines.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatusAsync_HttpValidation_ShowsTheFileToPublish()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-201", CertificateDcvMethod.Http);
        var der = TestCertificates.CsrDer(ProviderHarness.Csr);
        var md5 = Convert.ToHexString(MD5.HashData(der));
        var sha256 = Convert.ToHexString(SHA256.HashData(der)).ToLowerInvariant();

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);

        var step = Assert.IsType<CertificateValidationStep>(result.Value?.ValidationSteps[0]);
        Assert.Equal("http://" + ProviderHarness.CommonName + "/.well-known/pki-validation/" + md5 + ".txt", step.HttpUrl);
        var lines = (step.HttpContent ?? string.Empty).Split('\n');
        Assert.Equal(3, lines.Length);
        Assert.Equal(sha256, lines[0]);
        Assert.Equal("sectigo.com", lines[1]);
        Assert.Matches("^[0-9a-f]{16}$", lines[2]);
    }

    /// <summary>
    /// Once Sectigo saw the validation, the steps are passed while the order is still being processed.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatusAsync_ValidationSeen_StepsArePassed()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-202");
        harness.Sectigo.Order(long.Parse(reference, System.Globalization.CultureInfo.InvariantCulture)).DcvStatus = 1;

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);

        Assert.All(result.Value?.ValidationSteps ?? [], step => Assert.Equal(CertificateValidationStepStatus.Passed, step.Status));
    }

    /// <summary>
    /// A multi-domain order takes the status of each name from GetMDCDomainDetails.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatusAsync_MultiDomain_TakesEachNameFromTheDomainDetails()
    {
        var harness = new ProviderHarness();
        var order = ProviderHarness.Order(
            "svc-203",
            sans: ["api.example.test"],
            csr: TestCertificates.Csr(ProviderHarness.CommonName, "api.example.test"));
        var reference = (await harness.Provider.OrderAsync(order, CancellationToken.None)).Value?.ProvisioningRef ?? string.Empty;
        harness.Sectigo.Order(long.Parse(reference, System.Globalization.CultureInfo.InvariantCulture)).ValidatedDomains.Add("api.example.test");

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);

        var steps = result.Value?.ValidationSteps ?? [];
        Assert.Equal(CertificateValidationStepStatus.Pending, steps.Single(step => step.Name == ProviderHarness.CommonName).Status);
        Assert.Equal(CertificateValidationStepStatus.Passed, steps.Single(step => step.Name == "api.example.test").Status);
    }

    /// <summary>
    /// An issued order reads as issued, with its validity, every step passed, and its record gone from the plugin store.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatusAsync_Issued_IsIssuedAndTheRecordIsRemoved()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-204");
        Assert.NotNull(await harness.Store.GetAsync("order:" + reference, CancellationToken.None));
        harness.Issue(reference);

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);

        Assert.Equal(CertificateStatus.Issued, result.Value?.Status);
        Assert.NotNull(result.Value?.NotAfter);
        Assert.All(result.Value?.ValidationSteps ?? [], step => Assert.Equal(CertificateValidationStepStatus.Passed, step.Status));
        Assert.Null(await harness.Store.GetAsync("order:" + reference, CancellationToken.None));
    }

    /// <summary>
    /// A certificate whose validity ended reads as expired.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatusAsync_PastNotAfter_IsExpired()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-205");
        harness.Issue(reference);
        harness.Clock.Advance(TimeSpan.FromDays(400));

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);

        Assert.Equal(CertificateStatus.Expired, result.Value?.Status);
    }

    /// <summary>
    /// An order that waits for payment reads as pending; one Sectigo rejected reads as rejected with its steps failed.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatusAsync_AwaitingPaymentAndRejected_AreReadFromTheirCodes()
    {
        var harness = new ProviderHarness();
        var waiting = await harness.PlaceAsync("svc-206");
        var rejected = await harness.PlaceAsync("svc-207");
        harness.Sectigo.Order(long.Parse(waiting, System.Globalization.CultureInfo.InvariantCulture)).CollectCode = -22;
        harness.Sectigo.Order(long.Parse(rejected, System.Globalization.CultureInfo.InvariantCulture)).CollectCode = -20;

        var pending = await harness.Provider.GetStatusAsync(ProviderHarness.Account(waiting), CancellationToken.None);
        var refused = await harness.Provider.GetStatusAsync(ProviderHarness.Account(rejected), CancellationToken.None);

        Assert.Equal(CertificateStatus.Pending, pending.Value?.Status);
        Assert.Equal(CertificateStatus.Rejected, refused.Value?.Status);
        Assert.All(refused.Value?.ValidationSteps ?? [], step => Assert.Equal(CertificateValidationStepStatus.Failed, step.Status));
    }

    /// <summary>
    /// A reference that is not an order number is NotFound without a call.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatusAsync_ReferenceNotAnOrderNumber_IsNotFoundWithoutACall()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.Account("not-a-number"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(harness.Sectigo.Requests);
    }

    /// <summary>
    /// When Sectigo cannot be reached the status is thrown, never read as issued.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatusAsync_Unreachable_Throws()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-208");
        harness.Issue(reference);
        harness.Sectigo.Unreachable = true;

        await Assert.ThrowsAsync<SectigoApiException>(
            () => harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None));
    }

    /// <summary>
    /// The download answers the leaf and the chain ordered from the leaf's issuer up to the root, whatever order Sectigo
    /// sent them in, with the serial and the validity of the leaf.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task DownloadAsync_Issued_AnswersTheLeafAndTheOrderedChain()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-209");
        harness.Issue(reference);

        var result = await harness.Provider.DownloadAsync(ProviderHarness.Account(reference), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        using var leaf = X509Certificate2.CreateFromPem(result.Value.CertificatePem);
        Assert.Equal(leaf.SerialNumber, result.Value.SerialNumber);
        Assert.Equal(ProviderHarness.Now.AddDays(364).ToUnixTimeSeconds(), result.Value.NotAfter.ToUnixTimeSeconds());
        var chain = new X509Certificate2Collection();
        chain.ImportFromPem(result.Value.ChainPem);
        Assert.Equal(2, chain.Count);
        Assert.Equal(TestCertificates.IntermediateDer, chain[0].RawData);
        Assert.Equal(TestCertificates.RootDer, chain[1].RawData);
        Assert.DoesNotContain("PRIVATE KEY", result.Value.CertificatePem + result.Value.ChainPem, StringComparison.Ordinal);
    }

    /// <summary>
    /// A revoked certificate is not handed over.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task DownloadAsync_Revoked_IsRefused()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-210");
        harness.Issue(reference);
        await harness.Provider.RevokeAsync(ProviderHarness.Action(reference), CancellationToken.None);

        var result = await harness.Provider.DownloadAsync(ProviderHarness.Account(reference), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
    }
}
