using System.Security.Cryptography;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;
using Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Domain;

/// <summary>
/// The CSR check and the validation token built from it.
/// </summary>
public sealed class SectigoCsrTests
{
    /// <summary>
    /// A valid PEM request is accepted and printed masked.
    /// </summary>
    [Fact]
    public void TryParse_ValidRequest_IsAcceptedAndPrintedMasked()
    {
        var pem = TestCertificates.Csr("shop.example.test");

        var csr = SectigoCsr.TryParse(pem);

        Assert.NotNull(csr);
        Assert.StartsWith("-----BEGIN CERTIFICATE REQUEST-----", csr.Pem, StringComparison.Ordinal);
        Assert.DoesNotContain(pem.Split('\n')[1], csr.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A private key, a second block, a damaged request, a certificate and empty text are refused.
    /// </summary>
    [Fact]
    public void TryParse_AnythingButOneValidRequest_IsRefused()
    {
        var pem = TestCertificates.Csr("shop.example.test");
        var damaged = pem.Replace(pem.Split('\n')[2], new string('A', pem.Split('\n')[2].Length), StringComparison.Ordinal);
        var certificate = "-----BEGIN CERTIFICATE-----\n" + Convert.ToBase64String(TestCertificates.RootDer) + "\n-----END CERTIFICATE-----";

        Assert.Null(SectigoCsr.TryParse(TestCertificates.PrivateKeyPem));
        Assert.Null(SectigoCsr.TryParse(pem + "\n" + TestCertificates.PrivateKeyPem));
        Assert.Null(SectigoCsr.TryParse(pem + "\n" + pem));
        Assert.Null(SectigoCsr.TryParse(damaged));
        Assert.Null(SectigoCsr.TryParse(certificate));
        Assert.Null(SectigoCsr.TryParse(" "));
        Assert.Null(SectigoCsr.TryParse(null));
    }

    /// <summary>
    /// The token hashes the DER CSR: the MD5 upper case for the file name, the SHA-256 lower case for the content, and
    /// the CNAME target splits the SHA-256 in two labels before the unique value and sectigo.com.
    /// </summary>
    [Fact]
    public void Token_HashesTheDerRequest()
    {
        var pem = TestCertificates.Csr("shop.example.test");
        var der = TestCertificates.CsrDer(pem);
        var md5 = Convert.ToHexString(MD5.HashData(der));
        var sha = Convert.ToHexString(SHA256.HashData(der)).ToLowerInvariant();

        var token = SectigoCsr.TryParse(pem)?.Token("u1") ?? throw new InvalidOperationException("The CSR was refused.");

        Assert.Equal(md5, token.Md5);
        Assert.Equal(sha, token.Sha256);
        Assert.Equal("http://example.test/.well-known/pki-validation/" + md5 + ".txt", token.HttpUrl("example.test"));
        Assert.Equal(sha + "\nsectigo.com\nu1", token.HttpContent());
        Assert.Equal("_" + md5.ToLowerInvariant() + ".example.test", token.CnameHost("example.test"));
        Assert.Equal(sha[..32] + "." + sha[32..] + ".u1.sectigo.com", token.CnameTarget());
    }
}
