using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;
using Volo.Abp;

namespace Atmaca.GroundStation.Blazor.Hosting;

/// <summary>
/// Secrets of an installation outside development (Docker: .env, see docs/deployment.md). Nothing secret is kept in
/// appsettings.json, so a missing or publicly known value stops the start with a message instead of running with it.
/// </summary>
public static class ProductionSecrets
{
    public const string CertificatePathKey = "AuthServer:CertificatePath";
    public const string CertificatePassPhraseKey = "AuthServer:CertificatePassPhrase";
    public const string StringEncryptionPassPhraseKey = "StringEncryption:DefaultPassPhrase";

    /// <summary>ABP's built-in default and the values the ABP template had written into appsettings.json.</summary>
    private static readonly string[] PublicPassPhrases =
        ["gsKnGZ041HLL4IM8", "t0U7nvRWVMlfyH4s", "40be2ece-05be-4364-bb50-ded0cbc1e9de"];

    public static string Require(IConfiguration configuration, string key)
    {
        var value = configuration[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new AbpException($"The setting \"{key}\" is required outside development " +
                                   "(environment variable " + key.Replace(":", "__") + ").");
        }

        if (PublicPassPhrases.Contains(value))
        {
            throw new AbpException($"The setting \"{key}\" has a publicly known value; generate a new one.");
        }

        return value;
    }

    /// <summary>
    /// Signing and encryption certificate of the OpenIddict server. Created on the first start when the file does not
    /// exist yet: self-signed RSA, used for tokens only (not for TLS). It lives on the data volume, so it survives
    /// updates of the container.
    /// </summary>
    public static string EnsureOpenIddictCertificate(IConfiguration configuration)
    {
        var path = configuration[CertificatePathKey];
        if (string.IsNullOrWhiteSpace(path))
        {
            path = "openiddict.pfx";
        }

        var passPhrase = Require(configuration, CertificatePassPhraseKey);
        if (File.Exists(path))
        {
            return path;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);

        using var rsa = RSA.Create(3072);
        var request = new CertificateRequest(
            "CN=Atmaca Ground Station token signing", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, critical: true));
        var now = DateTimeOffset.UtcNow;
        using var certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(10));

        // Written next to the target and moved, so a crash never leaves a half-written certificate behind.
        var temporaryPath = path + ".tmp";
        File.WriteAllBytes(temporaryPath, certificate.Export(X509ContentType.Pfx, passPhrase));
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(temporaryPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        File.Move(temporaryPath, path, overwrite: true);
        return path;
    }
}
