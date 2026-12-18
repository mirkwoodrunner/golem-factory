using System;
using System.Security.Cryptography;

namespace GolemFactory.Updates
{
    /// <summary>
    /// The signature on a release's manifest (docs/updates-design.md §0.1, decision 4): ECDSA on P-256 with SHA-256, from
    /// .NET's own cryptography. The private key lives only on the PC that makes releases, outside the repo; the game holds
    /// the public half (<see cref="ReleaseKey"/>), so a release that key didn't sign is never installed.
    /// </summary>
    public static class ReleaseSigning
    {
        /// <summary>A new key pair, as PEM: the private half for the release PC, the public half for the game.</summary>
        public static (string PrivatePem, string PublicPem) NewKey()
        {
            using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            return (key.ExportPkcs8PrivateKeyPem(), key.ExportSubjectPublicKeyInfoPem());
        }

        /// <summary>The signature of <paramref name="data"/>, in base64.</summary>
        public static string Sign(byte[] data, string privatePem)
        {
            using ECDsa key = ECDsa.Create();
            key.ImportFromPem(privatePem);
            return Convert.ToBase64String(key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        }

        /// <summary>
        /// Whether <paramref name="signature"/> is <paramref name="publicPem"/>'s on exactly <paramref name="data"/>. False,
        /// never an exception, for a key or signature that can't be read, and for an empty key: a game built without one
        /// trusts nothing.
        /// </summary>
        public static bool Verify(byte[] data, string signature, string publicPem)
        {
            if (data == null || string.IsNullOrWhiteSpace(signature) || string.IsNullOrWhiteSpace(publicPem))
            {
                return false;
            }
            try
            {
                using ECDsa key = ECDsa.Create();
                key.ImportFromPem(publicPem);
                return key.VerifyData(data, Convert.FromBase64String(signature.Trim()), HashAlgorithmName.SHA256,
                    DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
            }
            catch (Exception failure) when (failure is FormatException || failure is ArgumentException || failure is CryptographicException)
            {
                return false;
            }
        }

        /// <summary>Whether <paramref name="privatePem"/> is the half of <paramref name="publicPem"/>: the release tool checks before it signs.</summary>
        public static bool IsPair(string privatePem, string publicPem)
        {
            byte[] probe = { 1, 2, 3, 4 };
            return Verify(probe, Sign(probe, privatePem), publicPem);
        }
    }
}
