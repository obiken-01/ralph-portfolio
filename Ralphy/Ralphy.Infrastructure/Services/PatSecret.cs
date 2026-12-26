using System.Security.Cryptography;
using System.Text;

namespace Ralphy.Infrastructure.Services
{
    /// <summary>
    /// How a personal access token looks and how it is stored. Issuing one and
    /// checking one must agree on both.
    /// </summary>
    public static class PatSecret
    {
        public const string Prefix = "rpat_";

        /// <summary>The prefix plus 32 random bytes, in base64url so it survives a header.</summary>
        public static string Generate() =>
            Prefix + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                .Replace("+", "-")
                .Replace("/", "_")
                .TrimEnd('=');

        /// <summary>
        /// SHA-256 rather than a slow password hash: nobody can guess 32 random
        /// bytes, and this runs on every request.
        /// </summary>
        public static string Hash(string secret) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
    }
}
