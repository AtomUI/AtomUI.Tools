using System.Security.Cryptography;
using System.Text;

namespace AtomUI.Tools.LLMsGenerator.Writers;

/// <summary>Content hashing for manifests: always over the LF-normalized UTF-8 bytes (no BOM) of the content.</summary>
public static class LLMsHash
{
    public static string Sha256(string content)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Bytes(content)));
    }

    public static int ByteCount(string content)
    {
        return Bytes(content).Length;
    }

    private static byte[] Bytes(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return new UTF8Encoding(false).GetBytes(content.ReplaceLineEndings("\n"));
    }
}
