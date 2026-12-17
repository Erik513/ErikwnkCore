namespace ErikwnkCore.Tests;

public class ErrorLogTests
{
    [Fact]
    public void Write_AppendsContextAndException_AndStartsANewFileAboveTheLimit()
    {
        string folder = Path.Combine(Path.GetTempPath(), "ErikwnkCore-log-" + Guid.NewGuid().ToString("N"));
        string? before = ErrorLog.Folder;

        try
        {
            ErrorLog.Folder = folder;
            ErrorLog.Write("first", new InvalidOperationException("broken"));

            string text = File.ReadAllText(ErrorLog.FilePath);
            Assert.Contains("first", text);
            Assert.Contains("broken", text);

            File.WriteAllText(ErrorLog.FilePath, new string('x', 600 * 1024));
            ErrorLog.Write("second");

            Assert.True(new FileInfo(ErrorLog.FilePath).Length < 1000);
            Assert.True(File.Exists(Path.Combine(folder, "errors.old.log")));
        }
        finally
        {
            ErrorLog.Folder = before;

            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Write_DoesNotThrow_WhereTheFileCannotBeWritten()
    {
        string? before = ErrorLog.Folder;

        try
        {
            ErrorLog.Folder = "?:\\nowhere";
            ErrorLog.Write("lost");
        }
        finally
        {
            ErrorLog.Folder = before;
        }
    }
}
