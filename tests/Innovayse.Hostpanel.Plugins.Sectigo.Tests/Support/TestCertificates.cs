using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

/// <summary>
/// Synthetic CSRs and certificates for the tests, made with throw-away keys at run time, so no fixture holds real key
/// material and the hashes the plugin computes can be checked against the bytes they came from.
/// </summary>
internal static class TestCertificates
{
    /// <summary>
    /// A text shaped like a PEM private key, which the plugin must refuse wherever it appears.
    /// </summary>
    public const string PrivateKeyPem = "-----BEGIN PRIVATE KEY-----\nMIIEvQIBADANBgkqhkiG9w0BAQEFAASCBKcwggSjAgEAAoIBAQ\n-----END PRIVATE KEY-----";

    /// <summary>
    /// The size of the RSA keys the tests generate, in bits.
    /// </summary>
    private const int RsaBits = 2048;

    /// <summary>
    /// The self signed root the test chains end at, made once.
    /// </summary>
    private static readonly Lazy<X509Certificate2> Root = new(CreateRoot);

    /// <summary>
    /// The intermediate CA, with its key, that signs every test leaf, made once.
    /// </summary>
    private static readonly Lazy<X509Certificate2> Intermediate = new(CreateIntermediate);

    /// <summary>
    /// Gets the DER bytes of the test root.
    /// </summary>
    public static byte[] RootDer => Root.Value.RawData;

    /// <summary>
    /// Gets the DER bytes of the test intermediate.
    /// </summary>
    public static byte[] IntermediateDer => Intermediate.Value.RawData;

    /// <summary>
    /// Creates a CSR with a new key.
    /// </summary>
    /// <param name="commonName">The common name.</param>
    /// <param name="sans">The other names; the common name is always a subject alternative name too.</param>
    /// <returns>The CSR as one PEM block; the key is thrown away.</returns>
    public static string Csr(string commonName, params string[] sans)
    {
        using var key = RSA.Create(RsaBits);
        var request = new CertificateRequest($"CN={commonName}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(commonName);
        foreach (var san in sans)
        {
            names.AddDnsName(san);
        }

        request.CertificateExtensions.Add(names.Build());
        return request.CreateSigningRequestPem();
    }

    /// <summary>
    /// Reads the DER bytes of a PEM CSR, as the plugin hashes them.
    /// </summary>
    /// <param name="csrPem">The CSR.</param>
    /// <returns>The DER bytes.</returns>
    public static byte[] CsrDer(string csrPem)
    {
        var fields = PemEncoding.Find(csrPem);
        return Convert.FromBase64String(csrPem[fields.Base64Data]);
    }

    /// <summary>
    /// Issues a leaf certificate from the test intermediate.
    /// </summary>
    /// <param name="commonName">The common name.</param>
    /// <param name="notBefore">The start of the validity.</param>
    /// <param name="notAfter">The end of the validity.</param>
    /// <returns>The DER bytes of the leaf.</returns>
    public static byte[] Leaf(string commonName, DateTimeOffset notBefore, DateTimeOffset notAfter)
    {
        using var key = RSA.Create(RsaBits);
        var request = new CertificateRequest($"CN={commonName}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        using var leaf = request.Create(Intermediate.Value, notBefore, notAfter, [0x0A, 0x1B, 0x2C, 0x3D]);
        return leaf.RawData;
    }

    /// <summary>
    /// Creates the test root.
    /// </summary>
    /// <returns>The self signed root, with its key.</returns>
    private static X509Certificate2 CreateRoot()
    {
        using var key = RSA.Create(RsaBits);
        var request = new CertificateRequest("CN=Test Root CA", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddYears(-5), DateTimeOffset.UtcNow.AddYears(20));
    }

    /// <summary>
    /// Creates the test intermediate, signed by the root.
    /// </summary>
    /// <returns>The intermediate, with its key.</returns>
    private static X509Certificate2 CreateIntermediate()
    {
        var key = RSA.Create(RsaBits);
        var request = new CertificateRequest("CN=Test Issuing CA", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var issued = request.Create(
            Root.Value,
            DateTimeOffset.UtcNow.AddYears(-4),
            DateTimeOffset.UtcNow.AddYears(15),
            [0x01, 0x02, 0x03]);
        return issued.CopyWithPrivateKey(key);
    }
}
