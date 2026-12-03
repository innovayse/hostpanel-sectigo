using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Dtos;

/// <summary>
/// One term and price of a product of getAvailableProducts; only the members the plugin reads.
/// </summary>
/// <param name="ProductTermDays">The term in days.</param>
/// <param name="MinSeats">The fewest names the price is for.</param>
/// <param name="MaxSeats">The most names the price is for.</param>
/// <param name="Price">The price in the account's currency.</param>
internal sealed record SectigoProductDetailWire(
    [property: JsonPropertyName("productTermDays")] int? ProductTermDays,
    [property: JsonPropertyName("minSeats")] int? MinSeats,
    [property: JsonPropertyName("maxSeats")] int? MaxSeats,
    [property: JsonPropertyName("price")] decimal? Price);
