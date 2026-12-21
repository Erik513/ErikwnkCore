using System.Text;

namespace ErikwnkCore.Tests;

public class AtomicFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ErikwnkCore-atomic-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }

    [Fact]
    public void WriteAllText_MakesTheFolder_WritesWithoutABom_AndReplacesTheOldContent_LeavingNoTemporaryFile()
    {
        string path = Path.Combine(_folder, "sub", "settings.txt");

        AtomicFile.WriteAllText(path, "one");
        AtomicFile.WriteAllText(path, "two äö");

        Assert.Equal("two äö", File.ReadAllText(path, Encoding.UTF8));
        Assert.NotEqual(0xEF, File.ReadAllBytes(path)[0]);
        Assert.Equal(new[] { path }, Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public void WriteAllLines_EndsEveryLine()
    {
        string path = Path.Combine(_folder, "lines.txt");

        AtomicFile.WriteAllLines(path, new[] { "a", "b" });

        Assert.Equal(new[] { "a", "b" }, File.ReadAllLines(path));
    }

    [Fact]
    public void AWriteThatFails_LeavesTheOldFileWhole_AndNoTemporaryFile()
    {
        string path = Path.Combine(_folder, "kept.txt");
        AtomicFile.WriteAllText(path, "old");

        // Held by another program: the replacement fails.
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => AtomicFile.WriteAllText(path, "new"));
        }

        Assert.Equal("old", File.ReadAllText(path));
        Assert.Equal(new[] { path }, Directory.GetFiles(_folder));
    }

    [Fact]
    public void KeepDamaged_CopiesTheFile_AndSaysNothingForAMissingOne()
    {
        string path = Path.Combine(_folder, "broken.xml");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, "<unfinished");

        Assert.Null(AtomicFile.KeepDamaged(Path.Combine(_folder, "missing.xml")));

        string? copy = AtomicFile.KeepDamaged(path);

        Assert.Equal(path + ".damaged", copy);
        Assert.Equal("<unfinished", File.ReadAllText(copy!));
    }
}
