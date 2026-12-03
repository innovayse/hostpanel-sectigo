using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Sectigo.Application;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;
using Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests;

/// <summary>
/// The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.
/// </summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Loads the manifest as written in the repository.
    /// </summary>
    /// <returns>The manifest.</returns>
    /// <exception cref="InvalidOperationException">The text is not a manifest.</exception>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(RepositoryFiles.ReadManifestText(), Options)
            ?? throw new InvalidOperationException("plugin.json is empty.");
    }

    /// <summary>
    /// The manifest declares version 2, a provisioning plugin owned by Innovayse, and the id the provider names.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresAV2ProvisioningPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Provisioning, manifest.Type);
        Assert.Equal(SectigoProvisioningProvider.PluginId, manifest.Id);
        Assert.Equal("sectigo", manifest.Id);
        Assert.Equal("Innovayse", manifest.Author);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest declares the certificate and the revoke capabilities and a well formed server module.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheCertificateCapabilitiesAndAServerModule()
    {
        var manifest = Load();

        Assert.Equal(new[] { PluginCapabilities.Certificate, PluginCapabilities.CertificateRevoke }, manifest.Capabilities.ToArray());
        Assert.Equal(new[] { "sectigo" }, manifest.ServerModules.ToArray());
        Assert.Empty(PluginServerModules.Validate(manifest.ServerModules));
    }

    /// <summary>
    /// The plugin needs a host that ships SDK 3.19.0 and its certificate contract.
    /// </summary>
    [Fact]
    public void Manifest_AsksForAHostThatKnowsSdk319()
    {
        Assert.Equal("0.12.0", Load().MinHostVersion);
    }

    /// <summary>
    /// The entry point names the provider class, which implements the certificate contract and no panel contract.
    /// </summary>
    [Fact]
    public void Manifest_EntryPointIsTheCertificateProvider()
    {
        var type = typeof(SectigoProvisioningProvider).Assembly.GetType(Load().EntryPoint);

        Assert.Equal(typeof(SectigoProvisioningProvider), type);
        Assert.True(typeof(IProvisioningCertificatePlugin).IsAssignableFrom(type));
        Assert.False(typeof(IProvisioningPanelPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The provider has the one public constructor the host activates, and it takes the configuration and the transport.
    /// </summary>
    [Fact]
    public void Provider_HasOnePublicConstructorThatTakesTheConfigurationAndTheTransport()
    {
        var constructor = Assert.Single(typeof(SectigoProvisioningProvider).GetConstructors());

        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType.Name == "IConfiguration");
        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType == typeof(IPanelTransport));
    }

    /// <summary>
    /// The plugin declares one optional boolean setting, the test orders switch, under the key the code reads.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheTestOrdersSettingTheCodeReads()
    {
        var setting = Assert.Single(Load().GetSettings());

        Assert.Equal(SectigoConfigKeys.TestOrders, setting.Key);
        Assert.Equal(PluginSettingType.Boolean, setting.Type);
        Assert.False(setting.Required);
    }

    /// <summary>
    /// The manifest version equals the assembly version, so a release cannot ship a stale manifest.
    /// </summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(SectigoProvisioningProvider).Assembly.GetName().Version;

        Assert.NotNull(assemblyVersion);
        Assert.Equal(Version.Parse(Load().Version), new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// The plugin compiles against the SDK major the host requires.
    /// </summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(SectigoProvisioningProvider).Assembly.GetReferencedAssemblies().Single(name => name.Name == "Hostpanel.Sdk");

        Assert.NotNull(sdk.Version);
        Assert.Equal(3, sdk.Version.Major);
    }

    /// <summary>
    /// The manifest the build copies beside the plugin is the one written in the repository.
    /// </summary>
    [Fact]
    public void Manifest_CopiedBesideTheAssembly_IsTheRepositoryManifest()
    {
        var copied = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json"));

        Assert.Equal(RepositoryFiles.ReadManifestText(), copied);
    }
}
