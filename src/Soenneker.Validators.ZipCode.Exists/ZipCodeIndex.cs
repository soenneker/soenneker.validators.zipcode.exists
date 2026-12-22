using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Soenneker.Extensions.ValueTask;
using Soenneker.Utils.File;
using Soenneker.Utils.File.Abstract;

namespace Soenneker.Validators.ZipCode.Exists;

internal sealed class ZipCodeIndex
{
    private readonly byte[]? _bits;
    private readonly HashSet<string>? _fallback;

    private ZipCodeIndex(byte[] bits) => _bits = bits;

    private ZipCodeIndex(HashSet<string> fallback) => _fallback = fallback;

    internal static async ValueTask<ZipCodeIndex> Load(IFileUtil file, string path, CancellationToken token)
    {
        // Only the packaged format is guaranteed to be five ASCII digits per line.
        // Keep custom file providers and nonstandard snapshots on the original reader.
        if (file is FileUtil)
        {
            byte[]? bits = await TryReadDigits(file, path, token).NoSync();
            if (bits is not null)
                return new ZipCodeIndex(bits);
        }

        return new ZipCodeIndex(await file.ReadToHashSet(path, StringComparer.OrdinalIgnoreCase, cancellationToken: token).NoSync());
    }

    private static async ValueTask<byte[]?> TryReadDigits(IFileUtil file, string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using FileStream stream = file.OpenRead(path);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(128 * 1024);
        try
        {
            var bits = new byte[100000 / 8];
            int value = 0;
            int digits = 0;
            int read;
            while ((read = await stream.ReadAsync(buffer.AsMemory(), token).NoSync()) != 0)
            {
                for (int i = 0; i < read; i++)
                {
                    // Consume a complete record at once. Partial records continue through the byte parser below.
                    if (digits == 0 && read - i >= 6 && buffer[i + 5] is (byte)'\n' or (byte)'\r')
                    {
                        ReadOnlySpan<byte> code = buffer.AsSpan(i, 5);
                        int a = code[0] - '0';
                        int b = code[1] - '0';
                        int c = code[2] - '0';
                        int d = code[3] - '0';
                        int e = code[4] - '0';
                        if ((uint)a <= 9 && (uint)b <= 9 && (uint)c <= 9 && (uint)d <= 9 && (uint)e <= 9)
                        {
                            int zip = a * 10000 + b * 1000 + c * 100 + d * 10 + e;
                            bits[zip >> 3] |= (byte)(1 << (zip & 7));
                            i += 5;
                            continue;
                        }
                    }

                    int current = buffer[i];
                    if (current is '\r' or '\n')
                    {
                        if (digits is not (0 or 5))
                            return null;

                        digits = 0;
                        value = 0;
                        continue;
                    }

                    int digit = current - '0';
                    if ((uint)digit > 9 || digits == 5)
                        return null;

                    value = value * 10 + digit;
                    // Commit on the fifth digit so a final newline is optional.
                    if (++digits == 5)
                        bits[value >> 3] |= (byte)(1 << (value & 7));
                }
            }

            return digits is 0 or 5 ? bits : null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    internal bool Contains(string zipCode)
    {
        if (_bits is null)
            return ContainsFallback(zipCode);

        if (zipCode.Length < 5)
            return false;

        int a = zipCode[0] - '0';
        int b = zipCode[1] - '0';
        int c = zipCode[2] - '0';
        int d = zipCode[3] - '0';
        int e = zipCode[4] - '0';
        if ((uint)a > 9 || (uint)b > 9 || (uint)c > 9 || (uint)d > 9 || (uint)e > 9)
            return false;

        int value = a * 10000 + b * 1000 + c * 100 + d * 10 + e;
        return (_bits[value >> 3] & (1 << (value & 7))) != 0;
    }

    private bool ContainsFallback(string zipCode)
    {
        if (zipCode.Length <= 5)
            return _fallback!.Contains(zipCode);

        if (_fallback!.TryGetAlternateLookup<ReadOnlySpan<char>>(out var lookup))
            return lookup.Contains(zipCode.AsSpan(0, 5));

        return _fallback.Contains(zipCode[..5]);
    }
}
