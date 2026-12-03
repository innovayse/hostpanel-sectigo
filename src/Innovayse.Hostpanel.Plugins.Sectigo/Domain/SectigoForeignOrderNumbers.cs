using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The foreign order number the plugin sends with an order: the reseller's own reference, which Sectigo stores on the
/// order, refuses a second time when asked to (<c>checkFONIsUnique=Y</c>) and finds again through WebHostReport. It is
/// derived from the host's service reference alone, so a retry of the same order always sends the same value.
/// </summary>
public static class SectigoForeignOrderNumbers
{
    /// <summary>
    /// The longest foreign order number Sectigo stores, in characters.
    /// </summary>
    public const int MaxLength = 64;

    /// <summary>
    /// Builds the foreign order number of a service reference: the reference itself when it is 1 to 64 ASCII letters,
    /// digits, dots, hyphens or underscores, otherwise the lower case hex SHA-256 of its UTF-8 bytes (64 characters). A
    /// reference with a comma or a space, which WebHostReport would read as a list, can so never reach the API.
    /// </summary>
    /// <param name="serviceReference">The host's service reference.</param>
    /// <returns>The foreign order number.</returns>
    /// <exception cref="ArgumentException">The reference is empty.</exception>
    public static string From(string serviceReference)
    {
        if (string.IsNullOrEmpty(serviceReference))
        {
            throw new ArgumentException("The service reference is empty.", nameof(serviceReference));
        }

        if (serviceReference.Length <= MaxLength && serviceReference.All(IsSafe))
        {
            return serviceReference;
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(serviceReference))).ToLowerInvariant();
    }

    /// <summary>
    /// Tells whether a character may stand in a foreign order number as it is.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for an ASCII letter, a digit, a dot, a hyphen or an underscore.</returns>
    private static bool IsSafe(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_';
    }
}
