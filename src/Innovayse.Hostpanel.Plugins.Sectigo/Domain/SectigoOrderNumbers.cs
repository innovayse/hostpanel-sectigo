using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The Sectigo order number, which is the provisioning reference of a certificate service. It is a positive integer;
/// anything else names no order, so nothing is sent for it.
/// </summary>
public static class SectigoOrderNumbers
{
    /// <summary>
    /// The most digits an order number may have; more cannot be a <see cref="long"/>.
    /// </summary>
    private const int MaxDigits = 18;

    /// <summary>
    /// Reads a provisioning reference as an order number.
    /// </summary>
    /// <param name="reference">The reference the host stored, or <see langword="null"/> for an order not placed yet.</param>
    /// <returns>The order number, or <see langword="null"/> when the reference is not a positive integer of 1 to 18 ASCII digits.</returns>
    public static long? TryParse(string? reference)
    {
        if (string.IsNullOrEmpty(reference) || reference.Length > MaxDigits || !reference.All(char.IsAsciiDigit))
        {
            return null;
        }

        var number = long.Parse(reference, NumberStyles.None, CultureInfo.InvariantCulture);
        return number > 0 ? number : null;
    }

    /// <summary>
    /// Writes an order number as the provisioning reference.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>The reference: the number in invariant digits.</returns>
    public static string Format(long orderNumber)
    {
        return orderNumber.ToString(CultureInfo.InvariantCulture);
    }
}
