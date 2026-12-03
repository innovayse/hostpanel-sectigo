namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// What AutoApplyOrder answered for an order it took.
/// </summary>
/// <param name="OrderNumber">Sectigo's order number.</param>
/// <param name="AwaitingPayment">Whether the order waits for payment before Sectigo processes it (status code 1).</param>
public sealed record SectigoPlacedOrder(long OrderNumber, bool AwaitingPayment);
