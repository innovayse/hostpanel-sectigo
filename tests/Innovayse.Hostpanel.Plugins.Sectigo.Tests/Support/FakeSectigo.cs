using System.Globalization;
using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

/// <summary>
/// A fake of the Sectigo reseller API: an <see cref="HttpMessageHandler"/> that keeps a few orders and answers each
/// documented call in the shape the documentation at docs.sectigo.com/sps gives for it (URL encoded name and value pairs
/// with <c>errorCode</c> first, the plain text lines of AutoRefund, the JSON of getAvailableProducts). It records every
/// request, so a test can prove what was sent and what was not. Every value in it is synthetic.
/// </summary>
internal sealed class FakeSectigo : HttpMessageHandler
{
    /// <summary>
    /// The login name the fake accepts.
    /// </summary>
    public const string LoginName = "reseller-login";

    /// <summary>
    /// The password the fake accepts; synthetic.
    /// </summary>
    public const string Password = "Sample-pass-4471";

    /// <summary>
    /// The first order number the fake hands out.
    /// </summary>
    public const long FirstOrderNumber = 1234567801;

    /// <summary>
    /// The price list in the shape of the documented getAvailableProducts sample: two TLS products, a multi-domain one and
    /// a product that is not a TLS certificate.
    /// </summary>
    public const string PriceListJson = """
        {
          "pricingBandName": "Pricing Band 1",
          "pricingBandCurrency": "USD",
          "products": [
            {
              "defaultProductName": "PositiveSSL",
              "poweredProductName": null,
              "productID": 287,
              "productType": "DV",
              "freeSiteLockAvailable": "yes",
              "productDetails": [
                { "productTermDays": 365, "productTermText": "1 Year", "minSeats": 1, "maxSeats": 1, "price": 7.50 },
                { "productTermDays": 730, "productTermText": "2 Years", "minSeats": 1, "maxSeats": 1, "price": 14.00 }
              ]
            },
            {
              "defaultProductName": "PositiveSSL Wildcard",
              "poweredProductName": null,
              "productID": 289,
              "productType": "DV",
              "freeSiteLockAvailable": "no",
              "productDetails": [
                { "productTermDays": 365, "productTermText": "1 Year", "minSeats": 1, "maxSeats": 1, "price": 55.00 }
              ]
            },
            {
              "defaultProductName": "InstantSSL Pro Multi-Domain",
              "poweredProductName": "Business Multi-Domain",
              "productID": 335,
              "productType": "OV",
              "freeSiteLockAvailable": "no",
              "productDetails": [
                { "productTermDays": 365, "productTermText": "1 Year", "minSeats": 3, "maxSeats": 100, "price": 90.00 }
              ]
            },
            {
              "defaultProductName": "Code Signing",
              "poweredProductName": null,
              "productID": 8,
              "productType": "CS",
              "freeSiteLockAvailable": "no",
              "productDetails": [
                { "productTermDays": 365, "productTermText": "1 Year", "minSeats": 1, "maxSeats": 1, "price": 80.00 }
              ]
            }
          ]
        }
        """;

    /// <summary>
    /// The documented problem answer of getAvailableProducts for a refused login.
    /// </summary>
    private const string UnauthorizedJson = """{ "title": "unauthorized", "status": 401, "detail": "Incorrect login details, account is locked, password has expired or your source IP is blocked!" }""";

    /// <summary>
    /// The documented answer of a refused login.
    /// </summary>
    private const string LoginRefused = "errorCode=-16&errorMessage=Incorrect+login+details%2C+account+is+locked%2C+password+has+expired+or+your+source+IP+is+blocked.";

    /// <summary>
    /// The documented answer for an order number the account does not hold.
    /// </summary>
    private const string InvalidOrderNumber = "errorCode=-4&errorMessage=The+value+of+the+%27orderNumber%27+argument+is+invalid%21";

    /// <summary>
    /// The orders by number.
    /// </summary>
    private readonly Dictionary<long, FakeOrder> _orders = [];

    /// <summary>
    /// The next order number.
    /// </summary>
    private long _nextNumber = FirstOrderNumber;

    /// <summary>
    /// Gets every request, in order.
    /// </summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>
    /// Gets the orders.
    /// </summary>
    public IReadOnlyCollection<FakeOrder> Orders => _orders.Values;

    /// <summary>
    /// Gets or sets whether the service cannot be reached: every request fails as a transport fault.
    /// </summary>
    public bool Unreachable { get; set; }

    /// <summary>
    /// Gets or sets whether the next AutoApplyOrder places the order and then loses the answer.
    /// </summary>
    public bool LoseNextOrderAnswer { get; set; }

