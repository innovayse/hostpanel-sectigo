namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// One product of the price list.
/// </summary>
/// <param name="ProductId">The <c>productID</c>, the code AutoApplyOrder takes as <c>product</c>.</param>
/// <param name="Name">The name shown to the reseller: the <c>poweredProductName</c> when set, else the <c>defaultProductName</c>.</param>
/// <param name="ProductType">The <c>productType</c> word, for example <c>DV</c>, <c>OV</c> or <c>EV</c>, or <see langword="null"/>.</param>
/// <param name="Terms">The terms and prices (<c>productDetails</c>).</param>
public sealed record SectigoPricedProduct(int ProductId, string Name, string? ProductType, IReadOnlyList<SectigoPricedTerm> Terms);
