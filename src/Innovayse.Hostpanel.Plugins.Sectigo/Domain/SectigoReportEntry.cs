namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// One order of a WebHostReport answer: its number and the foreign order number it was placed with.
/// </summary>
/// <param name="OrderNumber">Sectigo's order number.</param>
/// <param name="ForeignOrderNumber">The reseller reference of the order, or <see langword="null"/> when it has none.</param>
public sealed record SectigoReportEntry(long OrderNumber, string? ForeignOrderNumber);
