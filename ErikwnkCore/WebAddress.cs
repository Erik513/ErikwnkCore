using System.Text.RegularExpressions;

namespace ErikwnkCore
{
    /// <summary>A web address from the text a user typed or pasted.</summary>
    public static class WebAddress
    {
        private static readonly Regex Scheme = new Regex(@"^([A-Za-z][A-Za-z0-9+.\-]*):", RegexOptions.Compiled);
        private static readonly Regex DrivePath = new Regex(@"^[A-Za-z]:[\\/]", RegexOptions.Compiled);

        /// <summary>
        /// Makes an address of what was typed: "example.com/page" becomes "https://example.com/page". Text that is no address gives false: it is
        /// empty, has spaces inside, is a file path (<c>C:\...</c>, <c>\\server\...</c>), has no host, a host without a dot (except <c>localhost</c> and numeric
        /// addresses), or a scheme that is not allowed.
        /// </summary>
        /// <param name="text">What the user typed; spaces at the ends are ignored.</param>
        /// <param name="address">The complete address (<see cref="Uri.AbsoluteUri"/>); empty when the text is no address.</param>
        /// <param name="allowedSchemes">The schemes that count ("http", "https" by default; add "mailto", "ftp", "file" where a program wants them).</param>
        public static bool TryNormalize(string? text, out string address, params string[] allowedSchemes)
        {
            address = "";
            string typed = (text ?? "").Trim();

            if (typed.Length == 0 || typed.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) || typed.StartsWith("\\\\", StringComparison.Ordinal) || DrivePath.IsMatch(typed))
                return false;

            string[] allowed = allowedSchemes.Length == 0 ? new[] { "http", "https" } : allowedSchemes;
            Match scheme = Scheme.Match(typed);
            bool hasScheme = scheme.Success && (typed.Length > scheme.Length && (typed[scheme.Length] == '/' || !typed.Substring(scheme.Length).Take(1).All(char.IsDigit)));

            // (A mail address may start with a digit, which would else read as a port.)
            hasScheme |= typed.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);

            // "host:8080" is a host with a port, not a scheme.
            if (hasScheme && !typed.Contains("://") && !allowed.Contains(scheme.Groups[1].Value, StringComparer.OrdinalIgnoreCase)
                && Regex.IsMatch(typed, @"^[^:/]+:\d+(/|$)"))
            {
                hasScheme = false;
            }

            string candidate = hasScheme ? typed : "https://" + typed;

            if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri) || !allowed.Contains(uri.Scheme, StringComparer.OrdinalIgnoreCase))
                return false;

            // "john@example.com" without a scheme is a mail address, not a web page with a user name.
            if (!hasScheme && uri.UserInfo.Length > 0)
                return false;

            if (uri.Scheme == "mailto")
            {
                address = uri.AbsoluteUri;

                return address.IndexOf('@') > 7 && address.IndexOf('@') < address.Length - 1;
            }

            if (uri.Scheme == "file")
            {
                address = uri.AbsoluteUri;

                return true;
            }

            if (!IsHost(uri))
                return false;

            address = uri.AbsoluteUri;

            return true;
        }

        private static bool IsHost(Uri uri)
        {
            string host = uri.DnsSafeHost;

            if (host.Length == 0 || Uri.CheckHostName(host) == UriHostNameType.Unknown)
                return false;

            if (uri.HostNameType == UriHostNameType.IPv4 || uri.HostNameType == UriHostNameType.IPv6
                || host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            int dot = host.LastIndexOf('.');

            return dot > 0 && host.Length - dot - 1 >= 2 && !host.EndsWith(".", StringComparison.Ordinal);
        }
    }
}
