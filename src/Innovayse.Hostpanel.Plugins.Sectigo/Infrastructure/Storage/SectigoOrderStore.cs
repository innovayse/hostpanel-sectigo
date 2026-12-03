using System.Globalization;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sectigo.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Storage;

/// <summary>
/// Keeps the order records in the host's plugin store as JSON, one key per open order: <c>order:&lt;order number&gt;</c>.
/// A stored value the plugin cannot read is treated as no record, never guessed from.
/// </summary>
internal sealed class SectigoOrderStore : ISectigoOrders
{
    /// <summary>
    /// The key prefix of a record.
    /// </summary>
    private const string KeyPrefix = "order:";

    /// <summary>
    /// The plugin-wide store the host provides, scoped to this plugin alone.
    /// </summary>
    private readonly IPluginStore _store;

    /// <summary>
    /// Initializes the store of records.
    /// </summary>
    /// <param name="store">The plugin-wide store the host provides.</param>
    public SectigoOrderStore(IPluginStore store)
    {
        _store = store;
    }

    /// <inheritdoc/>
    public async Task<SectigoOrderRecord?> FindAsync(long orderNumber, CancellationToken ct)
    {
        var record = Read(await _store.GetAsync(KeyOf(orderNumber), ct));
        return record is not null && record.OrderNumber == orderNumber ? record : null;
    }

    /// <inheritdoc/>
    public Task SaveAsync(SectigoOrderRecord record, CancellationToken ct)
    {
        return _store.SetAsync(KeyOf(record.OrderNumber), JsonSerializer.Serialize(Write(record), SectigoJson.Options), ct);
    }

    /// <inheritdoc/>
    public async Task RemoveAsync(long orderNumber, CancellationToken ct)
    {
        _ = await _store.RemoveAsync(KeyOf(orderNumber), ct);
    }

    /// <summary>
    /// Builds the key of an order.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>The key.</returns>
    private static string KeyOf(long orderNumber)
    {
        return KeyPrefix + orderNumber.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Reads a stored record.
    /// </summary>
    /// <param name="text">The stored text, or <see langword="null"/>.</param>
    /// <returns>The record, or <see langword="null"/> when there is none or it cannot be read.</returns>
    private static SectigoOrderRecord? Read(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        SectigoOrderRecordWire? wire;
        try
        {
            wire = JsonSerializer.Deserialize<SectigoOrderRecordWire>(text, SectigoJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }

        return wire is null ? null : new SectigoOrderRecord(wire.OrderNumber, ReadPlan(wire.Dcv), wire.Cancelled, wire.Reissuing);
    }

    /// <summary>
    /// Reads a stored validation plan.
    /// </summary>
    /// <param name="wire">The stored plan, or <see langword="null"/>.</param>
    /// <returns>The plan, or <see langword="null"/> when there is none or a part is missing or unknown.</returns>
    private static SectigoDcvPlan? ReadPlan(SectigoDcvPlanWire? wire)
    {
        if (wire is not { Domains: { Count: > 0 } domains, Md5: { } md5, Sha256: { } sha256, UniqueValue: { } unique }
            || !Enum.IsDefined(typeof(CertificateDcvMethod), wire.Method))
        {
            return null;
        }

        return new SectigoDcvPlan((CertificateDcvMethod)wire.Method, domains, new SectigoDcvToken(md5, sha256, unique));
    }

    /// <summary>
    /// Builds the stored shape of a record.
    /// </summary>
    /// <param name="record">The record.</param>
    /// <returns>The stored shape.</returns>
    private static SectigoOrderRecordWire Write(SectigoOrderRecord record)
    {
        var plan = record.Dcv is { } dcv
            ? new SectigoDcvPlanWire((int)dcv.Method, dcv.Domains, dcv.Token.Md5, dcv.Token.Sha256, dcv.Token.UniqueValue)
            : null;
        return new SectigoOrderRecordWire(record.OrderNumber, plan, record.Cancelled, record.Reissuing);
    }
}
