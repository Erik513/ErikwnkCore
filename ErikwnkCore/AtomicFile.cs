using System.Text;

namespace ErikwnkCore
{
    /// <summary>
    /// Writes a file so that a crash or a full disk in the middle never leaves half a file: the content goes to a temporary file next to it, which then
    /// takes the place of the old one in one step. The old file stays whole when the writing fails. One writer at a time per file.
    /// </summary>
    public static class AtomicFile
    {
        private static readonly Encoding DefaultEncoding = new UTF8Encoding(false);

        /// <summary>Writes the text (UTF-8 without a byte order mark unless <paramref name="encoding"/> says otherwise). The folder is made when it is missing.</summary>
        /// <exception cref="IOException">The file could not be written; it is as it was.</exception>
        public static void WriteAllText(string path, string text, Encoding? encoding = null)
        {
            WriteAllBytes(path, (encoding ?? DefaultEncoding).GetBytes(text));
        }

        /// <summary>Writes the lines, each ended by a line break.</summary>
        public static void WriteAllLines(string path, IEnumerable<string> lines, Encoding? encoding = null)
        {
            var text = new StringBuilder();

            foreach (string line in lines)
                text.Append(line).Append(Environment.NewLine);

            WriteAllText(path, text.ToString(), encoding);
        }

        /// <summary>Writes the bytes.</summary>
        public static void WriteAllBytes(string path, byte[] bytes)
        {
            string full = Path.GetFullPath(path);
            string? folder = Path.GetDirectoryName(full);

            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);

            string temporary = full + ".tmp";

            try
            {
                File.WriteAllBytes(temporary, bytes);

                if (File.Exists(full))
                    File.Replace(temporary, full, null);
                else
                    File.Move(temporary, full);
            }
            catch
            {
                try
                {
                    File.Delete(temporary);
                }
                catch (Exception)
                {
                    // Nothing more to do; the next write starts over with the file.
                }

                throw;
            }
        }

        /// <summary>
        /// Copies a file that could not be read (broken content) to <c>&lt;file&gt;.damaged</c> before anything writes over it, so that the user can
        /// still get at it. An earlier copy is replaced. Never throws.
        /// </summary>
        /// <returns>The path of the copy; null when there was nothing to copy or it failed.</returns>
        public static string? KeepDamaged(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;

                string copy = path + ".damaged";
                File.Copy(path, copy, true);

                return copy;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
