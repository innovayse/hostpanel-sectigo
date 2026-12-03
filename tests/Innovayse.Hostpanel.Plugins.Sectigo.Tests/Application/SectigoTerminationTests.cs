using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Application;

/// <summary>
/// Cancelling an order and revoking a certificate when a service ends.
/// </summary>
public sealed class SectigoTerminationTests
{
    /// <summary>
    /// The path of AutoRevokeSSL.
    /// </summary>
    private const string RevokePath = "/products/!AutoRevokeSSL";

    /// <summary>
    /// The path of AutoRefund.
    /// </summary>
    private const string RefundPath = "/products/!AutoRefund";

    /// <summary>
    /// Cancelling an order being validated rejects it at Sectigo, asks for the refund, and the order then reads as
    /// cancelled.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task CancelAsync_Validating_RejectsRefundsAndReadsCancelled()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-400");

        var result = await harness.Provider.CancelAsync(ProviderHarness.Action(reference), CancellationToken.None);
        var state = await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var revoke = Assert.Single(harness.Sectigo.Requests, request => request.Path == RevokePath);
        Assert.Equal("5", revoke.Field("codeReason"));
        Assert.Equal("Service terminated", revoke.Field("revocationReason"));
        Assert.Equal("11", Assert.Single(harness.Sectigo.Requests, request => request.Path == RefundPath).Field("refundReasonCode"));
        Assert.True(harness.Sectigo.Order(long.Parse(reference, System.Globalization.CultureInfo.InvariantCulture)).Refunded);
        Assert.Equal(CertificateStatus.Cancelled, state.Value?.Status);
    }

    /// <summary>
    /// A refund Sectigo refuses is logged with its code and the cancel stands.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task CancelAsync_RefundRefused_CancelStandsAndTheCodeIsLogged()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-401");
        harness.Sectigo.RefundCode = -18;

        var result = await harness.Provider.CancelAsync(ProviderHarness.Action(reference), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Contains(harness.Log.Lines, line => line.Contains("-18", StringComparison.Ordinal));
        Assert.DoesNotContain(harness.Log.Lines, line => line.Contains("refund period", StringComparison.Ordinal));
    }

    /// <summary>
    /// An issued certificate is not cancelled: the call is refused and nothing is sent, so it is never revoked by a cancel.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task CancelAsync_Issued_IsRefusedAndNothingIsSent()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-402");
        harness.Issue(reference);

        var result = await harness.Provider.CancelAsync(ProviderHarness.Action(reference), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(0, harness.Sectigo.CountOf(RevokePath));
    }

    /// <summary>
    /// Revoking an issued certificate sends AutoRevokeSSL and the order then reads as revoked.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task RevokeAsync_Issued_RevokesTheCertificate()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-403");
        harness.Issue(reference);

        var result = await harness.Provider.RevokeAsync(ProviderHarness.Action(reference), CancellationToken.None);
        var state = await harness.Provider.GetStatusAsync(ProviderHarness.Account(reference), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(CertificateStatus.Revoked, state.Value?.Status);
        Assert.Equal(0, harness.Sectigo.CountOf(RefundPath));
    }

    /// <summary>
    /// A revoke of an order that is not issued is refused with NotIssuedYet and nothing is sent, because the same call
    /// would reject the order.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task RevokeAsync_NotIssued_IsRefusedAndNothingIsSent()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-404");

        var result = await harness.Provider.RevokeAsync(ProviderHarness.Action(reference), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.NotIssuedYet, result.Reason);
        Assert.Equal(0, harness.Sectigo.CountOf(RevokePath));
    }

    /// <summary>
    /// A revoke of a certificate whose validity ended is refused with Other and nothing is sent: an expired certificate is
    /// no longer trusted, so there is nothing to revoke.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task RevokeAsync_Expired_IsRefusedAndNothingIsSent()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-406");
        harness.Issue(reference);
        harness.Clock.Advance(TimeSpan.FromDays(400));

        var result = await harness.Provider.RevokeAsync(ProviderHarness.Action(reference), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(0, harness.Sectigo.CountOf(RevokePath));
    }

    /// <summary>
    /// A host reason with control characters is sent without them, so the comment cannot break the form.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task RevokeAsync_ReasonWithControlCharacters_IsCleaned()
    {
        var harness = new ProviderHarness();
        var reference = await harness.PlaceAsync("svc-405");
        harness.Issue(reference);
        var action = ProviderHarness.Action(reference) with { Reason = "Ended\r\nby operator" };

        await harness.Provider.RevokeAsync(action, CancellationToken.None);

        Assert.Equal("Endedby operator", harness.Sectigo.Requests.Single(request => request.Path == RevokePath).Field("revocationReason"));
    }
}
