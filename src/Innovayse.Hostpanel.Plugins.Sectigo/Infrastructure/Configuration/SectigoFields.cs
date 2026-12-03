namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Configuration;

/// <summary>
/// The names of the form fields the plugin sends and of the answer fields it reads, exactly as Sectigo documents them.
/// The flag values are here too, so no literal is written twice.
/// </summary>
internal static class SectigoFields
{
    /// <summary>The account's login name.</summary>
    public const string LoginName = "loginName";

    /// <summary>The account's password.</summary>
    public const string LoginPassword = "loginPassword";

    /// <summary>The format of the answer; <see cref="UrlEncoded"/> asks for name and value pairs.</summary>
    public const string ResponseFormat = "responseFormat";

    /// <summary>The <c>responseFormat</c> of a URL encoded answer.</summary>
    public const string UrlEncoded = "1";

    /// <summary>The value of a flag that is on.</summary>
    public const string Yes = "Y";

    /// <summary>The value of a flag that is off.</summary>
    public const string No = "N";

    /// <summary>The product code of an order.</summary>
    public const string Product = "product";

    /// <summary>The validity in days.</summary>
    public const string Days = "days";

    /// <summary>The CSR.</summary>
    public const string Csr = "csr";

    /// <summary>The server software code; <see cref="OtherServerSoftware"/> when unknown.</summary>
    public const string ServerSoftware = "serverSoftware";

    /// <summary>The <c>serverSoftware</c> code of other software; it does not change the certificate.</summary>
    public const string OtherServerSoftware = "-1";

    /// <summary>Whether the reseller validated the customer's documents itself.</summary>
    public const string IsCustomerValidated = "isCustomerValidated";

    /// <summary>The name of a single name certificate.</summary>
    public const string CommonName = "commonName";

    /// <summary>The names of a multi-domain certificate, comma separated.</summary>
    public const string DomainNames = "domainNames";

    /// <summary>The common name of a multi-domain certificate.</summary>
    public const string PrimaryDomainName = "primaryDomainName";

    /// <summary>The validation method of a single name certificate.</summary>
    public const string DcvMethod = "dcvMethod";

    /// <summary>The approver address of e-mail validation for a single name certificate.</summary>
    public const string DcvEmailAddress = "dcvEmailAddress";

    /// <summary>The validation of each name of a multi-domain certificate, or one <c>ALL…</c> token.</summary>
    public const string DcvEmailAddresses = "dcvEmailAddresses";

    /// <summary>The unique value of the request token.</summary>
    public const string UniqueValue = "uniqueValue";

    /// <summary>The reseller's own order reference.</summary>
    public const string ForeignOrderNumber = "foreignOrderNumber";

    /// <summary>Whether Sectigo refuses a foreign order number the account used before.</summary>
    public const string CheckFonIsUnique = "checkFONIsUnique";

    /// <summary>Whether the order is a test order.</summary>
    public const string Test = "test";

    /// <summary>The organization name of an OV or EV order.</summary>
    public const string OrganizationName = "organizationName";

    /// <summary>The street address of an OV or EV order.</summary>
    public const string StreetAddress1 = "streetAddress1";

    /// <summary>The city of an OV or EV order.</summary>
    public const string LocalityName = "localityName";

    /// <summary>The region of an OV or EV order.</summary>
    public const string StateOrProvinceName = "stateOrProvinceName";

    /// <summary>The postal code of an OV or EV order.</summary>
    public const string PostalCode = "postalCode";

    /// <summary>The ISO 3166 country code of an OV or EV order.</summary>
    public const string CountryName = "countryName";

    /// <summary>The applicant representative's address.</summary>
    public const string AppRepEmailAddress = "appRepEmailAddress";

    /// <summary>The applicant representative's forename.</summary>
    public const string AppRepForename = "appRepForename";

    /// <summary>The applicant representative's surname.</summary>
    public const string AppRepSurname = "appRepSurname";

    /// <summary>The applicant representative's telephone number.</summary>
    public const string AppRepTelephone = "appRepTelephone";

    /// <summary>The order number.</summary>
    public const string OrderNumber = "orderNumber";

    /// <summary>What CollectSSL answers.</summary>
    public const string QueryType = "queryType";

    /// <summary>The <c>queryType</c> of a status only.</summary>
    public const string StatusOnly = "0";

    /// <summary>The <c>queryType</c> of the status, the certificate and the CA certificates.</summary>
    public const string StatusAndCertificates = "1";

    /// <summary>How CollectSSL encodes the certificates.</summary>
    public const string ResponseType = "responseType";

    /// <summary>The <c>responseType</c> of each certificate encoded on its own.</summary>
    public const string IndividuallyEncoded = "3";

    /// <summary>How CollectSSL encodes the content.</summary>
    public const string ResponseEncoding = "responseEncoding";

    /// <summary>The <c>responseEncoding</c> of base64.</summary>
    public const string Base64 = "0";

    /// <summary>Whether CollectSSL answers the validity.</summary>
    public const string ShowValidityPeriod = "showValidityPeriod";

    /// <summary>Whether an answer carries the status details.</summary>
    public const string ShowStatusDetails = "showStatusDetails";

    /// <summary>Whether WebHostReport answers statuses only.</summary>
    public const string ShowStatusesOnly = "showStatusesOnly";

    /// <summary>The first result of a WebHostReport.</summary>
    public const string FirstResultNo = "firstResultNo";

    /// <summary>The last result of a WebHostReport.</summary>
    public const string LastResultNo = "lastResultNo";

    /// <summary>The comment of a revocation for the reseller's records.</summary>
    public const string RevocationReason = "revocationReason";

    /// <summary>The reason code of a revocation.</summary>
    public const string CodeReason = "codeReason";

    /// <summary>The <c>codeReason</c> of cessation of operation, the reason of a terminated service.</summary>
    public const string CessationOfOperation = "5";

    /// <summary>The reason code of a refund.</summary>
    public const string RefundReasonCode = "refundReasonCode";

    /// <summary>The <c>refundReasonCode</c> of other.</summary>
    public const string RefundOther = "11";

    /// <summary>The status code of an answer.</summary>
    public const string ErrorCode = "errorCode";

    /// <summary>The certificate in a CollectSSL answer.</summary>
    public const string Certificate = "certificate";

    /// <summary>A CA certificate in a CollectSSL answer; repeated once per certificate.</summary>
    public const string CaCertificate = "caCertificate";

    /// <summary>The end of the validity in a CollectSSL answer, as UNIX seconds.</summary>
    public const string NotAfter = "notAfter";

    /// <summary>The validation status in a CollectSSL answer.</summary>
    public const string DcvStatus = "dcvStatus";

    /// <summary>The number of results of a WebHostReport.</summary>
    public const string NoOfResults = "noOfResults";

    /// <summary>The suffix of the order number of one WebHostReport result.</summary>
    public const string OrderNumberSuffix = "_orderNumber";

    /// <summary>The suffix of the foreign order number of one WebHostReport result.</summary>
    public const string ForeignOrderNumberSuffix = "_foreignOrderNumber";

    /// <summary>The suffix of the name of one GetMDCDomainDetails entry.</summary>
    public const string DomainNameSuffix = "_domainName";

    /// <summary>The suffix of the method of one GetMDCDomainDetails entry.</summary>
    public const string DcvMethodSuffix = "_dcvMethod";

    /// <summary>The suffix of the status of one GetMDCDomainDetails entry.</summary>
    public const string DcvStatusSuffix = "_dcvStatus";
}
