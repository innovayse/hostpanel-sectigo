namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// What the plugin keeps about one order in the host's plugin store, under its order number, while the order is open:
/// the validation plan the client needs to publish its file or record, and whether the plugin cancelled the order. The
/// mapping from the host's service reference to the order is not kept here: Sectigo keeps it as the foreign order number
/// and WebHostReport finds it. A record is removed once its order has a certificate and no reissue of it is being
/// validated, so the store holds open orders and open reissues only.
/// </summary>
/// <param name="OrderNumber">Sectigo's order number.</param>
/// <param name="Dcv">How the names are validated, or <see langword="null"/> when the plugin does not know.</param>
/// <param name="Cancelled">
/// Whether the plugin cancelled the order. Sectigo shows a cancelled order as rejected, so this tells the two apart.
/// </param>
/// <param name="Reissuing">
/// Whether the plan is the one of a reissue. Sectigo keeps answering the order as issued with its current certificate
/// while a reissue is validated, so only this mark tells the plugin that the plan is still needed.
/// </param>
public sealed record SectigoOrderRecord(long OrderNumber, SectigoDcvPlan? Dcv, bool Cancelled, bool Reissuing);
