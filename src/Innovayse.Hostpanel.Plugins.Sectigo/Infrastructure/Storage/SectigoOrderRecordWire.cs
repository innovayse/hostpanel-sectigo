using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Storage;

/// <summary>
/// The stored shape of an order record. Its names are the plugin's own and never change once released, because stored
/// records outlive a release.
/// </summary>
/// <param name="OrderNumber">Sectigo's order number.</param>
/// <param name="Dcv">The validation plan, or <see langword="null"/>.</param>
/// <param name="Cancelled">Whether the plugin cancelled the order.</param>
/// <param name="Reissuing">Whether the plan is the one of a reissue; absent (false) in records written before it existed.</param>
internal sealed record SectigoOrderRecordWire(
    [property: JsonPropertyName("orderNumber")] long OrderNumber,
    [property: JsonPropertyName("dcv")] SectigoDcvPlanWire? Dcv,
    [property: JsonPropertyName("cancelled")] bool Cancelled,
    [property: JsonPropertyName("reissuing")] bool Reissuing);
