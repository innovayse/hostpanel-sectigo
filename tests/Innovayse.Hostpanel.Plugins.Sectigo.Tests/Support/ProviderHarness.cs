using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sectigo.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

/// <summary>
/// The provider wired the way the host wires it, with the real classes and only the outside faked: a fake Sectigo behind a
/// fake transport, a recording logger, an in-memory plugin store and a clock the test controls. It is the one place a
/// provider is built in the tests, and it also builds the contexts the tests send. The host name is the real one of the
/// API, as the plugin sends nothing anywhere else; the fake answers in its place.
/// </summary>
internal sealed class ProviderHarness
{
    /// <summary>
    /// The host name of the saved server: the API's own, which the fake answers.
    /// </summary>
    public const string Host = "secure.trust-provider.com";

    /// <summary>
    /// The common name of the sample orders; synthetic.
    /// </summary>
    public const string CommonName = "shop.example.test";

    /// <summary>
    /// The approver address of the sample e-mail validation; synthetic.
    /// </summary>
    public const string Approver = "admin@example.test";

    /// <summary>
    /// The product code of the sample orders, a DV product of the fake price list.
    /// </summary>
    public const string ProductId = "287";

    /// <summary>
    /// The moment the clock starts at.
    /// </summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// The CSR of the sample orders, made once with a throw-away key.
    /// </summary>
    private static readonly Lazy<string> SampleCsr = new(() => TestCertificates.Csr(CommonName, "www." + CommonName));

    /// <summary>
    /// Initializes the harness with an empty account and live orders.
    /// </summary>
    /// <param name="testOrders">The value of the test orders setting, or <see langword="null"/> to leave it out.</param>
    public ProviderHarness(string? testOrders = null)
    {
        Sectigo = new FakeSectigo();
        Transport = new FakePanelTransport(Sectigo);
        Log = new RecordingLogger<SectigoProvisioningProvider>();
        Clock = new FakeTimeProvider(Now);
        Store = new FailingPluginStore();
        var settings = new Dictionary<string, string?>();
        if (testOrders is not null)
        {
            settings["integration:sectigo:testOrders"] = testOrders;
        }

        Provider = new SectigoProvisioningProvider(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            Log,
            Transport,
            Store,
            Clock);
    }

    /// <summary>
    /// Gets the CSR of the sample orders.
    /// </summary>
    public static string Csr => SampleCsr.Value;

    /// <summary>
    /// Gets the fake Sectigo.
    /// </summary>
    public FakeSectigo Sectigo { get; }

    /// <summary>
    /// Gets the fake transport.
    /// </summary>
    public FakePanelTransport Transport { get; }

    /// <summary>
    /// Gets the logger the provider writes to.
    /// </summary>
    public RecordingLogger<SectigoProvisioningProvider> Log { get; }

    /// <summary>
    /// Gets the plugin store the provider keeps its order records in.
    /// </summary>
    public FailingPluginStore Store { get; }

    /// <summary>
    /// Gets the clock.
    /// </summary>
    public FakeTimeProvider Clock { get; }

    /// <summary>
    /// Gets the provider under test.
    /// </summary>
    public SectigoProvisioningProvider Provider { get; }

    /// <summary>
    /// Builds the saved server of the fake reseller account, reached over HTTPS on the default port.
    /// </summary>
    /// <param name="password">The password to send; the fake accepts <see cref="FakeSectigo.Password"/>.</param>
    /// <param name="host">The host name of the record.</param>
    /// <param name="useSsl">The server's SSL setting.</param>
    /// <returns>The server.</returns>
    public static PanelServerConnection Server(string? password = FakeSectigo.Password, string host = Host, bool useSsl = true)
    {
        return new PanelServerConnection(7, "sectigo-one", host, null, null, useSsl, FakeSectigo.LoginName, null, password);
    }

    /// <summary>
    /// Builds an order.
    /// </summary>
    /// <param name="serviceReference">The host's service reference.</param>
    /// <param name="method">The validation method.</param>
    /// <param name="sans">The other names; the <c>www</c> counterpart by default.</param>
    /// <param name="csr">The CSR; the sample CSR by default.</param>
    /// <param name="termMonths">The term.</param>
    /// <param name="organization">The organization of an OV order, or <see langword="null"/>.</param>
    /// <param name="server">The server; the sample account by default.</param>
    /// <returns>The order.</returns>
    public static CertificateOrderContext Order(
        string serviceReference,
        CertificateDcvMethod method = CertificateDcvMethod.Cname,
        string[]? sans = null,
        string? csr = null,
        int termMonths = 12,
        CertificateOrganizationContact? organization = null,
        PanelServerConnection? server = null)
    {
        return new CertificateOrderContext(
            server ?? Server(),
            new PanelService(42, null),
            serviceReference,
            new PanelClientRef("client-9", "client@example.test", "A Client"),
            ProductId,
            termMonths,
            csr ?? Csr,
            CommonName,
            sans ?? ["www." + CommonName],
            new CertificateDcvChoice(method, method == CertificateDcvMethod.Email ? Approver : null),
            organization);
    }

    /// <summary>
    /// Builds a synthetic organization contact.
    /// </summary>
    /// <returns>The contact.</returns>
    public static CertificateOrganizationContact Organization()
    {
        return new CertificateOrganizationContact(
            "Example Trading Ltd",
            "1 Sample Street",
            "Sample City",
            null,
            "0010",
            "AM",
            "+374100000",
            "Ann Marie Example",
            "verifier@example.test",
            "+374100001");
    }

    /// <summary>
    /// Builds the account context of an order.
    /// </summary>
    /// <param name="reference">The order number as the provisioning reference.</param>
    /// <returns>The context.</returns>
    public static PanelAccountContext Account(string? reference)
    {
        return new PanelAccountContext(Server(), new PanelService(42, reference));
    }

    /// <summary>
    /// Builds the action context of an order.
    /// </summary>
    /// <param name="reference">The order number as the provisioning reference.</param>
    /// <returns>The context.</returns>
    public static CertificateActionContext Action(string? reference)
    {
        return new CertificateActionContext(Server(), new PanelService(42, reference), "Service terminated");
    }

    /// <summary>
    /// Places a sample order and answers its reference.
    /// </summary>
    /// <param name="serviceReference">The host's service reference.</param>
    /// <param name="method">The validation method.</param>
    /// <returns>The order number as the provisioning reference.</returns>
    /// <exception cref="InvalidOperationException">The order was not placed.</exception>
    public async Task<string> PlaceAsync(string serviceReference, CertificateDcvMethod method = CertificateDcvMethod.Cname)
    {
        var result = await Provider.OrderAsync(Order(serviceReference, method), CancellationToken.None);
        return result.Value?.ProvisioningRef ?? throw new InvalidOperationException($"The order was not placed: {result.Outcome}.");
    }

    /// <summary>
    /// Issues the certificate of an order at the fake, valid for a year from now.
    /// </summary>
    /// <param name="reference">The order number as the provisioning reference.</param>
    public void Issue(string reference)
    {
        Sectigo.Issue(long.Parse(reference, System.Globalization.CultureInfo.InvariantCulture), Now.AddDays(-1), Now.AddDays(364));
    }
}
