using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO.Hashing;
using System.Text;

namespace Soenneker.Quark.Gen.Tailwind.BuildTasks;

internal static class MetadataHash
{
    public static string Compute(List<string> entries)
    {
        var bufferSize = 16384;
        foreach (string entry in entries)
            bufferSize = Math.Max(bufferSize, Encoding.UTF8.GetMaxByteCount(entry.Length) + 1);

        byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
        try
        {
            var hash = new XxHash3();
            var written = 0;
            for (var i = 0; i < entries.Count; i++)
            {
                // Preserve the existing UTF-8, newline-separated manifest while batching hash updates.
                if (buffer.Length - written < Encoding.UTF8.GetMaxByteCount(entries[i].Length) + 1)
                {
                    hash.Append(buffer.AsSpan(0, written));
                    written = 0;
                }

                if (i != 0)
                    buffer[written++] = (byte)'\n';

                written += Encoding.UTF8.GetBytes(entries[i].AsSpan(), buffer.AsSpan(written));
            }

            hash.Append(buffer.AsSpan(0, written));
            return hash.GetCurrentHashAsUInt64().ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
