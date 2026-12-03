namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The products and prices of the reseller account, as getAvailableProducts answers them.
/// </summary>
/// <param name="Currency">The <c>pricingBandCurrency</c>, an ISO 4217 code, or <see langword="null"/> when missing.</param>
/// <param name="Products">The products.</param>
public sealed record SectigoPriceList(string? Currency, IReadOnlyList<SectigoPricedProduct> Products);
