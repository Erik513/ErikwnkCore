using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace ErikwnkCore
{
    /// <summary>The setting that changed (<see cref="SettingsFile.Changed"/>).</summary>
    public sealed class SettingChangedEventArgs : EventArgs
    {
        /// <summary>The setting <paramref name="key"/> changed.</summary>
        public SettingChangedEventArgs(string key)
        {
            Key = key;
        }

        /// <summary>The key of the setting.</summary>
        public string Key { get; }
    }

    /// <summary>
    /// The settings of a program in a text file of <c>key=value</c> lines (<c>key[]=value</c> for a list): typed reading with a default, writing through
    /// <see cref="AtomicFile"/>, keys the program does not know are kept when it saves, a missing or damaged file gives the defaults (a damaged one is
    /// copied to <c>.damaged</c> first). <see cref="InAppData"/> gives one shared object per file, so every window of a program sees the same settings and
    /// <see cref="Changed"/> tells them what another one changed. Safe to use from several threads.
    /// </summary>
    public sealed class SettingsFile
    {
        private static readonly ConcurrentDictionary<string, SettingsFile> Shared =
            new ConcurrentDictionary<string, SettingsFile>(StringComparer.OrdinalIgnoreCase);

        private readonly object _gate = new object();
        private readonly List<string> _order = new List<string>();
        private readonly Dictionary<string, List<string>> _values = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly HashSet<string> _lists = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _removed = new HashSet<string>(StringComparer.Ordinal);
        private bool _dirty;
        private bool _unread;

        /// <summary>A settings file at this path; read at once.</summary>
        public SettingsFile(string path)
        {
            Path = System.IO.Path.GetFullPath(path);
            Reload();
        }

        /// <summary>
        /// The settings of the program in <c>%AppData%\&lt;program&gt;\&lt;name&gt;.ini</c>; the same object each time for the same file. A name that ends
        /// in <c>.ini</c>, <c>.txt</c>, <c>.cfg</c>, <c>.conf</c>, <c>.dat</c> or <c>.settings</c> is taken as the whole file name (for a file a program has already).
        /// </summary>
        public static SettingsFile InAppData(string name = "settings")
        {
            string extension = System.IO.Path.GetExtension(name).ToLowerInvariant();
            bool whole = extension is ".ini" or ".txt" or ".cfg" or ".conf" or ".dat" or ".settings";
            string path = System.IO.Path.Combine(AppData.Folder(create: false), whole ? name : name + ".ini");

            return Shared.GetOrAdd(System.IO.Path.GetFullPath(path), full => new SettingsFile(full));
        }

        /// <summary>The path of the file.</summary>
        public string Path { get; }

        /// <summary>When true every change is saved at once (the default is to save when the program says <see cref="Save"/>).</summary>
        public bool AutoSave { get; set; }

        /// <summary>Raised after a setting was changed or removed (not by reading); on the thread that changed it.</summary>
        public event EventHandler<SettingChangedEventArgs>? Changed;

        /// <summary>The keys that are there, in the order of the file.</summary>
        public IReadOnlyList<string> Keys
        {
            get
            {
                lock (_gate)
                    return _order.ToArray();
            }
        }

        /// <summary>Whether the key is there.</summary>
        public bool Contains(string key)
        {
            lock (_gate)
                return _values.ContainsKey(key);
        }

        /// <summary>
        /// The value, or <paramref name="defaultValue"/> when the key is missing or its text does not fit the type. Types: text, numbers, bool,
        /// enums, <see cref="DateTime"/>, <see cref="TimeSpan"/>, <see cref="Guid"/> (always read and written culture-independent).
        /// </summary>
        public T Get<T>(string key, T defaultValue)
        {
            string? text;

            lock (_gate)
                text = _values.TryGetValue(key, out List<string>? list) && list.Count > 0 ? list[0] : null;

            if (text == null)
                return defaultValue;

            return TryParse(text, out T value) ? value : defaultValue;
        }

        /// <summary>Sets the value; raises <see cref="Changed"/> when it is another one than before.</summary>
        public void Set<T>(string key, T value)
        {
            Replace(key, new List<string> { Format(value) });
        }

        /// <summary>The list (empty when there is none); each entry is a text.</summary>
        public IReadOnlyList<string> GetList(string key)
        {
            lock (_gate)
                return _values.TryGetValue(key, out List<string>? list) ? list.ToArray() : Array.Empty<string>();
        }

        /// <summary>Sets a list of texts (it may hold any text, also with line breaks).</summary>
        public void SetList(string key, IEnumerable<string> items)
        {
            Replace(key, items.ToList(), isList: true);
        }

        /// <summary>Removes a setting.</summary>
        public void Remove(string key)
        {
            bool changed;

            lock (_gate)
            {
                changed = _values.Remove(key);
                _order.Remove(key);
                _removed.Add(key);
                _dirty |= changed;
            }

            if (changed)
                AfterChange(key);
        }

        private void Replace(string key, List<string> values, bool isList = false)
        {
            // Such a key would be another one, a comment or a broken line when the file is read again.
            if (string.IsNullOrEmpty(key) || key[0] == '#' || key.IndexOfAny(new[] { '=', '\r', '\n' }) >= 0 || key.EndsWith("[]", StringComparison.Ordinal))
                throw new ArgumentException("A key is not empty, does not start with #, does not end in [] and holds no = or line break.", nameof(key));

            bool changed;

            lock (_gate)
            {
                bool had = _values.TryGetValue(key, out List<string>? old);
                changed = !had || !old!.SequenceEqual(values) || _lists.Contains(key) != isList;

                if (!had)
                    _order.Add(key);

                _values[key] = values;
                _removed.Remove(key);

                if (isList)
                    _lists.Add(key);
                else
                    _lists.Remove(key);

                _dirty |= changed;
            }

            if (changed)
                AfterChange(key);
        }

        private void AfterChange(string key)
        {
            if (AutoSave)
                Save();

            Changed?.Invoke(this, new SettingChangedEventArgs(key));
        }

        /// <summary>
        /// Reads the file again (what was changed and not saved is gone). A damaged file is copied to <c>.damaged</c>; its readable lines count.
        /// A file that cannot be read at the moment (locked by another program) is read again before the next <see cref="Save"/>, which never writes
        /// over what it could not read.
        /// </summary>
        public void Reload()
        {
            lock (_gate)
            {
                _values.Clear();
                _order.Clear();
                _lists.Clear();
                _removed.Clear();
                _dirty = false;
                _unread = false;

                if (!File.Exists(Path))
                    return;

                string[]? lines = TryReadLines();

                if (lines == null)
                {
                    _unread = true;

                    return;
                }

                Parse(lines, _values, _order, _lists);
            }
        }

        // The lines of the file; null when it cannot be read. A lock of a moment (a virus scanner) gets two more tries.
        private string[]? TryReadLines()
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    return File.ReadAllLines(Path, Encoding.UTF8);
                }
                catch (IOException)
                {
                    Thread.Sleep(30);
                }
                catch (UnauthorizedAccessException)
                {
                    return null;
                }
            }

            return null;
        }

        private void Parse(string[] lines, Dictionary<string, List<string>> values, List<string> order, HashSet<string> lists)
        {
            int wrong = 0;

            foreach (string line in lines)
            {
                if (line.Length == 0 || line[0] == '#')
                    continue;

                int equals = line.IndexOf('=');

                // "key[]" alone is a list without entries.
                bool emptyList = equals < 0 && line.Length > 2 && line.EndsWith("[]", StringComparison.Ordinal);

                if (equals <= 0 && !emptyList)
                {
                    wrong++;
                    continue;
                }

                string key = emptyList ? line : line.Substring(0, equals);
                bool isList = key.EndsWith("[]", StringComparison.Ordinal);

                if (isList)
                    key = key.Substring(0, key.Length - 2);

                if (!values.TryGetValue(key, out List<string>? list))
                {
                    list = new List<string>();
                    values[key] = list;
                    order.Add(key);
                }

                if (isList)
                    lists.Add(key);

                if (!emptyList)
                    list.Add(Unescape(line.Substring(equals + 1)));
            }

            // Lines that are no setting: the next save would drop them; keep the file for the user.
            if (wrong > 0)
                AtomicFile.KeepDamaged(Path);
        }

        // The file could not be read when it was opened: read it now, so that what the program did not set stays.
        private bool TakeOverUnread()
        {
            if (!_unread)
                return true;

            if (File.Exists(Path))
            {
                string[]? lines = TryReadLines();

                if (lines == null)
                    return false;

                var values = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                var order = new List<string>();
                var lists = new HashSet<string>(StringComparer.Ordinal);
                Parse(lines, values, order, lists);

                foreach (string key in order)
                {
                    if (_values.ContainsKey(key) || _removed.Contains(key))
                        continue;

                    _values[key] = values[key];
                    _order.Add(key);

                    if (lists.Contains(key))
                        _lists.Add(key);
                }
            }

            _unread = false;

            return true;
        }

        /// <summary>Writes the settings (when something changed) through <see cref="AtomicFile"/>. Does not throw: false when the file could not be written.</summary>
        public bool Save()
        {
            lock (_gate)
            {
                if (!_dirty && File.Exists(Path))
                    return true;

                if (!TakeOverUnread())
                    return false;

                var lines = new List<string>();

                foreach (string key in _order)
                {
                    List<string> values = _values[key];
                    bool isList = _lists.Contains(key);

                    if (isList && values.Count == 0)
                        lines.Add(key + "[]");

                    foreach (string value in values)
                        lines.Add(key + (isList ? "[]=" : "=") + Escape(value));
                }

                try
                {
                    AtomicFile.WriteAllLines(Path, lines);
                    _dirty = false;

                    return true;
                }
                catch (Exception error)
                {
                    ErrorLog.Write("Saving the settings " + Path, error);

                    return false;
                }
            }
        }

        // A value is one line: backslash and line breaks are written as \\, \n and \r.
        private static string Escape(string value)
        {
            return value.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r");
        }

        private static string Unescape(string text)
        {
            if (text.IndexOf('\\') < 0)
                return text;

            var result = new StringBuilder();

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (c == '\\' && i + 1 < text.Length)
                {
                    char next = text[++i];
                    result.Append(next == 'n' ? '\n' : next == 'r' ? '\r' : next);
                }
                else
                {
                    result.Append(c);
                }
            }

            return result.ToString();
        }

        private static string Format<T>(T value)
        {
            if (value == null)
                return "";

            if (value is DateTime date)
                return date.ToString("o", CultureInfo.InvariantCulture);

            if (value is bool flag)
                return flag ? "true" : "false";

            // Numbers and the like in a row: "1280;720". (Texts may hold a semicolon themselves: SetList is for them.)
            if (value is Array array)
            {
                if (array.GetType().GetElementType() == typeof(string))
                    throw new ArgumentException("A list of texts is set with SetList.", nameof(value));

                return string.Join(";", array.Cast<object>().Select(Format<object>));
            }

            // ("R": on .NET Framework a double would otherwise lose its last digits.)
            if (value is double number)
                return number.ToString("R", CultureInfo.InvariantCulture);

            if (value is float single)
                return single.ToString("R", CultureInfo.InvariantCulture);

            if (value is IFormattable formattable && !(value is Enum))
                return formattable.ToString(null, CultureInfo.InvariantCulture);

            return value.ToString() ?? "";
        }

        private static bool TryParse<T>(string text, out T value)
        {
            if (TryParse(typeof(T), text, out object? result))
            {
                value = (T)result!;

                return true;
            }

            value = default!;

            return false;
        }

        private static bool TryParse(Type wanted, string text, out object? result)
        {
            Type type = Nullable.GetUnderlyingType(wanted) ?? wanted;
            result = null;

            try
            {
                if (type == typeof(string))
                    result = text;
                else if (type.IsArray && type.GetElementType() != typeof(string))
                    result = ParseArray(type.GetElementType()!, text);
                else if (type == typeof(bool))
                    result = text == "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase) ? true
                        : text == "0" || text.Equals("false", StringComparison.OrdinalIgnoreCase) ? false : (object?)null;
                else if (type.IsEnum)
                    result = Enum.IsDefined(type, Enum.Parse(type, text, true)) || type.IsDefined(typeof(FlagsAttribute), false) ? Enum.Parse(type, text, true) : null;
                else if (type == typeof(DateTime))
                    result = DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                else if (type == typeof(TimeSpan))
                    result = TimeSpan.Parse(text, CultureInfo.InvariantCulture);
                else if (type == typeof(Guid))
                    result = Guid.Parse(text);
                else
                    result = Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                result = null;
            }

            return result != null;
        }

        // All parts have to be readable; else the whole row counts as not there (the default is taken).
        private static Array? ParseArray(Type element, string text)
        {
            string[] parts = text.Length == 0 ? new string[0] : text.Split(';');
            Array array = Array.CreateInstance(element, parts.Length);

            for (int i = 0; i < parts.Length; i++)
            {
                if (!TryParse(element, parts[i].Trim(), out object? item))
                    return null;

                array.SetValue(item, i);
            }

            return array;
        }
    }
}
