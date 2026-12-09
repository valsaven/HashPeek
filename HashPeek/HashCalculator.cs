using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Hashing;
using System.Security.Cryptography;
using Blake2Fast;

namespace HashPeek;

public sealed class HashResult
{
    public HashResult(string name, string value)
    {
        Name = name;
        Value = value;
    }

    public string Name { get; }

    public string Value { get; }
}

public static class HashCalculator
{
    private const int BufferSize = 1024 * 1024;

    // Single source of truth: the UI rows and the computed results are both keyed by these names.
    public static readonly string[] AlgorithmNames =
    {
        "SHA-1", "SHA-256", "SHA-512", "MD5", "CRC32", "xxHash64", "XXH3_64", "BLAKE3"
    };

    // Computes only the requested algorithms in one pass; a null selection computes all of them.
    public static IReadOnlyList<HashResult> Compute(
        string filePath,
        IReadOnlyCollection<string>? algorithms = null,
        IProgress<int>? progress = null)
    {
        var selected = new HashSet<string>(algorithms ?? AlgorithmNames);

        using var sha1 = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var sha512 = IncrementalHash.CreateHash(HashAlgorithmName.SHA512);
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        var crc32 = new Crc32();
        var xxHash64 = new XxHash64();
        var xxHash3 = new XxHash3();
        var blake3 = Blake3.CreateIncrementalHasher();

        var totalBytes = new FileInfo(filePath).Length;
        var buffer = new byte[BufferSize];
        long bytesRead = 0;

        using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, BufferSize, FileOptions.SequentialScan))
        {
            int count;
            while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                var chunk = new ReadOnlySpan<byte>(buffer, 0, count);
                if (selected.Contains("SHA-1")) sha1.AppendData(buffer, 0, count);
                if (selected.Contains("SHA-256")) sha256.AppendData(buffer, 0, count);
                if (selected.Contains("SHA-512")) sha512.AppendData(buffer, 0, count);
                if (selected.Contains("MD5")) md5.AppendData(buffer, 0, count);
                if (selected.Contains("CRC32")) crc32.Append(chunk);
                if (selected.Contains("xxHash64")) xxHash64.Append(chunk);
                if (selected.Contains("XXH3_64")) xxHash3.Append(chunk);
                if (selected.Contains("BLAKE3")) blake3.Update(chunk);

                bytesRead += count;
                if (totalBytes > 0)
                {
                    progress?.Report((int)(bytesRead * 100.0 / totalBytes));
                }
            }
        }

        progress?.Report(100);

        var results = new List<HashResult>(selected.Count);
        if (selected.Contains("SHA-1")) results.Add(new HashResult(AlgorithmNames[0], ToHex(sha1.GetHashAndReset())));
        if (selected.Contains("SHA-256")) results.Add(new HashResult(AlgorithmNames[1], ToHex(sha256.GetHashAndReset())));
        if (selected.Contains("SHA-512")) results.Add(new HashResult(AlgorithmNames[2], ToHex(sha512.GetHashAndReset())));
        if (selected.Contains("MD5")) results.Add(new HashResult(AlgorithmNames[3], ToHex(md5.GetHashAndReset())));
        if (selected.Contains("CRC32")) results.Add(new HashResult(AlgorithmNames[4], ToHexBigEndian(crc32.GetCurrentHash())));
        if (selected.Contains("xxHash64")) results.Add(new HashResult(AlgorithmNames[5], ToHex(xxHash64.GetCurrentHash())));
        if (selected.Contains("XXH3_64")) results.Add(new HashResult(AlgorithmNames[6], ToHex(xxHash3.GetCurrentHash())));
        if (selected.Contains("BLAKE3")) results.Add(new HashResult(AlgorithmNames[7], ToHex(blake3.Finish())));
        return results;
    }

    // Crc32 returns little-endian bytes; common crc32 tools print big-endian.
    private static string ToHexBigEndian(byte[] bytes)
    {
        Array.Reverse(bytes);
        return ToHex(bytes);
    }

    private static string ToHex(byte[] bytes)
    {
        return BitConverter.ToString(bytes).Replace("-", string.Empty).ToLowerInvariant();
    }
}
