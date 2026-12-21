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
        byte[] buffer = ArrayPool<byte>.Shared.Rent(16384);
        XxHash3? hash = null;
        try
        {
            int written = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                string entry = entries[i];
                int required = Encoding.UTF8.GetMaxByteCount(entry.Length) + 1;
                if (required > buffer.Length - written)
                {
                    if (written != 0)
                    {
                        hash ??= new XxHash3();
                        hash.Append(buffer.AsSpan(0, written));
                        written = 0;
                    }

                    if (required > buffer.Length)
                    {
                        byte[] larger = ArrayPool<byte>.Shared.Rent(required);
                        ArrayPool<byte>.Shared.Return(buffer);
                        buffer = larger;
                    }
                }

                if (i != 0)
                    buffer[written++] = (byte)'\n';
                written += Encoding.UTF8.GetBytes(entry.AsSpan(), buffer.AsSpan(written));
            }

            ReadOnlySpan<byte> last = buffer.AsSpan(0, written);
            if (hash is null)
                return XxHash3.HashToUInt64(last).ToString("x16", System.Globalization.CultureInfo.InvariantCulture);

            hash.Append(last);
            return hash.GetCurrentHashAsUInt64().ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