    /// <summary>
    /// Gets or sets whether a new order waits for payment (status code 1, CollectSSL -22).
    /// </summary>
    public bool OrdersAwaitPayment { get; set; }

    /// <summary>
    /// Gets or sets an error code AutoApplyOrder answers instead of placing the order, or <see langword="null"/>.
    /// </summary>
    public int? PlaceOrderCode { get; set; }

    /// <summary>
    /// Gets or sets an error code AutoReplaceSSL answers instead of replacing, or <see langword="null"/>.
    /// </summary>
    public int? ReplaceCode { get; set; }

    /// <summary>
    /// Gets or sets the code AutoRefund answers.
    /// </summary>
    public int RefundCode { get; set; }

    /// <summary>
    /// Gets or sets how many of the next WebHostReport searches by foreign order number answer no result, as a report
    /// that has not caught up with a new order yet would.
    /// </summary>
    public int HiddenReports { get; set; }

    /// <summary>
    /// Counts the requests to a path.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The count.</returns>
    public int CountOf(string path)
    {
        return Requests.Count(request => request.Path == path);
    }

    /// <summary>
    /// Reads an order.
    /// </summary>
    /// <param name="number">The order number.</param>
    /// <returns>The order.</returns>
    public FakeOrder Order(long number)
    {
        return _orders[number];
    }

    /// <summary>
    /// Adds an order placed outside the plugin.
    /// </summary>
    /// <param name="foreignOrderNumber">The reseller reference, or <see langword="null"/>.</param>
    /// <param name="domains">The names.</param>
    /// <returns>The order.</returns>
    public FakeOrder Seed(string? foreignOrderNumber, params string[] domains)
    {
        var order = new FakeOrder(_nextNumber++, foreignOrderNumber, domains);
        _orders[order.Number] = order;
        return order;
    }

    /// <summary>
    /// Issues the certificate of an order.
    /// </summary>
    /// <param name="number">The order number.</param>
    /// <param name="notBefore">The start of the validity.</param>
    /// <param name="notAfter">The end of the validity.</param>
    public void Issue(long number, DateTimeOffset notBefore, DateTimeOffset notAfter)
    {
        var order = _orders[number];
        order.Leaf = TestCertificates.Leaf(order.Domains[0], notBefore, notAfter);
        order.NotAfter = notAfter.ToUnixTimeSeconds();
        order.CollectCode = 2;
        order.DcvStatus = 1;
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var fields = ParseForm(body);
        var path = request.RequestUri?.AbsolutePath ?? string.Empty;
        Requests.Add(new RecordedRequest(request.Method.Method, Uri.UnescapeDataString(path), request.RequestUri?.Query ?? string.Empty, body, fields));
        if (Unreachable)
        {
            throw new HttpRequestException("Connection refused (secure.trust-provider.com:443)");
        }

        var loggedIn = Get(fields, "loginName") == LoginName && Get(fields, "loginPassword") == Password;
        var answer = Answer(Uri.UnescapeDataString(path), fields, loggedIn);

        // A real handler ties the answer to its request; the plugin checks the address the answer came from.
        answer.RequestMessage ??= request;
        return answer;
    }

    /// <summary>
    /// Answers one call.
    /// </summary>
    /// <param name="path">The unescaped path.</param>
    /// <param name="fields">The form fields.</param>
    /// <param name="loggedIn">Whether the login matched.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Answer(string path, Dictionary<string, string> fields, bool loggedIn)
    {
        return path switch
        {
            "/products/!getAvailableProducts" => loggedIn ? Json(HttpStatusCode.OK, PriceListJson) : Json(HttpStatusCode.Unauthorized, UnauthorizedJson),
            "/products/!AutoApplyOrder" => loggedIn ? PlaceOrder(fields) : Form(LoginRefused),
            "/products/download/CollectSSL" => loggedIn ? Collect(fields) : Form(LoginRefused),
            "/products/!WebHostReport" => loggedIn ? Report(fields) : Form(LoginRefused),
            "/products/!GetMDCDomainDetails" => loggedIn ? DomainDetails(fields) : Form(LoginRefused),
            "/products/!AutoReplaceSSL" => loggedIn ? Replace(fields) : Form(LoginRefused),
            "/products/!AutoRevokeSSL" => loggedIn ? Revoke(fields) : Form(LoginRefused),
            "/products/!AutoRefund" => loggedIn ? Refund(fields) : Lines("-16", "Permission denied!"),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
    }

    /// <summary>
    /// Parses a URL encoded form body.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <returns>The last value of each field.</returns>
    private static Dictionary<string, string> ParseForm(string body)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            var name = WebUtility.UrlDecode(separator < 0 ? pair : pair[..separator]);
            fields[name] = separator < 0 ? string.Empty : WebUtility.UrlDecode(pair[(separator + 1)..]);
        }

