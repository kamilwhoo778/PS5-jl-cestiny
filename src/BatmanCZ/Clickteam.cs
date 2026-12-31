using System.IO.Compression;
using System.Text;
using ICSharpCode.SharpZipLib.BZip2;

namespace BatmanCZ;

/// <summary>
/// Unpacks installers made with Clickteam Install Creator, so it works on Windows and macOS
/// alike. A port of the parts of cicdec 3.0.1 by Bioruebe (BSD-3-Clause,
/// github.com/Bioruebe/cicdec) that extraction needs.
/// </summary>
static class Clickteam
{
    static readonly byte[] Signature = { 0x77, 0x77, 0x67, 0x54, 0x29, 0x48 };
    const int BlockHeaderSize = 16 + 16 + 32;
    const ushort FileList = 0x143A, FileData = 0x7F7F;

    sealed class Node
    {
        public long Start, End;
        public ushort Type;
        public uint Offset, Compressed, Uncompressed, Index;
        public string Path;

        public Node(long start, uint size, ushort type) { Start = start; End = start + size; Type = type; }

        public bool IsValid(long length) =>
            !(Offset > length
              || (Compressed == 0 && Uncompressed > 3_000_000_000)
              || (Uncompressed > 10 && Compressed > 10 && Compressed > (long)Uncompressed * 5)
              || Index > 1_000_000_000
              || (Path != null && Path.Any(c => c < 32 || "<>|\"".IndexOf(c) >= 0)));
    }

