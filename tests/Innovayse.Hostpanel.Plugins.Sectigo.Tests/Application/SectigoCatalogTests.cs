using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Application;

/// <summary>
/// The product list of the reseller account and the connection test.
/// </summary>
public sealed class SectigoCatalogTests
{
    /// <summary>
    /// The TLS products of the price list are listed with their level, coverage, terms and the cost of the shortest term;
    /// a product that is not a TLS certificate is left out.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ListProductsAsync_MapsThePriceList()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.ListProductsAsync(new CertificateCatalogContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var products = result.Value ?? [];
        Assert.Equal(["287", "289", "335"], products.Select(product => product.Id));
        var positive = products[0];
        Assert.Equal("PositiveSSL", positive.Name);
        Assert.Equal(CertificateValidationLevel.Domain, positive.ValidationLevel);
        Assert.Equal(CertificateCoverage.Single, positive.Coverage);
        Assert.Equal([12, 24], positive.TermsMonths);
        Assert.Equal(7.50m, positive.Cost);
        Assert.Equal("USD", positive.Currency);
        Assert.Equal(CertificateCoverage.Wildcard, products[1].Coverage);
        var multi = products[2];
        Assert.Equal("Business Multi-Domain", multi.Name);
        Assert.Equal(CertificateValidationLevel.Organization, multi.ValidationLevel);
        Assert.Equal(CertificateCoverage.MultiDomain, multi.Coverage);
        Assert.Equal(100, multi.MaxSans);
    }

    /// <summary>
    /// A login Sectigo refuses lists nothing and answers AccessDenied.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ListProductsAsync_LoginRefused_IsRefused()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.ListProductsAsync(
            new CertificateCatalogContext(ProviderHarness.Server("Wrong-pass-1")),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// The login goes in the POST body to the API's address, never in the address.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ListProductsAsync_SendsTheLoginInTheBodyOnly()
    {
        var harness = new ProviderHarness();

        await harness.Provider.ListProductsAsync(new CertificateCatalogContext(ProviderHarness.Server()), CancellationToken.None);

        var sent = Assert.Single(harness.Sectigo.Requests);
        Assert.Equal("POST", sent.Method);
        Assert.Equal(string.Empty, sent.Query);
        Assert.Equal(FakeSectigo.LoginName, sent.Field("loginName"));
        Assert.Equal(FakeSectigo.Password, sent.Field("loginPassword"));
    }

    /// <summary>
    /// The connection test answers Connected for a working login.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task TestServerConnectionAsync_Works_IsConnected()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.TestServerConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
    }

    /// <summary>
    /// The connection test answers AuthenticationFailed for a refused login, and the password is not logged.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task TestServerConnectionAsync_WrongPassword_IsAuthenticationFailed()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server("Wrong-pass-1")),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
        Assert.DoesNotContain(harness.Log.Lines, line => line.Contains("Wrong-pass-1", StringComparison.Ordinal));
    }

    /// <summary>
    /// The connection test does not throw when Sectigo cannot be reached: it answers Unreachable.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task TestServerConnectionAsync_Unreachable_AnswersUnreachable()
    {
        var harness = new ProviderHarness();
        harness.Sectigo.Unreachable = true;

        var result = await harness.Provider.TestServerConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>
    /// A server saved for another host, without SSL or without a password is not configured, and nothing is sent.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task TestServerConnectionAsync_UnusableRecord_IsNotConfigured()
    {
        var harness = new ProviderHarness();
        PanelServerConnection[] servers =
        [
            ProviderHarness.Server(host: "collector.example.test"),
            ProviderHarness.Server(useSsl: false),
            ProviderHarness.Server(password: null),
        ];

        foreach (var server in servers)
        {
            var result = await harness.Provider.TestServerConnectionAsync(new PanelTestConnectionContext(server), CancellationToken.None);
            Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        }

        Assert.Empty(harness.Sectigo.Requests);
    }
}
