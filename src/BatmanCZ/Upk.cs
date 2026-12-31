using System.Text;

namespace BatmanCZ;

/// <summary>An Unreal Engine 3 string: positive length = Latin-1, negative = UTF-16.</summary>
sealed class UStr
{
    public int Length;
    public bool Unicode;
    public string Str = "";

    public static UStr Read(BinaryReader r)
    {
        var s = new UStr { Length = r.ReadInt32() };
        if (s.Length > 0)
        {
            var b = r.ReadBytes(s.Length);
            int z = Array.IndexOf(b, (byte)0);
            s.Str = Encoding.Latin1.GetString(b, 0, z >= 0 ? z : b.Length);
        }
        else if (s.Length < 0)
        {
            s.Unicode = true;
            var b = r.ReadBytes(checked(-s.Length * 2));
            var str = Encoding.Unicode.GetString(b);
            int z = str.IndexOf('\0');
            s.Str = z >= 0 ? str.Substring(0, z) : str;
        }
        return s;
    }

    public void Write(BinaryWriter w)
    {
        if (Length == 0) { w.Write(0); return; }
        if (Unicode)
        {
            var b = Encoding.Unicode.GetBytes(Str + "\0");
            w.Write(-(b.Length / 2));
            w.Write(b);
        }
        else
        {
            var b = Encoding.Latin1.GetBytes(Str + "\0");
            w.Write(b.Length);
            w.Write(b);
        }
    }
}

sealed class UpkExport
{
    public int ClassObj;
    public int ObjName;
    public int Size;
    public int Offset;
    public long SizeFieldPos;
    public long OffsetFieldPos = -1;
}

/// <summary>
/// Batman: Arkham Knight package header, ported from the Lokalizace.net installer
/// (UpkPackage.cs). Only what the subtitle import needs.
/// </summary>
sealed class UpkPackage
{
    public const uint Signature = 0x9E2A83C1;
    public const int PcGameVersion = -2132606113;

    public uint Sign;
    public int GameVersion;
    public int HeaderSize;
    public uint PackageFlags;
    public int Compressed;
    public int ChunkCount;
    public string[] Names;
    public int[] ImportObjNames;
    public UpkExport[] Exports;

    public static UpkPackage ReadHeaderOnly(Stream s)
    {
        var p = new UpkPackage();
        var r = new BinaryReader(s, Encoding.Latin1, leaveOpen: true);
        s.Seek(0, SeekOrigin.Begin);
        p.Sign = r.ReadUInt32();
        if (p.Sign != Signature) return p;
        p.GameVersion = r.ReadInt32();
        p.HeaderSize = r.ReadInt32();
        UStr.Read(r);                              // folder name ("None")
        p.PackageFlags = r.ReadUInt32();
        p.nameCount = r.ReadInt32(); p.nameOffset = r.ReadInt32();
        p.exportCount = r.ReadInt32(); p.exportOffset = r.ReadInt32();
        p.importCount = r.ReadInt32(); p.importOffset = r.ReadInt32();
        r.ReadInt32(); r.ReadInt32();              // depends offsets
        r.ReadBytes(12);                           // chunk
        r.ReadBytes(16);                           // guid
        int generations = r.ReadInt32();
        r.ReadBytes(checked(12 * generations));
        r.ReadInt32();                             // engine version
        r.ReadInt32();                             // cooker version
        p.Compressed = r.ReadInt32();
        p.ChunkCount = r.ReadInt32();
        return p;
    }

    int nameCount, nameOffset, exportCount, exportOffset, importCount, importOffset;

    public static UpkPackage Read(Stream s)
    {
        var p = ReadHeaderOnly(s);
        if (p.Sign != Signature) throw new InvalidDataException("Nie je to UPK balík.");
        if (p.Compressed != 0) throw new CompressedException();
        var r = new BinaryReader(s, Encoding.Latin1, leaveOpen: true);

        s.Seek(p.nameOffset, SeekOrigin.Begin);
        p.Names = new string[p.nameCount];
        for (int i = 0; i < p.nameCount; i++)
        {
            p.Names[i] = UStr.Read(r).Str;
            r.ReadUInt64();                        // flags
        }

        s.Seek(p.importOffset, SeekOrigin.Begin);
        p.ImportObjNames = new int[p.importCount];
        for (int i = 0; i < p.importCount; i++)
        {
            r.ReadBytes(20);                       // package, package ord, class, class ord, outer
            p.ImportObjNames[i] = r.ReadInt32();
            r.ReadInt32();                         // obj name ord
        }

        s.Seek(p.exportOffset, SeekOrigin.Begin);
        p.Exports = new UpkExport[p.exportCount];
        for (int i = 0; i < p.exportCount; i++)
        {
            var e = new UpkExport { ClassObj = r.ReadInt32() };
            r.ReadInt32(); r.ReadInt32();          // super, outer
            e.ObjName = r.ReadInt32();
            r.ReadInt32(); r.ReadInt32();          // name ord, archetype
            r.ReadUInt64(); r.ReadInt32();         // object flags, flags ext
            e.SizeFieldPos = s.Position;
            e.Size = r.ReadInt32();
            if (e.Size > 0)
            {
                e.OffsetFieldPos = s.Position;
                e.Offset = r.ReadInt32();
            }
            r.ReadUInt32();                        // export flags
            r.ReadBytes(16);                       // guid
            r.ReadInt32(); r.ReadInt32();          // package flags, ext
            p.Exports[i] = e;
        }
        return p;
    }

    public string ObjectName(int index)
    {
        if (index < 0) return Names[ImportObjNames[-index - 1]];
        if (index > 0) return Names[Exports[index - 1].ObjName];
        return "null";
    }
}

sealed class CompressedException : Exception
{
    public CompressedException() : base("UPK je stlačený.") { }
}

