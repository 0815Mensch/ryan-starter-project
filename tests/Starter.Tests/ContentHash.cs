using System.Security.Cryptography;
using System.Text;

namespace Starter.Tests;

internal static class ContentHash
{
    private const int Characters = 12;

    public static string OfText(string text)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\n")));
        return Convert.ToHexStringLower(hash)[..Characters];
    }
}
