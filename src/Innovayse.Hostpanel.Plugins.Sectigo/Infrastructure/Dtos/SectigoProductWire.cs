using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Dtos;

/// <summary>
/// One product of getAvailableProducts; only the members the plugin reads.
/// </summary>
/// <param name="DefaultProductName">The product's own name.</param>
/// <param name="PoweredProductName">The name the reseller sells it under, or <see langword="null"/>.</param>
/// <param name="ProductId">The product code.</param>
/// <param name="ProductType">The validation type, for example <c>DV</c>, <c>OV</c> or <c>EV</c>.</param>
/// <param name="ProductDetails">The terms and prices.</param>
internal sealed record SectigoProductWire(
    [property: JsonPropertyName("defaultProductName")] string? DefaultProductName,
    [property: JsonPropertyName("poweredProductName")] string? PoweredProductName,
    [property: JsonPropertyName("productID")] int? ProductId,
    [property: JsonPropertyName("productType")] string? ProductType,
    [property: JsonPropertyName("productDetails")] IReadOnlyList<SectigoProductDetailWire>? ProductDetails);
