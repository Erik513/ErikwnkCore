using System.Globalization;
using System.Reflection;
using System.Text;

namespace ErikwnkCore
{
    /// <summary>
    /// The error log of a program: a text file <c>errors.log</c> in <c>%AppData%\&lt;program&gt;</c>. Above 512 KB the file becomes
    /// <c>errors.old.log</c> (the one before is dropped) and a new one is started. Writing never throws.
    /// </summary>
    public static class ErrorLog
    {
        private const long SizeLimit = 512 * 1024;

        private static readonly object Gate = new object();

        /// <summary>The folder of the log; <c>%AppData%\&lt;name of the program&gt;</c> by default. Set it where the program keeps its files elsewhere.</summary>
        public static string? Folder { get; set; }

        /// <summary>The full path of the log file.</summary>
        public static string FilePath => Path.Combine(
            Folder ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Assembly.GetEntryAssembly()?.GetName().Name ?? "Program"),
            "errors.log");

        /// <summary>Appends an entry: the time, where it happened and the exception with its stack.</summary>
        /// <param name="context">What the program was doing, for example "Loading the settings".</param>
        /// <param name="error">The exception; none writes the context alone.</param>
        public static void Write(string context, Exception? error = null)
        {
            try
            {
                lock (Gate)
                {
                    string path = FilePath;
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);

                    var file = new FileInfo(path);

                    if (file.Exists && file.Length > SizeLimit)
                    {
                        string old = Path.ChangeExtension(path, ".old.log");
                        File.Delete(old);
                        File.Move(path, old);
                    }

                    var entry = new StringBuilder()
                        .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
                        .Append("  ").AppendLine(context);

                    if (error != null)
                        entry.AppendLine(error.ToString());

                    File.AppendAllText(path, entry.AppendLine().ToString(), Encoding.UTF8);
                }
            }
            catch (Exception)
            {
                // A log that cannot be written must not be a second error.
            }
        }
    }
}