        return fields;
    }

    /// <summary>
    /// Reads a field.
    /// </summary>
    /// <param name="fields">The fields.</param>
    /// <param name="name">The name.</param>
    /// <returns>The value, or <see langword="null"/>.</returns>
    private static string? Get(Dictionary<string, string> fields, string name)
    {
        return fields.TryGetValue(name, out var value) ? value : null;
    }

    /// <summary>
    /// Builds a URL encoded answer from name and value pairs.
    /// </summary>
    /// <param name="pairs">The pairs.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage FormOf(params (string Name, string Value)[] pairs)
    {
        return Form(string.Join("&", pairs.Select(pair => WebUtility.UrlEncode(pair.Name) + "=" + WebUtility.UrlEncode(pair.Value))));
    }

    /// <summary>
    /// Builds a URL encoded answer from its text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The answer, HTTP 200.</returns>
    private static HttpResponseMessage Form(string text)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(text, Encoding.UTF8, "application/x-www-form-urlencoded"),
        };
    }

    /// <summary>
    /// Builds a plain text answer, one value per line.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <returns>The answer, HTTP 200.</returns>
    private static HttpResponseMessage Lines(params string[] lines)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(string.Join("\n", lines) + "\n", Encoding.UTF8, "text/plain"),
        };
    }

    /// <summary>
    /// Builds a JSON answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="json">The JSON.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Json(HttpStatusCode status, string json)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, status == HttpStatusCode.OK ? "application/json" : "application/problem+json"),
        };
    }

    /// <summary>
    /// Writes a number in invariant digits.
    /// </summary>
    /// <param name="number">The number.</param>
    /// <returns>The text.</returns>
    private static string Text(long number)
    {
        return number.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Finds the order a request names.
    /// </summary>
    /// <param name="fields">The fields.</param>
    /// <returns>The order, or <see langword="null"/> when the number is missing or unknown.</returns>
    private FakeOrder? Find(Dictionary<string, string> fields)
    {
        return long.TryParse(Get(fields, "orderNumber"), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && _orders.TryGetValue(number, out var order)
                ? order
                : null;
    }

    /// <summary>
    /// Answers AutoApplyOrder.
    /// </summary>
    /// <param name="fields">The fields.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage PlaceOrder(Dictionary<string, string> fields)
    {
        if (PlaceOrderCode is { } code)
        {
            return FormOf(("errorCode", Text(code)), ("errorMessage", "Refused by the fake"));
        }

        var foreign = Get(fields, "foreignOrderNumber");
        if (foreign is not null && Get(fields, "checkFONIsUnique") == "Y" && _orders.Values.Any(order => order.ForeignOrderNumber == foreign))
        {
            return FormOf(("errorCode", "-4"), ("errorMessage", "The value of the 'foreignOrderNumber' argument is invalid!"));
        }

        var domains = Get(fields, "domainNames") is { } list
            ? list.Split(',').ToList()
            : [Get(fields, "commonName") ?? string.Empty];
        var order = Seed(foreign, [.. domains]);
        order.CollectCode = OrdersAwaitPayment ? -22 : 0;
        if (LoseNextOrderAnswer)
        {
            LoseNextOrderAnswer = false;
            throw new HttpRequestException("The connection was reset.");
        }

        return FormOf(
            ("errorCode", OrdersAwaitPayment ? "1" : "0"),
            ("orderNumber", Text(order.Number)),
            ("totalCost", "7.50"),
            ("expectedDeliveryTime", "1"));
    }

    /// <summary>
    /// Answers CollectSSL.
    /// </summary>
    /// <param name="fields">The fields.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Collect(Dictionary<string, string> fields)
    {
        if (Find(fields) is not { } order)
        {
            return Form(InvalidOrderNumber);
        }

        switch (order.CollectCode)
        {
            case -20:
                return FormOf(("errorCode", "-20"), ("errorMessage", "The certificate request has been rejected!"));
            case -21:
                return FormOf(("errorCode", "-21"), ("errorMessage", "The certificate has been revoked!"));
            case -22:
                return FormOf(("errorCode", "-22"), ("errorMessage", "Still awaiting payment!"));
        }

        var pairs = new List<(string Name, string Value)>
        {
            ("errorCode", Text(order.CollectCode)),
            ("certificateStatus", order.CollectCode == 2 ? "Issued" : "Awaiting Validation (Full)"),
            ("csrStatus", "1"),
            ("dcvStatus", Text(order.DcvStatus)),
        };
        if (order.NotAfter is { } notAfter)
        {
            pairs.Add(("notAfter", Text(notAfter)));
        }

        if (order.CollectCode == 2 && Get(fields, "queryType") == "1" && order.Leaf is { } leaf)
        {
            pairs.Add(("certificate", Convert.ToBase64String(leaf)));

            // The documented newline example lists the root first; the plugin must order the chain itself.
            pairs.Add(("caCertificate", Convert.ToBase64String(TestCertificates.RootDer)));
            pairs.Add(("caCertificate", Convert.ToBase64String(TestCertificates.IntermediateDer)));
        }

        return FormOf([.. pairs]);
    }

    /// <summary>
    /// Answers WebHostReport.
    /// </summary>
    /// <param name="fields">The fields.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Report(Dictionary<string, string> fields)
    {
        IEnumerable<FakeOrder> found = _orders.Values.OrderByDescending(order => order.Number);
        if (Get(fields, "foreignOrderNumber") is { } foreign)
        {
            found = found.Where(order => order.ForeignOrderNumber == foreign);
            if (HiddenReports > 0)
            {
                HiddenReports--;
                found = [];
            }
        }

        if (Get(fields, "orderNumber") is { } number)
        {
            found = found.Where(order => Text(order.Number) == number);
        }

        var list = found.ToList();
        var pairs = new List<(string Name, string Value)> { ("errorCode", "0"), ("noOfResults", Text(list.Count)) };
        for (var index = 0; index < list.Count; index++)
        {
            var prefix = Text(index + 1);
            pairs.Add((prefix + "_orderNumber", Text(list[index].Number)));
            pairs.Add((prefix + "_orderStatus", "Processed"));
            if (list[index].ForeignOrderNumber is { } reference)
            {
                pairs.Add((prefix + "_foreignOrderNumber", reference));
            }
        }

        return FormOf([.. pairs]);
    }

    /// <summary>
    /// Answers GetMDCDomainDetails.
    /// </summary>
    /// <param name="fields">The fields.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage DomainDetails(Dictionary<string, string> fields)
    {
        if (Find(fields) is not { } order)
        {
            return Form(InvalidOrderNumber);
        }

        var pairs = new List<(string Name, string Value)> { ("errorCode", "0") };
        for (var index = 0; index < order.Domains.Count; index++)
        {
            var prefix = Text(index + 1);
            var domain = order.Domains[index];
            pairs.Add((prefix + "_domainName", domain));
            pairs.Add((prefix + "_dcvMethod", "CNAME_CSR_HASH"));
            pairs.Add((prefix + "_dcvStatus", order.ValidatedDomains.Contains(domain) ? "Validated" : "In progress"));
        }

        return FormOf([.. pairs]);
    }

    /// <summary>
    /// Answers AutoReplaceSSL.
    /// </summary>
    /// <param name="fields">The fields.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Replace(Dictionary<string, string> fields)
    {
        if (Find(fields) is not { } order)
        {
            return Form(InvalidOrderNumber);
        }

        if (ReplaceCode is { } code)
        {
            return FormOf(("errorCode", Text(code)), ("errorMessage", "Refused by the fake"));
        }

        if (order.CollectCode != 2)
        {
            return FormOf(("errorCode", "-26"), ("errorMessage", "The certificate is currently being issued!"));
        }

        // The current certificate stays issued while the new CSR is validated, as at Sectigo.
        order.Replacements++;
        order.DcvStatus = 0;
        return FormOf(("errorCode", "0"), ("expectedDeliveryTime", "1"));
    }

    /// <summary>
    /// Answers AutoRevokeSSL: an issued certificate is revoked, an order that is not issued is rejected.
    /// </summary>
    /// <param name="fields">The fields.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Revoke(Dictionary<string, string> fields)
    {
        if (Find(fields) is not { } order)
        {
            return Form(InvalidOrderNumber);
        }

        switch (order.CollectCode)
        {
            case 2:
                order.CollectCode = -21;
                return FormOf(("errorCode", "0"));
            case -20:
                return FormOf(("errorCode", "-20"), ("errorMessage", "The certificate request has been rejected!"));
            case -21:
                return FormOf(("errorCode", "-21"), ("errorMessage", "The certificate has been revoked!"));
            default:
                order.CollectCode = -20;
                return FormOf(("errorCode", "0"));
        }
    }

    /// <summary>
    /// Answers AutoRefund in its plain text format.
    /// </summary>
    /// <param name="fields">The fields.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Refund(Dictionary<string, string> fields)
    {
        if (Find(fields) is not { } order)
        {
            return Lines("-4", "The value of the 'orderNumber' argument is invalid!");
        }

        if (RefundCode != 0)
        {
            return Lines(Text(RefundCode), "The refund period has passed.");
        }

        order.Refunded = true;
        return Lines("0");
    }
}
