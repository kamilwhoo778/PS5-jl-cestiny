using System.Buffers.Binary;
using System.Text;

namespace BatmanCZ;

/// <summary>
/// Replaces subtitle strings inside CRI .usm movies. Ported from the Lokalizace.net
/// installer (clsImportTextToMovies.cs). Each line is "offset|oldLength|text", where
/// offset points at the little-endian length field of a subtitle string, and the
/// big-endian chunk size sits 44 bytes before it. A line is skipped, not guessed,
/// when the PS4 file does not have the same string at that offset.
/// </summary>
static class UsmImporter
{
    public static (int replaced, int skipped) Import(string src, string dst, string[] lines)
    {
        var data = File.ReadAllBytes(src);
        var entries = new List<(long off, int oldLen, string text)>();
        foreach (var raw in lines)
        {
            var parts = raw.Trim().Split('|', 3);
            if (parts.Length < 3) continue;
            if (!long.TryParse(parts[0].Trim(), out var off) || !int.TryParse(parts[1].Trim(), out var len)) continue;
            entries.Add((off, len, parts[2].Trim()));
        }
        entries.Sort((a, b) => a.off.CompareTo(b.off));

        using var outMs = new MemoryStream(data.Length + 4096);
        long copied = 0;
        int replaced = 0, skipped = 0;
        foreach (var (off, oldLen, text) in entries)
        {
            if (off < 44 || off + 4 + oldLen > data.Length || off < copied
                || BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan((int)off)) != (uint)oldLen)
            {
                skipped++;
                continue;
            }
            var textBytes = Encoding.UTF8.GetBytes(text);
            int newLen = textBytes.Length + 2;                 // last 2 bytes of the old string are kept
            uint chunk = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan((int)(off - 44)));
            long newChunk = chunk + (long)(newLen - oldLen);
            if (newChunk < 0 || newChunk > uint.MaxValue) { skipped++; continue; }

            outMs.Write(data, (int)copied, (int)(off - copied));
            long chunkPos = outMs.Position - 44;
            if (chunkPos < 0) { skipped++; continue; }
            var save = outMs.Position;
            outMs.Position = chunkPos;
            Span<byte> be = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(be, (uint)newChunk);
            outMs.Write(be);
            outMs.Position = save;
            Span<byte> le = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(le, (uint)newLen);
            outMs.Write(le);
            outMs.Write(textBytes);
            copied = off + 4 + oldLen - 2;
            replaced++;
        }
        outMs.Write(data, (int)copied, (int)(data.Length - copied));
        if (replaced > 0)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.WriteAllBytes(dst, outMs.ToArray());
        }
        return (replaced, skipped);
    }
}
