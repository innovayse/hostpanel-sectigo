using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Hostpanel.Sdk.Plugins.Certificates;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// Builds the issued certificate the host receives from what CollectSSL answered: the end entity certificate and the CA
/// certificates as base64 DER. The serial number and the validity are read from the certificate itself, so they cannot
/// disagree with it. The chain is ordered from the issuer of the certificate upwards, whatever order Sectigo sent it in,
/// and a certificate that is not a certificate is never passed on. There is no private key in any of this.
/// </summary>
public static class SectigoIssuedCertificates
{
    /// <summary>
    /// The PEM label of a certificate.
    /// </summary>
    private const string CertificateLabel = "CERTIFICATE";

    /// <summary>
    /// Builds the issued certificate.
    /// </summary>
    /// <param name="certificate">The end entity certificate as base64 DER, possibly with line breaks.</param>
    /// <param name="caCertificates">The CA certificates as base64 DER.</param>
    /// <returns>The certificate and its chain, or <see langword="null"/> when a part does not decode as a certificate.</returns>
    public static IssuedCertificate? Build(string certificate, IReadOnlyList<string> caCertificates)
    {
        if (Decode(certificate) is not { } leafDer)
        {
            return null;
        }

        var cas = new List<byte[]>();
        foreach (var text in caCertificates)
        {
            if (Decode(text) is not { } der)
            {
                return null;
            }

            cas.Add(der);
        }

        try
        {
            using var leaf = new X509Certificate2(leafDer);
            var chain = OrderChain(leaf, cas);
            return new IssuedCertificate(
                Pem(leafDer),
                string.Join("\n", chain.Select(Pem)),
                leaf.SerialNumber,
                new DateTimeOffset(leaf.NotBefore.ToUniversalTime(), TimeSpan.Zero),
                new DateTimeOffset(leaf.NotAfter.ToUniversalTime(), TimeSpan.Zero));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>
    /// Decodes base64 DER that may carry white space, as a URL encoded answer delivers it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The bytes, or <see langword="null"/> when the text is empty or not base64.</returns>
    private static byte[]? Decode(string text)
    {
        var compact = string.Concat(text.Where(character => !char.IsWhiteSpace(character)));
        if (compact.Length == 0)
        {
            return null;
        }

        var buffer = new byte[compact.Length];
        return Convert.TryFromBase64String(compact, buffer, out var written) ? buffer[..written] : null;
    }

    /// <summary>
    /// Orders the CA certificates from the issuer of the end entity certificate upwards; those that are not on the path
    /// follow in the order they came.
    /// </summary>
    /// <param name="leaf">The end entity certificate.</param>
    /// <param name="cas">The CA certificates as DER.</param>
    /// <returns>The ordered DER certificates.</returns>
    /// <exception cref="CryptographicException">A CA certificate does not decode.</exception>
    private static List<byte[]> OrderChain(X509Certificate2 leaf, List<byte[]> cas)
    {
        var all = cas.Select(der => (Der: der, Certificate: new X509Certificate2(der))).ToList();
        try
        {
            var remaining = new List<(byte[] Der, X509Certificate2 Certificate)>(all);
            var ordered = new List<byte[]>();
            var issuer = leaf.IssuerName.RawData;
            var index = remaining.FindIndex(entry => IsSubject(entry.Certificate, issuer));
            while (index >= 0)
            {
                var next = remaining[index];
                remaining.RemoveAt(index);
                ordered.Add(next.Der);

                // A self signed root ends the path; without this check a root would look for itself forever.
                var nextIssuer = next.Certificate.IssuerName.RawData;
                if (IsSubject(next.Certificate, nextIssuer))
                {
                    break;
                }

                issuer = nextIssuer;
                index = remaining.FindIndex(entry => IsSubject(entry.Certificate, issuer));
            }

            ordered.AddRange(remaining.Select(entry => entry.Der));
            return ordered;
        }
        finally
        {
            foreach (var entry in all)
            {
                entry.Certificate.Dispose();
            }
        }
    }

    /// <summary>
    /// Tells whether a certificate's subject is a given distinguished name.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="name">The DER encoded distinguished name.</param>
    /// <returns><see langword="true"/> when the subject is byte for byte the name.</returns>
    private static bool IsSubject(X509Certificate2 certificate, byte[] name)
    {
        return certificate.SubjectName.RawData.AsSpan().SequenceEqual(name);
    }

    /// <summary>
    /// Writes DER as one PEM certificate block.
    /// </summary>
    /// <param name="der">The DER bytes.</param>
    /// <returns>The PEM block with 64 character lines.</returns>
    private static string Pem(byte[] der)
    {
        return new string(PemEncoding.Write(CertificateLabel, der));
    }
}
