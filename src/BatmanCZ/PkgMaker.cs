using LibOrbisPkg.GP4;
using LibOrbisPkg.PKG;

namespace BatmanCZ;

/// <summary>
/// Builds a PS4 fake PKG (full game) from the dump, swapping in the Czech files.
/// Uses LibOrbisPkg (LGPL-3.0, github.com/maxton/LibOrbisPkg).
/// </summary>
static class PkgMaker
{
    /// <param name="files">target path inside the game ("a/b.upk") -> source file on disk</param>
    public static string Build(string contentId, IReadOnlyDictionary<string, string> files, string outDir, Report rep)
    {
        var generated = new HashSet<EntryId>(Gp4Creator.GeneratedEntries);
        var known = EntryNames.IdToName
            .Where(kv => !generated.Contains(kv.Key))
            .Select(kv => kv.Value)
            .ToHashSet(StringComparer.Ordinal);

        var project = Gp4Project.Create(VolumeType.pkg_ps4_app);
        project.volume.Package.ContentId = contentId;
        project.volume.Package.Passcode = "00000000000000000000000000000000";

        var dirs = new Dictionary<string, Dir>(StringComparer.Ordinal);
        Dir EnsureDir(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (dirs.TryGetValue(path, out var d)) return d;
            int slash = path.LastIndexOf('/');
            var parent = slash < 0 ? null : EnsureDir(path.Substring(0, slash));
            d = project.AddDir(parent, slash < 0 ? path : path.Substring(slash + 1));
            dirs[path] = d;
            return d;
        }

        int skipped = 0;
        foreach (var kv in files.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            var target = kv.Key;
            if (target.StartsWith("sce_sys/", StringComparison.Ordinal) && !known.Contains(target.Substring(8)))
            {
                skipped++;
                continue;
            }
            int slash = target.LastIndexOf('/');
            if (slash > 0) EnsureDir(target.Substring(0, slash));
            project.files.Items.Add(new Gp4File { TargetPath = target, OrigPath = kv.Value });
        }
        rep.Line($"PKG: {project.files.Items.Count} súborov, {skipped} súborov zo sce_sys vynechaných (PKG si ich vytvorí sám).");

        Directory.CreateDirectory(outDir);
        using (var gp4 = File.Create(Path.Combine(outDir, contentId + ".gp4")))
            Gp4Project.WriteTo(project, gp4);

        var props = PkgProperties.FromGp4(project, outDir);
        var pkgPath = Path.Combine(outDir, contentId + ".pkg");
        new PkgBuilder(props).Write(pkgPath, s => Console.WriteLine("  " + s));
        return pkgPath;
    }
}