    /// <summary>Extracts every file and returns the paths written.</summary>
    public static List<string> Extract(string installer, string outDir)
    {
        var data = File.ReadAllBytes(installer);
        int sig = data.AsSpan().IndexOf(Signature);
        if (sig < 0) throw new InvalidDataException("Nie je to inštalátor Clickteam Install Creator.");
        using var ms = new MemoryStream(data, writable: false);
        var r = new BinaryReader(ms);
        ms.Position = sig + Signature.Length;

        MemoryStream list = null;
        long dataStart = -1;
        while (ms.Position + BlockHeaderSize <= ms.Length)
        {
            ushort id = r.ReadUInt16();
            r.ReadUInt16();
            uint size = r.ReadUInt32();
            long next = ms.Position + size;
            if (id == FileData) { dataStart = ms.Position; break; }
            if (id == FileList) list = Unpack(r, size, 0);
            ms.Position = next;
        }
        if (list == null || dataStart < 0) throw new InvalidDataException("V inštalátore chýba zoznam súborov alebo dáta.");

        list.Position = 0;
        var lr = new BinaryReader(list);
        int count = lr.ReadUInt16();
        lr.ReadUInt16();
        var parsers = new (int ver, Func<BinaryReader, Node> parse)[] { (40, Parse40), (35, Parse35), (30, Parse30), (24, Parse24), (20, Parse20) };
        long listStart = list.Position;
        Func<BinaryReader, Node> parser = null;
        foreach (var (_, parse) in parsers)
        {
            list.Position = listStart;
            if (TryAll(lr, parse, count, ms.Length)) { parser = parse; break; }
        }
        if (parser == null) throw new InvalidDataException("Neznáma verzia inštalátora.");

        list.Position = listStart;
        var nodes = new List<Node>();
        for (int i = 0; i < count; i++)
        {
            var n = parser(lr);
            if (n.Type != 0) { list.Position = n.End; continue; }
            nodes.Add(n);
        }

        var written = new List<string>();
        foreach (var n in nodes)
        {
            if (string.IsNullOrEmpty(n.Path)) continue;
            var rel = n.Path.Replace('\\', System.IO.Path.DirectorySeparatorChar).TrimStart(System.IO.Path.DirectorySeparatorChar);
            var target = System.IO.Path.GetFullPath(System.IO.Path.Combine(outDir, rel));
            if (!target.StartsWith(System.IO.Path.GetFullPath(outDir), StringComparison.Ordinal)) continue;   // no path escapes
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target));
            if (n.Uncompressed == 0) { File.WriteAllBytes(target, Array.Empty<byte>()); written.Add(target); continue; }
            ms.Position = dataStart + n.Offset + 4;
            using (var outMs = Unpack(r, n.Compressed - 7, n.Uncompressed))
                File.WriteAllBytes(target, outMs.ToArray());
            written.Add(target);
        }
        return written;
    }

    static bool TryAll(BinaryReader r, Func<BinaryReader, Node> parse, int count, long length)
    {
        try
        {
            for (int i = 0; i < count; i++)
            {
                var n = parse(r);
                if (!n.IsValid(length)) return false;
                if (n.Type != 0) r.BaseStream.Position = n.End;
            }
            return true;
        }
        catch (Exception) { return false; }       // a wrong version guess reads garbage
    }

    static MemoryStream Unpack(BinaryReader r, uint blockSize, uint size)
    {
        if (size == 0) size = r.ReadUInt32();
        byte method = r.ReadByte();
        blockSize -= 5;
        var outMs = new MemoryStream(checked((int)size));
        switch (method)
        {
            case 0:
                outMs.Write(r.ReadBytes((int)blockSize));
                break;
            case 1:
                r.BaseStream.Seek(2, SeekOrigin.Current);           // zlib header
                using (var d = new DeflateStream(r.BaseStream, CompressionMode.Decompress, leaveOpen: true))
                    CopyExactly(d, outMs, size);
                break;
            case 2:
                using (var b = new BZip2InputStream(r.BaseStream) { IsStreamOwner = false })
                    CopyExactly(b, outMs, size);
                break;
            default:
                throw new InvalidDataException("Inštalátor je zašifrovaný alebo má neznámu kompresiu.");
        }
        outMs.Position = 0;
        return outMs;
    }

    static void CopyExactly(Stream from, Stream to, long n)
    {
        var buf = new byte[81920];
        while (n > 0)
        {
            int got = from.Read(buf, 0, (int)Math.Min(buf.Length, n));
            if (got <= 0) break;
            to.Write(buf, 0, got);
            n -= got;
        }
    }

    static void Skip(BinaryReader r, int n) => r.BaseStream.Seek(n, SeekOrigin.Current);
    static void Times(BinaryReader r) { r.ReadInt64(); r.ReadInt64(); r.ReadInt64(); }

    static void ReadPath(BinaryReader r, Node n)
    {
        long len = n.End - r.BaseStream.Position;
        if (len < 1) return;
        var buf = r.ReadBytes((int)len);
        int z = Array.IndexOf(buf, (byte)0);
        n.Path = Encoding.Latin1.GetString(buf, 0, z >= 0 ? z : buf.Length);
    }

    static Node Parse20(BinaryReader r)
    {
        var n = new Node(r.BaseStream.Position, r.ReadUInt32(), r.ReadUInt16());
        if (n.Type != 0) return n;
        Skip(r, 14);
        n.Uncompressed = r.ReadUInt32(); n.Offset = r.ReadUInt32(); n.Compressed = r.ReadUInt32();
        Times(r); ReadPath(r, n);
        return n;
    }

    static Node Parse24(BinaryReader r)
    {
        var n = new Node(r.BaseStream.Position, r.ReadUInt16(), r.ReadUInt16());
        if (n.Type != 0) return n;
        Skip(r, 2);
        n.Offset = r.ReadUInt32(); n.Compressed = r.ReadUInt32(); r.ReadUInt32(); n.Uncompressed = r.ReadUInt32();
        Skip(r, 16); Times(r); ReadPath(r, n);
        return n;
    }

    static Node Parse30(BinaryReader r)
    {
        var n = new Node(r.BaseStream.Position, r.ReadUInt16(), r.ReadUInt16());
        if (n.Type != 0) return n;
        Skip(r, 2);
        n.Offset = r.ReadUInt32(); n.Compressed = r.ReadUInt32(); r.ReadUInt32(); n.Uncompressed = r.ReadUInt32();
        Skip(r, 18);
        n.Index = r.ReadUInt32();
        Times(r); ReadPath(r, n);
        return n;
    }

    static Node Parse35(BinaryReader r)
    {
        var n = new Node(r.BaseStream.Position, r.ReadUInt32(), r.ReadUInt16());
        if (n.Type != 0) return n;
        Skip(r, 3);
        Skip(r, r.ReadByte() == 0xE2 ? 30 : 14);
        uint unc = r.ReadUInt32();
        n.Offset = r.ReadUInt32(); n.Compressed = r.ReadUInt32(); r.ReadUInt32(); n.Uncompressed = unc;
        n.Index = r.ReadUInt32();
        Skip(r, 2); Times(r); ReadPath(r, n);
        return n;
    }

    static Node Parse40(BinaryReader r)
    {
        var n = new Node(r.BaseStream.Position, r.ReadUInt32(), r.ReadUInt16());
        if (n.Type != 0) return n;
        Skip(r, 3);
        if (r.ReadByte() == 0xE2) Skip(r, 30);
        else
        {
            Skip(r, 14);
            n.Uncompressed = r.ReadUInt32(); n.Offset = r.ReadUInt32(); n.Compressed = r.ReadUInt32();
            Skip(r, 4); Times(r);
        }
        ReadPath(r, n);
        return n;
    }
}
