using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests;

/// <summary>
/// The Sectigo logo is the official one, unaltered, wherever the repository shows it, and the marketplace images stay
/// inside the limits the marketplace sets.
/// </summary>
public sealed class BrandAssetsTests
{
    /// <summary>
    /// The SHA-256 of the official logo file as the vendor publishes it, so a redrawn, recolored or resized logo fails.
    /// </summary>
    private const string OfficialLogoDigest = "8c42fc1b92481882359df8a12fd7f6ff44bd284955ce77d6cbb56a0874a95c90";

    /// <summary>
    /// The largest image the marketplace accepts, in bytes (2 MiB).
    /// </summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>
    /// The largest side of an image the marketplace accepts, in pixels.
    /// </summary>
    private const int MaxSidePixels = 8000;

    /// <summary>
    /// The design sources that show the logo.
    /// </summary>
    private static readonly string[] DesignSources =
    [
        "sectigo-cover.svg",
        "sectigo-1-hero.svg",
    ];

    /// <summary>
    /// Builds the path of a file below the repository root.
    /// </summary>
    /// <param name="parts">The folders and the file name.</param>
    /// <returns>The absolute path.</returns>
    private static string RepoPath(params string[] parts)
    {
        return Path.Combine([RepositoryFiles.Root(), .. parts]);
    }

    /// <summary>
    /// Hashes bytes the way <see cref="OfficialLogoDigest"/> was made.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The lower case hexadecimal digest.</returns>
    private static string Digest(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    /// <summary>
    /// Reads the pixel size of a WebP image from its header.
    /// </summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>The width and height, or <see langword="null"/> when the content is not a WebP image.</returns>
    private static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < 30 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        var chunk = Encoding.ASCII.GetString(bytes, 12, 4);
        if (chunk == "VP8 ")
        {
            return (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF);
        }

        if (chunk == "VP8L")
        {
            var bits = BitConverter.ToUInt32(bytes, 21);
            return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        if (chunk == "VP8X")
        {
            return ((bytes[24] | (bytes[25] << 8) | (bytes[26] << 16)) + 1, (bytes[27] | (bytes[28] << 8) | (bytes[29] << 16)) + 1);
        }

        return null;
    }

    /// <summary>
    /// The icon is the official logo file, byte for byte.
    /// </summary>
    [Fact]
    public void Icon_TheFile_IsTheOfficialLogoUnaltered()
    {
        var bytes = File.ReadAllBytes(RepoPath("src", "Innovayse.Hostpanel.Plugins.Sectigo", "assets", "icon.png"));

        Assert.Equal(OfficialLogoDigest, Digest(bytes));
    }

    /// <summary>
    /// Every design source that shows the logo embeds the official file, byte for byte.
    /// </summary>
    [Fact]
    public void DesignSources_ShowTheOfficialLogoUnaltered()
    {
        foreach (var source in DesignSources)
        {
            var document = XDocument.Load(RepoPath("design", source));
            var images = document.Descendants()
                .Where(element => element.Name.LocalName == "image")
                .Select(element => element.Attribute("href")?.Value ?? string.Empty)
                .ToList();

            Assert.Single(images);
            const string prefix = "data:image/png;base64,";
            Assert.StartsWith(prefix, images[0], StringComparison.Ordinal);
            Assert.Equal(OfficialLogoDigest, Digest(Convert.FromBase64String(images[0][prefix.Length..])));
        }
    }

    /// <summary>
    /// The cover is a real WebP image inside the marketplace limits, in the folder that ships in the package.
    /// </summary>
    [Fact]
    public void Cover_IsARealWebpImageWithinTheMarketplaceLimits()
    {
        var bytes = File.ReadAllBytes(RepoPath("screenshots", "sectigo-cover.webp"));
        var size = ReadWebpSize(bytes);

        Assert.InRange(bytes.Length, 1, MaxImageBytes);
        Assert.NotNull(size);
        Assert.InRange(size!.Value.Width, 1, MaxSidePixels);
        Assert.InRange(size.Value.Height, 1, MaxSidePixels);
    }

    /// <summary>
    /// Every image in the screenshots folder is a real WebP inside the marketplace limits, there are at most ten, and
    /// each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_AreWithinTheMarketplaceLimitsAndHaveSources()
    {
        const int maxScreenshots = 10;
        var files = Directory.GetFiles(RepoPath("screenshots"), "*.webp");

        Assert.InRange(files.Length, 2, maxScreenshots);
        foreach (var file in files)
        {
            var bytes = File.ReadAllBytes(file);
            var size = ReadWebpSize(bytes);

            Assert.InRange(bytes.Length, 1, MaxImageBytes);
            Assert.NotNull(size);
            Assert.InRange(size!.Value.Width, 1, MaxSidePixels);
            Assert.InRange(size.Value.Height, 1, MaxSidePixels);
            Assert.True(File.Exists(RepoPath("design", Path.GetFileNameWithoutExtension(file) + ".svg")), file + " needs its SVG source");
        }
    }
}
