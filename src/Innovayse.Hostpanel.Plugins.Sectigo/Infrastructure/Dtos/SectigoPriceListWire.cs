using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Dtos;

/// <summary>
/// The answer of getAvailableProducts; only the members the plugin reads.
/// </summary>
/// <param name="PricingBandCurrency">The ISO 4217 code of the prices.</param>
/// <param name="Products">The products.</param>
internal sealed record SectigoPriceListWire(
    [property: JsonPropertyName("pricingBandCurrency")] string? PricingBandCurrency,
    [property: JsonPropertyName("products")] IReadOnlyList<SectigoProductWire>? Products);
