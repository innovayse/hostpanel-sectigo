namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// One term and price of a product.
/// </summary>
/// <param name="Days">The <c>productTermDays</c>.</param>
/// <param name="MinSeats">The <c>minSeats</c>: the fewest names this price is for.</param>
/// <param name="MaxSeats">The <c>maxSeats</c>: the most names this price is for.</param>
/// <param name="Price">The <c>price</c> in the account's currency.</param>
public sealed record SectigoPricedTerm(int Days, int MinSeats, int MaxSeats, decimal Price);
