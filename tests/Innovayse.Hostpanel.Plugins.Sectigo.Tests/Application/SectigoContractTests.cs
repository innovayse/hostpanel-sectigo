using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Application;

/// <summary>
/// The SDK's own checks of the certificate contract (<see cref="CertificateContract"/>), run against the provider and the
/// fake Sectigo.
/// </summary>
public sealed class SectigoContractTests
{
    /// <summary>
    /// Ordering the same service reference again answers AlreadyApplied with the same order, and Sectigo holds one order.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task OrderAsync_Repeated_IsIdempotent()
    {
        var harness = new ProviderHarness();

        await CertificateContract.AssertOrderIsIdempotentAsync(harness.Provider, ProviderHarness.Order("svc-contract-1"));

        Assert.Single(harness.Sectigo.Orders);
    }

    /// <summary>
    /// Renewing under the same new service reference again answers AlreadyApplied with the same new order.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task RenewAsync_Repeated_IsIdempotent()
    {
        var harness = new ProviderHarness();
        var previous = await harness.PlaceAsync("svc-contract-2");

        await CertificateContract.AssertRenewIsIdempotentAsync(
            harness.Provider,
            new CertificateRenewContext(ProviderHarness.Order("svc-contract-2-renewal"), previous));

        Assert.Equal(2, harness.Sectigo.Orders.Count);
    }

    /// <summary>
    /// The order placed under a service reference is found by it.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task FindOrderAsync_AfterOrder_FindsTheSameOrder()
    {
        var harness = new ProviderHarness();

        await CertificateContract.AssertOrderIsFoundByServiceReferenceAsync(harness.Provider, ProviderHarness.Order("svc-contract-3"));
    }

    /// <summary>
    /// A reference and an order number the account does not hold are NotFound for find, status, download and cancel.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task UnknownOrder_IsNotFound()
    {
        var harness = new ProviderHarness();

        await CertificateContract.AssertUnknownOrderIsNotFoundAsync(
            harness.Provider,
            ProviderHarness.Server(),
            "svc-never-ordered",
            new PanelService(9, "987654321"));
    }

    /// <summary>
    /// Cancelling an order that is not issued, again and again, answers Succeeded and then AlreadyApplied.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task CancelAsync_Repeated_IsIdempotent()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-contract-4");

        await CertificateContract.AssertCancelIsIdempotentAsync(harness.Provider, ProviderHarness.Action(reference));
    }

    /// <summary>
    /// The manifest declares <c>certificateRevoke</c>, and revoking an issued certificate, again and again, answers
    /// Succeeded and then AlreadyApplied, as the capability promises.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task RevokeAsync_Repeated_IsIdempotent()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-contract-5");
        harness.Issue(reference);

        var declared = RepositoryFiles.ReadManifestText().Contains("\"" + PluginCapabilities.CertificateRevoke + "\"", StringComparison.Ordinal);

        Assert.True(declared);
        await CertificateContract.AssertRevokeMatchesCapabilityAsync(harness.Provider, ProviderHarness.Action(reference), declared);
    }

    /// <summary>
    /// The product list has every product once, with defined levels and coverage, positive terms and a cost with a
    /// currency.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task ListProductsAsync_IsWellFormed()
    {
        var harness = new ProviderHarness();

        var products = await CertificateContract.AssertCatalogIsWellFormedAsync(
            harness.Provider,
            new CertificateCatalogContext(ProviderHarness.Server()));

        Assert.NotEmpty(products);
    }

    /// <summary>
    /// The download of an issued certificate has a PEM leaf, a serial number, a validity and no private key.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task DownloadAsync_Issued_IsWellFormed()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-contract-6");
        harness.Issue(reference);

        await CertificateContract.AssertDownloadIsWellFormedAsync(harness.Provider, ProviderHarness.Account(reference));
    }

    /// <summary>
    /// The download of an order that is not issued is refused with NotIssuedYet.
    /// </summary>
    /// <returns>A task that completes when the check is done.</returns>
    [Fact]
    public async Task DownloadAsync_BeforeIssue_IsRefused()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-contract-7");

        await CertificateContract.AssertDownloadBeforeIssueIsRefusedAsync(harness.Provider, ProviderHarness.Account(reference));
    }

    /// <summary>
    /// The contexts the plugin receives print the CSR, the approver address and the organization contact masked.
    /// </summary>
    [Fact]
    public void Contexts_HidePersonalData()
    {
        CertificateContract.AssertContextsHidePersonalData(
            ProviderHarness.Order("svc-contract-8", CertificateDcvMethod.Email, organization: ProviderHarness.Organization()));
    }
}