sealed class ImportResult
{
    public int DialogueExports;
    public int Replaced;
    public int LinesExpected;
    public int LinesNeeded;
    public int UnknownTypes;
    public bool Written;
}

/// <summary>
/// Puts Czech subtitles into the English slot (index 0) of every AkDialogueEvent's
/// DialogueText array. Ported from the Lokalizace.net installer (AkDialogueEvent.cs,
/// searchImport with languages.english), with two safety changes: strings that are
/// not replaced keep their original encoding byte for byte, and a file is only
/// written when the number of lines matches exactly.
/// </summary>
static class SubtitleImporter
{
    const string DialogueClass = "AkDialogueEvent";

    public static ImportResult Import(string src, string dst, string[] lines, bool allowMismatch)
    {
        var res = new ImportResult { LinesExpected = lines.Length };
        UpkPackage pkg;
        using (var fs = File.OpenRead(src)) pkg = UpkPackage.Read(fs);

        var targets = pkg.Exports.Where(e => e.Size > 0 && pkg.ObjectName(e.ClassObj) == DialogueClass).ToList();
        res.DialogueExports = targets.Count;
        if (targets.Count == 0) return res;

        // First pass: count how many lines this PS4 package needs, without writing.
        int need = 0;
        using (var fs = File.OpenRead(src))
        {
            var r = new BinaryReader(fs, Encoding.Latin1);
            foreach (var e in targets)
            {
                fs.Seek(e.Offset, SeekOrigin.Begin);
                Walk(r, null, e.Offset + (long)e.Size, pkg.Names, null, ref need, res);
            }
        }
        res.LinesNeeded = need;
        if (need != lines.Length && !allowMismatch) return res;

        Directory.CreateDirectory(Path.GetDirectoryName(dst));
        File.Copy(src, dst, overwrite: true);
        var patches = new List<(UpkExport e, long offset, long size)>();
        int lineIdx = 0;
        res.UnknownTypes = 0;
        using (var fin = File.OpenRead(src))
        using (var fout = new FileStream(dst, FileMode.Open, FileAccess.ReadWrite))
        {
            var r = new BinaryReader(fin, Encoding.Latin1);
            var w = new BinaryWriter(fout, Encoding.Latin1);
            fout.Seek(0, SeekOrigin.End);
            foreach (var e in targets)
            {
                fin.Seek(e.Offset, SeekOrigin.Begin);
                long start = fout.Position;
                Walk(r, w, e.Offset + (long)e.Size, pkg.Names, lines, ref lineIdx, res);
                patches.Add((e, start, fout.Position - start));
            }
            foreach (var (e, offset, size) in patches)
            {
                if (offset > int.MaxValue || size > int.MaxValue) throw new InvalidDataException("Balík je príliš veľký.");
                fout.Seek(e.SizeFieldPos, SeekOrigin.Begin); w.Write((int)size);
                fout.Seek(e.OffsetFieldPos, SeekOrigin.Begin); w.Write((int)offset);
            }
            w.Flush();
        }
        res.Written = true;
        return res;
    }

    // Walks one AkDialogueEvent property stream. With w == null it only counts lines.
    static void Walk(BinaryReader r, BinaryWriter w, long endPos, string[] names, string[] lines, ref int lineIdx, ImportResult res)
    {
        var s = r.BaseStream;
        while (s.Position < endPos)
        {
            short type = r.ReadInt16();
            w?.Write(type);
            if (type == 0) continue;
            short arrayIndex = r.ReadInt16();
            w?.Write(arrayIndex);
            switch (type)
            {
                case 2: case 16: case 4: case 3:   // Int, Int, Float, Bool
                    Copy(r, w, 4);
                    break;
                case 1:                            // Name
                    Copy(r, w, 24);
                    break;
                case 13:                           // Str (never a subtitle)
                {
                    var str = UStr.Read(r);
                    if (w != null) str.Write(w);
                    break;
                }
                case 9:                            // Array
                {
                    int nameIdx = r.ReadInt32(); w?.Write(nameIdx);
                    Copy(r, w, 4);
                    int size = r.ReadInt32();
                    int extra = r.ReadInt32();
                    long sizePos = w?.BaseStream.Position ?? 0;
                    w?.Write(size); w?.Write(extra);
                    int count = r.ReadInt32(); w?.Write(count);
                    string pname = nameIdx >= 0 && nameIdx < names.Length ? names[nameIdx] : "";
                    if (pname == "DialogueText")
                    {
                        for (int i = 0; i < count; i++)
                        {
                            var str = UStr.Read(r);
                            if (i == 0 && str.Str.Length > 0)
                            {
                                if (lines != null && lineIdx < lines.Length)
                                {
                                    str.Str = lines[lineIdx].Replace("[/n]", "\r\n");
                                    str.Unicode = true;
                                    res.Replaced++;
                                }
                                lineIdx++;
                            }
                            if (w != null) str.Write(w);
                        }
                        if (w != null)
                        {
                            long end = w.BaseStream.Position;
                            w.BaseStream.Seek(sizePos, SeekOrigin.Begin);
                            w.Write((int)(end - sizePos - 8));
                            w.BaseStream.Seek(end, SeekOrigin.Begin);
                        }
                    }
                    else
                    {
                        Copy(r, w, size - 4);
                    }
                    break;
                }
                default:
                    res.UnknownTypes++;              // same as the PC installer: skip and go on
                    break;
            }
        }
    }

    static void Copy(BinaryReader r, BinaryWriter w, int n)
    {
        if (n < 0) throw new InvalidDataException("Zlá dĺžka poľa.");
        var b = r.ReadBytes(n);
        if (b.Length != n) throw new EndOfStreamException();
        w?.Write(b);
    }
}
