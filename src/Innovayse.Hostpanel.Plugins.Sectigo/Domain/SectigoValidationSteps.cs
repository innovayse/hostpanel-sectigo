using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// Builds the validation steps the client sees: one per name of the order, with what to publish for HTTP or CNAME
/// validation and whether Sectigo saw it. The status of a name comes from GetMDCDomainDetails for a multi-domain order and
/// from the <c>dcvStatus</c> of CollectSSL for a single name order; an issued certificate has every step passed and a
/// rejected or cancelled order every open step failed. An order the plugin has no record of gets one step for the
/// whole order. The approver address of e-mail validation is not kept, so it is not shown.
/// </summary>
public static class SectigoValidationSteps
{
    /// <summary>
    /// The <c>dcvStatus</c> of CollectSSL for a validation that is complete.
    /// </summary>
    private const int DcvCompleted = 1;

    /// <summary>
    /// The <c>dcvStatus</c> of CollectSSL for a validation that is not required.
    /// </summary>
    private const int DcvNotRequired = -1;

    /// <summary>
    /// Tells whether the <c>dcvStatus</c> of CollectSSL says the validation of the order is over.
    /// </summary>
    /// <param name="dcvStatus">The <c>dcvStatus</c>, or <see langword="null"/> when Sectigo did not send it.</param>
    /// <returns><see langword="true"/> for a validation that is complete or not required.</returns>
    public static bool IsComplete(int? dcvStatus)
    {
        return dcvStatus is DcvCompleted or DcvNotRequired;
    }

    /// <summary>
    /// Builds the steps.
    /// </summary>
    /// <param name="plan">The plugin's record of the validation, or <see langword="null"/> when it has none.</param>
    /// <param name="status">The status of the order.</param>
    /// <param name="dcvStatus">The <c>dcvStatus</c> of CollectSSL, or <see langword="null"/>.</param>
    /// <param name="names">The per name validation of a multi-domain order; empty for a single name order.</param>
    /// <returns>The steps.</returns>
    public static IReadOnlyList<CertificateValidationStep> Build(
        SectigoDcvPlan? plan,
        CertificateStatus status,
        int? dcvStatus,
        IReadOnlyList<SectigoDomainDcv> names)
    {
        if (plan is null)
        {
            return [new CertificateValidationStep(null, null, StepStatus(status, dcvStatus, null))];
        }

        return plan.Domains
            .Select(domain => Step(plan, domain, StepStatus(status, dcvStatus, names.FirstOrDefault(name => name.Domain == domain))))
            .ToList();
    }

    /// <summary>
    /// Builds the step of one name.
    /// </summary>
    /// <param name="plan">The validation of the order.</param>
    /// <param name="domain">The name.</param>
    /// <param name="stepStatus">The status of the step.</param>
    /// <returns>The step, with what to publish for a token method.</returns>
    private static CertificateValidationStep Step(SectigoDcvPlan plan, string domain, CertificateValidationStepStatus stepStatus)
    {
        var authorization = SectigoDomainNames.AuthorizationDomain(domain);
        var step = new CertificateValidationStep(domain, plan.Method, stepStatus);
        return plan.Method switch
        {
            CertificateDcvMethod.Http => step with
            {
                HttpUrl = plan.Token.HttpUrl(authorization),
                HttpContent = plan.Token.HttpContent(),
            },
            CertificateDcvMethod.Cname => step with
            {
                CnameHost = plan.Token.CnameHost(authorization),
                CnameTarget = plan.Token.CnameTarget(),
            },
            _ => step,
        };
    }

    /// <summary>
    /// Decides the status of a step.
    /// </summary>
    /// <param name="status">The status of the order.</param>
    /// <param name="dcvStatus">The <c>dcvStatus</c> of the whole order, or <see langword="null"/>.</param>
    /// <param name="name">The validation of this name when Sectigo listed it, or <see langword="null"/>.</param>
    /// <returns>The status of the step.</returns>
    private static CertificateValidationStepStatus StepStatus(CertificateStatus status, int? dcvStatus, SectigoDomainDcv? name)
    {
        if (SectigoStatuses.WasIssued(status))
        {
            return CertificateValidationStepStatus.Passed;
        }

        var passed = name is not null ? name.IsValidated : IsComplete(dcvStatus);
        if (passed)
        {
            return CertificateValidationStepStatus.Passed;
        }

        return SectigoStatuses.EndedWithoutCertificate(status)
            ? CertificateValidationStepStatus.Failed
            : CertificateValidationStepStatus.Pending;
    }
}
