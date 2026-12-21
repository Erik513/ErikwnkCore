using System.Reflection;
using System.Runtime.InteropServices;

namespace ErikwnkCore
{
    /// <summary>Where a program keeps its files: <c>%AppData%\&lt;name of the program&gt;</c>, the name taken from the entry assembly.</summary>
    public static class AppData
    {
        /// <summary>Replaces <c>%AppData%</c> (the seam of tests, or a portable program). Null: the folder of the user.</summary>
        public static string? Root { get; set; }

        /// <summary>The name of the program: the name of the entry assembly ("Program" where there is none).</summary>
        public static string ProgramName => Assembly.GetEntryAssembly()?.GetName().Name ?? "Program";

        /// <summary>
        /// The folder of the program, or a folder of its own below it. It is made when it is missing (a folder that cannot be made is
        /// still returned: the writing then fails where the program can handle it).
        /// </summary>
        /// <param name="subFolder">A folder below the one of the program ("Cache"); none gives the folder of the program.</param>
        /// <param name="create">False to only work the path out.</param>
        public static string Folder(string? subFolder = null, bool create = true)
        {
            string root = Root ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string folder = Path.Combine(root, ProgramName);

            if (!string.IsNullOrEmpty(subFolder))
                folder = Path.Combine(folder, subFolder);

            if (create)
            {
                try
                {
                    Directory.CreateDirectory(folder);
                }
                catch (Exception)
                {
                    // The caller's write fails with the real reason.
                }
            }

            return folder;
        }
    }

    /// <summary>Folders of the user that the system names, such as Downloads.</summary>
    public static class KnownFolders
    {
        private static readonly Guid DownloadsId = new Guid("374DE290-123F-4565-9164-39C4925E467B");

        /// <summary>The Downloads folder of the user (also where the user moved it); <c>%USERPROFILE%\Downloads</c> when the system does not say.</summary>
        public static string Downloads
        {
            get
            {
                try
                {
                    IntPtr path;

                    if (SHGetKnownFolderPath(DownloadsId, 0, IntPtr.Zero, out path) == 0)
                    {
                        try
                        {
                            string? text = Marshal.PtrToStringUni(path);

                            if (!string.IsNullOrEmpty(text))
                                return text!;
                        }
                        finally
                        {
                            Marshal.FreeCoTaskMem(path);
                        }
                    }
                }
                catch (Exception)
                {
                    // Not on Windows or the call is not there: the usual place.
                }

                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            }
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath(
            [MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);
    }
}
