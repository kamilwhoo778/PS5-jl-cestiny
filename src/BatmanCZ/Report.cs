namespace BatmanCZ;

/// <summary>Writes every line to the console and to report.txt.</summary>
sealed class Report : IDisposable
{
    readonly StreamWriter file;

    public Report(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        file = new StreamWriter(path, append: false, new System.Text.UTF8Encoding(true)) { AutoFlush = true };
        Line($"PS5 jl češtiny {typeof(Report).Assembly.GetName().Version} | {DateTime.Now:yyyy-MM-dd HH:mm}");
    }

    public void Line(string s = "")
    {
        Console.WriteLine(s);
        file.WriteLine(s);
    }

    public void Head(string s)
    {
        Line();
        Line("== " + s);
    }

    public void Dispose() => file.Dispose();
}
