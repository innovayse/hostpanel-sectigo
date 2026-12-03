using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure;
using Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Storage;
using Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Infrastructure;

/// <summary>
/// The endpoint, the reader of URL encoded answers and the order store.
/// </summary>
public sealed class SectigoInfrastructureTests
{
    /// <summary>
    /// The endpoint is built only for the API's host and port over SSL with both credentials, and prints no password.
    /// </summary>
    [Fact]
    public void Endpoint_TryCreate_AcceptsTheApiOnlyAndHidesThePassword()
    {
        var endpoint = SectigoEndpoint.TryCreate(ProviderHarness.Server());

        Assert.NotNull(endpoint);
        Assert.Equal("https://secure.trust-provider.com/products/!AutoApplyOrder", endpoint.Resolve("/products/!AutoApplyOrder").AbsoluteUri);
        Assert.DoesNotContain(FakeSectigo.Password, endpoint.ToString(), StringComparison.Ordinal);
        Assert.Null(SectigoEndpoint.TryCreate(ProviderHarness.Server(host: "collector.example.test")));
        Assert.Null(SectigoEndpoint.TryCreate(ProviderHarness.Server(useSsl: false)));
        Assert.Null(SectigoEndpoint.TryCreate(ProviderHarness.Server(password: "bad\npass")));
        Assert.Null(SectigoEndpoint.TryCreate(ProviderHarness.Server() with { Port = 8443 }));
        Assert.Null(SectigoEndpoint.TryCreate(ProviderHarness.Server() with { Username = null }));
    }

    /// <summary>
    /// A URL encoded answer is read with its repeated fields and its decoded values; the printed form shows no value.
    /// </summary>
    [Fact]
    public void FormReply_Parse_ReadsCodesListsAndValues()
    {
        var reply = SectigoFormReply.Parse("collect certificate", "errorCode=2&certificate=TUlJ%2Bab%2F&caCertificate=QQ%3D%3D&caCertificate=Qg%3D%3D&notAfter=1793232000");

        Assert.Equal(2, reply.Code);
        Assert.Equal("TUlJ+ab/", reply.Text("certificate"));
        Assert.Equal(["QQ==", "Qg=="], reply.Texts("caCertificate"));
        Assert.Equal(1793232000L, reply.Number("notAfter"));
        Assert.Null(reply.Number("missing"));
        Assert.DoesNotContain("TUlJ", reply.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer without an integer status code is thrown, and the exception does not repeat the answer.
    /// </summary>
    [Fact]
    public void FormReply_Parse_WithoutACode_Throws()
    {
        var failure = Assert.Throws<SectigoApiException>(() => SectigoFormReply.Parse("place order", "<html>proxy says secret-text</html>"));

        Assert.DoesNotContain("secret-text", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A record is stored under its order number, read back whole, removed, and an unreadable value reads as none.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task OrderStore_SavesReadsAndRemoves()
    {
        var store = new InMemoryPluginStore();
        var orders = new SectigoOrderStore(store);
        var plan = new SectigoDcvPlan(CertificateDcvMethod.Http, ["shop.example.test"], new SectigoDcvToken("AB", "cd", "u1"));

        await orders.SaveAsync(new SectigoOrderRecord(77, plan, true, false), CancellationToken.None);
        var read = await orders.FindAsync(77, CancellationToken.None);
        await store.SetAsync("order:78", "not json", CancellationToken.None);

        Assert.NotNull(read);
        Assert.True(read.Cancelled);
        Assert.Equal(CertificateDcvMethod.Http, read.Dcv?.Method);
        Assert.Equal(["shop.example.test"], read.Dcv?.Domains ?? []);
        Assert.Equal(plan.Token, read.Dcv?.Token);
        Assert.Null(await orders.FindAsync(78, CancellationToken.None));
        await orders.RemoveAsync(77, CancellationToken.None);
        Assert.Null(await orders.FindAsync(77, CancellationToken.None));
    }
}
