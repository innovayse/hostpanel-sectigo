using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sectigo.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;
using Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure;
using Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Application;

/// <summary>
/// Sectigo as a Hostpanel certificate plugin (<see cref="IProvisioningCertificatePlugin"/>), through the Sectigo reseller
/// API at <c>secure.trust-provider.com</c>. One instance serves every reseller account: each call carries its server
/// record, whose user name is the account's <c>loginName</c> and whose API token is its <c>loginPassword</c>, and the
/// plugin keeps no state between calls apart from its order records in the plugin store. The provisioning reference of a
/// certificate service is Sectigo's order number.
/// </summary>
/// <remarks>
/// An order is keyed on the host's service reference, sent to Sectigo as the foreign order number with
/// <c>checkFONIsUnique=Y</c>, recorded in the plugin store before it is sent and looked up in WebHostReport before every
/// order and after every failed one, so a retry never buys twice. Every answer is decided from Sectigo's numeric status
/// code only; Sectigo's message is never read, returned or logged. An answer that leaves the outcome unknown (a call
/// limit, an internal error, a code the plugin does not know, a service that cannot be reached) is thrown, so a service
/// stays pending and is never reported as issued. Private keys are never accepted: a CSR that holds one is refused
/// before anything is stored or sent, and the CSR itself is never logged.
/// </remarks>
public sealed class SectigoProvisioningProvider : ProvisioningProviderBase, IProvisioningCertificatePlugin
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "sectigo";

    /// <summary>
    /// The value of a boolean setting that is switched on.
    /// </summary>
    private const string SwitchedOn = "true";

    /// <summary>
    /// The host's transport, the only way the plugin reaches Sectigo.
    /// </summary>
    private readonly IPanelTransport _transport;

    /// <summary>
    /// The clock the deadline of a call and an expiry are measured on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Order, find, renew and reissue.
    /// </summary>
    private readonly SectigoOrderOperations _ordering;

    /// <summary>
    /// Status and download.
    /// </summary>
    private readonly SectigoStatusOperations _status;

    /// <summary>
    /// Cancel and revoke.
    /// </summary>
    private readonly SectigoTerminationOperations _termination;

    /// <summary>
    /// The product catalogue and the connection test.
    /// </summary>
    private readonly SectigoCatalogOperations _catalog;

    /// <summary>
    /// Initializes the provider; called by the plugin activator through its one public constructor.
    /// </summary>
    /// <param name="configuration">The configuration the host composed for this plugin; it holds no server data.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport, which creates the client every request is sent on.</param>
    /// <param name="store">The host's plugin-wide store, where the order records are kept.</param>
    public SectigoProvisioningProvider(
        IConfiguration configuration,
        ILogger<SectigoProvisioningProvider> logger,
        IPanelTransport transport,
        IPluginStore store)
        : this(configuration, logger, transport, store, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the provider with a clock the test controls. Internal, so the activator never sees it.
    /// </summary>
    /// <param name="configuration">The configuration the host composed for this plugin.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport.</param>
    /// <param name="store">The host's plugin-wide store.</param>
    /// <param name="time">The clock the deadline of a call and an expiry are measured on.</param>
    internal SectigoProvisioningProvider(
        IConfiguration configuration,
        ILogger<SectigoProvisioningProvider> logger,
        IPanelTransport transport,
        IPluginStore store,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _transport = transport;
        _time = time;
        var orders = new SectigoOrderStore(store);
        var reader = new SectigoOrderReader(orders, time);
        _ordering = new SectigoOrderOperations(logger, orders, reader);
        _status = new SectigoStatusOperations(orders, reader);
        _termination = new SectigoTerminationOperations(logger, orders, reader);
        _catalog = new SectigoCatalogOperations();
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<CertificateProduct>, PanelRefusalReason>> ListProductsAsync(
        CertificateCatalogContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<IReadOnlyList<CertificateProduct>>(), api => _catalog.ListProductsAsync(api, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> OrderAsync(
        CertificateOrderContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<CertificateOrderState>(), api => _ordering.OrderAsync(api, context, TestOrders(), ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> FindOrderAsync(
        CertificateFindContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<CertificateOrderState>(), api => _ordering.FindOrderAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> GetStatusAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<CertificateOrderState>(), api => _status.GetStatusAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<IssuedCertificate, PanelRefusalReason>> DownloadAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<IssuedCertificate>(), api => _status.DownloadAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> ReissueAsync(
        CertificateReissueContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<CertificateOrderState>(), api => _ordering.ReissueAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> RenewAsync(
        CertificateRenewContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Order.Server, Denied<CertificateOrderState>(), api => _ordering.RenewAsync(api, context, TestOrders(), ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> CancelAsync(CertificateActionContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _termination.CancelAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> RevokeAsync(CertificateActionContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _termination.RevokeAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestServerConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured),
            api => _catalog.TestConnectionAsync(api, ct));
    }

    /// <summary>
    /// Builds the answer of an operation that returns no value when the saved server cannot be called.
    /// </summary>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    private static PanelActionResult DeniedAction()
    {
        return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Builds the answer of an operation that returns a value when the saved server cannot be called.
    /// </summary>
    /// <typeparam name="T">The kind of value the operation answers.</typeparam>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    private static ValueResult<T, PanelRefusalReason> Denied<T>()
        where T : class
    {
        return ValueResult<T, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Reads the test orders setting.
    /// </summary>
    /// <returns><see langword="true"/> only when the setting is <c>true</c>; empty or anything else is a live order.</returns>
    private bool TestOrders()
    {
        return string.Equals(GetConfig(SectigoConfigKeys.TestOrders)?.Trim(), SwitchedOn, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Runs an operation against the account a saved server points to.
    /// </summary>
    /// <typeparam name="TResult">The kind of answer the operation gives.</typeparam>
    /// <param name="server">The server record the host saved.</param>
    /// <param name="unusable">
    /// The answer when the record cannot be called: no login or password, no SSL, or a host name or port other than the
    /// API's. Nothing is sent then.
    /// </param>
    /// <param name="run">The operation.</param>
    /// <returns>The answer of the operation, or <paramref name="unusable"/>.</returns>
    private Task<TResult> OnAccountAsync<TResult>(
        PanelServerConnection server,
        TResult unusable,
        Func<ISectigoApi, Task<TResult>> run)
    {
        var endpoint = SectigoEndpoint.TryCreate(server);
        return endpoint is null
            ? Task.FromResult(unusable)
            : run(new SectigoApiClient(_transport.CreateClient(), endpoint, _time, Logger, SectigoLimits.Default));
    }
}
