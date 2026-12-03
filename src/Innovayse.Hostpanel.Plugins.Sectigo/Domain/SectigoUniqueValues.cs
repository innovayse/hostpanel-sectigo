using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The unique value sent with an order or a reissue (<c>uniqueValue</c>), which makes the request token of a CSR used
/// before unique. Sectigo accepts 1 to 20 ASCII letters and digits. The value is not a secret: the client publishes it in
/// the validation file or the CNAME target.
/// </summary>
public static class SectigoUniqueValues
{
    /// <summary>
    /// The characters a random unique value is drawn from: lower case letters and digits, so it also reads well as a DNS
    /// label.
    /// </summary>
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyz0123456789";

    /// <summary>
    /// The length of a unique value.
    /// </summary>
    private const int Length = 16;

    /// <summary>
    /// The text that separates the purpose from the foreign order number in the hashed input, so the value is not the
    /// plain hash of the reference.
    /// </summary>
    private const string OrderPurpose = "sectigo-unique-value:";

    /// <summary>
    /// Derives the unique value of an order from its foreign order number. A retry of the same order sends the same value,
    /// so the validation token the client was shown matches the order Sectigo may already hold, and no record has to be
    /// stored before the order is sent.
    /// </summary>
    /// <param name="foreignOrderNumber">The foreign order number of the order.</param>
    /// <returns>16 lower case hex characters.</returns>
    public static string ForOrder(string foreignOrderNumber)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(OrderPurpose + foreignOrderNumber));
        return Convert.ToHexString(hash)[..Length].ToLowerInvariant();
    }

    /// <summary>
    /// Draws a new unique value, for a reissue, which is not repeated by nature.
    /// </summary>
    /// <returns>16 random lower case letters and digits.</returns>
    public static string Create()
    {
        return RandomNumberGenerator.GetString(Alphabet, Length);
    }
}
