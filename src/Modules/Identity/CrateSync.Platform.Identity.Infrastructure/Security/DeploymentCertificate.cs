using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;

namespace CrateSync.Platform.Identity.Infrastructure.Security;

public static class DeploymentCertificate
{
    public static X509Certificate2 Load(
        IConfiguration configuration,
        string section)
    {
        var encoded = configuration[$"{section}:PfxBase64"];
        var password = configuration[$"{section}:Password"];

        if (string.IsNullOrWhiteSpace(encoded) ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                $"Certificate configuration '{section}' is incomplete.");
        }

        var bytes = Convert.FromBase64String(encoded);

        try
        {
            var certificate = X509CertificateLoader.LoadPkcs12(
                bytes,
                password,
                X509KeyStorageFlags.EphemeralKeySet);

            using var rsa = certificate.GetRSAPrivateKey();
            var now = DateTime.UtcNow;

            if (rsa is null || rsa.KeySize < 2048 ||
                certificate.NotBefore.ToUniversalTime() > now ||
                certificate.NotAfter.ToUniversalTime() <= now)
            {
                certificate.Dispose();
                throw new InvalidOperationException(
                    $"Certificate '{section}' must be valid and contain an RSA private key of at least 2048 bits.");
            }

            return certificate;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }
}
