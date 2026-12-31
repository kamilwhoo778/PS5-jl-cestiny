using System.Buffers.Binary;
using System.Text;

namespace BatmanCZ;

/// <summary>Minimal reader and writer for PS4 param.sfo files.</summary>
static class Sfo
{
    public static Dictionary<string, object> Read(string path)
    {
        var d = File.ReadAllBytes(path);
        if (d.Length < 20 || BinaryPrimitives.ReadUInt32LittleEndian(d) != 0x46535000)
            throw new InvalidDataException("param.sfo je poškodený.");
        int keyTable = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(8));
        int dataTable = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(12));
        int count = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(16));
        var result = new Dictionary<string, object>(StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            var e = d.AsSpan(20 + i * 16);
            int keyOff = BinaryPrimitives.ReadUInt16LittleEndian(e);
            int fmt = BinaryPrimitives.ReadUInt16LittleEndian(e.Slice(2));
            int len = BinaryPrimitives.ReadInt32LittleEndian(e.Slice(4));
            int dataOff = BinaryPrimitives.ReadInt32LittleEndian(e.Slice(12));
            int ks = keyTable + keyOff;
            int ke = Array.IndexOf(d, (byte)0, ks);
            string key = Encoding.ASCII.GetString(d, ks, ke - ks);
            int ds = dataTable + dataOff;
            result[key] = fmt == 0x0404
                ? BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(ds))
                : Encoding.UTF8.GetString(d, ds, len).TrimEnd('\0');
        }
        return result;
    }

    // Used only by the self-test to make a tiny fake game.
    public static void Write(string path, IDictionary<string, object> values)
    {
        var keys = values.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        var keyTable = new MemoryStream();
        var dataTable = new MemoryStream();
        var index = new MemoryStream();
        foreach (var k in keys)
        {
            int keyOff = (int)keyTable.Length;
            var kb = Encoding.ASCII.GetBytes(k + "\0");
            keyTable.Write(kb);
            int dataOff = (int)dataTable.Length;
            byte[] db; int fmt, len, max;
            if (values[k] is int iv)
            {
                db = BitConverter.GetBytes(iv); fmt = 0x0404; len = 4; max = 4;
            }
            else
            {
                var sb = Encoding.UTF8.GetBytes((string)values[k] + "\0");
                len = sb.Length; max = (len + 3) & ~3; fmt = 0x0204;
                db = new byte[max]; sb.CopyTo(db, 0);
            }
            dataTable.Write(db);
            Span<byte> e = stackalloc byte[16];
            BinaryPrimitives.WriteUInt16LittleEndian(e, (ushort)keyOff);
            BinaryPrimitives.WriteUInt16LittleEndian(e.Slice(2), (ushort)fmt);
            BinaryPrimitives.WriteInt32LittleEndian(e.Slice(4), len);
            BinaryPrimitives.WriteInt32LittleEndian(e.Slice(8), max);
            BinaryPrimitives.WriteInt32LittleEndian(e.Slice(12), dataOff);
            index.Write(e);
        }
        while (keyTable.Length % 4 != 0) keyTable.WriteByte(0);
        int keyStart = 20 + (int)index.Length;
        int dataStart = keyStart + (int)keyTable.Length;
        using var fs = File.Create(path);
        Span<byte> h = stackalloc byte[20];
        BinaryPrimitives.WriteUInt32LittleEndian(h, 0x46535000);
        BinaryPrimitives.WriteUInt32LittleEndian(h.Slice(4), 0x101);
        BinaryPrimitives.WriteInt32LittleEndian(h.Slice(8), keyStart);
        BinaryPrimitives.WriteInt32LittleEndian(h.Slice(12), dataStart);
        BinaryPrimitives.WriteInt32LittleEndian(h.Slice(16), keys.Count);
        fs.Write(h);
        index.Position = 0; index.CopyTo(fs);
        keyTable.Position = 0; keyTable.CopyTo(fs);
        dataTable.Position = 0; dataTable.CopyTo(fs);
    }
}
