using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Prismstrap.Models
{
    public enum CheckStatus
    {
        Ok,
        Info,
        Warning,
        Problem
    }

    /// <summary>One line of the diagnosis. <see cref="Id"/> picks the text shown to the person; <see cref="Detail"/> is the measured value.</summary>
    public sealed class CheckResult
    {
        public string Id { get; }
        public CheckStatus Status { get; }
        public string Detail { get; }

        public CheckResult(string id, CheckStatus status, string detail)
        {
            Id = id;
            Status = status;
            Detail = detail;
        }
    }

    /// <summary>What was found on the computer. Collected by the application; the checks below only read it.</summary>
    public sealed class DiagnosticSnapshot
    {
        public string AppVersion { get; set; } = "";
        public string? CommitHash { get; set; }

        public string OsDescription { get; set; } = "";
        public int OsBuild { get; set; }
        public bool Is64BitOs { get; set; } = true;
        public bool IsServerEdition { get; set; }

        public string RuntimeDescription { get; set; } = "";
        public string? WebView2Version { get; set; }

        public string? InstallDrive { get; set; }
        public long? FreeBytes { get; set; }

        public bool RobloxInstalled { get; set; }
        public string? RobloxVersion { get; set; }

        public string? GraphicsAdapters { get; set; }

        /// <summary>Null when it was not tested.</summary>
        public bool? RobloxReachable { get; set; }
        public string? ConnectionError { get; set; }
    }

    /// <summary>Who the person is, so that none of it ends up in a report that is pasted into a public issue.</summary>
    public sealed class SanitizeContext
    {
        public string? UserName { get; set; }
        public string? UserProfilePath { get; set; }
        public string? MachineName { get; set; }
    }

    /// <summary>
    /// The checks behind the diagnosis page and the report that can be copied from it. No dependency on the rest of the
    /// application, so it can be unit tested on its own.
    /// </summary>
    public static class DiagnosticChecks
    {
        public const long LowDiskBytes = 3L * 1024 * 1024 * 1024;
        public const long CriticalDiskBytes = 1L * 1024 * 1024 * 1024;

        // the oldest Windows 10 build number (version 1507)
        public const int MinimumWindowsBuild = 10240;

        public static readonly IReadOnlyList<string> CheckIds = new[] { "Os", "Architecture", "Runtime", "WebView2", "Disk", "Roblox", "Graphics", "Connection" };

        /// <summary>The names used in the report, which is always in English so that anyone helping can read it.</summary>
        public static readonly IReadOnlyDictionary<string, string> EnglishTitles = new Dictionary<string, string>
        {
            ["Os"] = "Operating system",
            ["Architecture"] = "64-bit Windows",
            ["Runtime"] = ".NET runtime",
            ["WebView2"] = "WebView2 runtime",
            ["Disk"] = "Free disk space",
            ["Roblox"] = "Roblox installation",
            ["Graphics"] = "Graphics adapter",
            ["Connection"] = "Roblox servers"
        };

        // adapters that render in software or through a remote session: Roblox may not start, or run very slowly, on them
        private static readonly string[] SoftwareAdapters =
        {
            "Basic Render", "Basic Display", "Remote Display", "Hyper-V Video", "Microsoft Remote", "RDP", "Parsec", "VMware SVGA", "VirtualBox Graphics", "QXL"
        };

        public static IReadOnlyList<CheckResult> Evaluate(DiagnosticSnapshot s)
        {
            var results = new List<CheckResult>();

            // operating system
            string os = String.IsNullOrWhiteSpace(s.OsDescription) ? "Windows" : s.OsDescription;
            string osDetail = $"{os} (build {s.OsBuild.ToString(CultureInfo.InvariantCulture)})";

            if (s.OsBuild > 0 && s.OsBuild < MinimumWindowsBuild)
                results.Add(new CheckResult("Os", CheckStatus.Problem, osDetail));
            else if (s.IsServerEdition)
                results.Add(new CheckResult("Os", CheckStatus.Warning, osDetail));
            else
                results.Add(new CheckResult("Os", CheckStatus.Ok, osDetail));

            results.Add(new CheckResult("Architecture", s.Is64BitOs ? CheckStatus.Ok : CheckStatus.Problem, s.Is64BitOs ? "64-bit" : "32-bit"));

            results.Add(new CheckResult("Runtime", CheckStatus.Ok, s.RuntimeDescription));

            results.Add(String.IsNullOrWhiteSpace(s.WebView2Version)
                ? new CheckResult("WebView2", CheckStatus.Warning, "not found")
                : new CheckResult("WebView2", CheckStatus.Ok, s.WebView2Version!));

            // disk
            if (s.FreeBytes is not long free)
            {
                results.Add(new CheckResult("Disk", CheckStatus.Info, "unknown"));
            }
            else
            {
                string drive = String.IsNullOrEmpty(s.InstallDrive) ? "" : $" on {s.InstallDrive}";
                string detail = $"{CacheCleaner.FormatSize(free, CultureInfo.InvariantCulture)} free{drive}";

                results.Add(new CheckResult("Disk", free < CriticalDiskBytes ? CheckStatus.Problem : free < LowDiskBytes ? CheckStatus.Warning : CheckStatus.Ok, detail));
            }

            results.Add(s.RobloxInstalled
                ? new CheckResult("Roblox", CheckStatus.Ok, String.IsNullOrWhiteSpace(s.RobloxVersion) ? "installed" : s.RobloxVersion!)
                : new CheckResult("Roblox", CheckStatus.Info, "not installed yet"));

            // graphics
            if (String.IsNullOrWhiteSpace(s.GraphicsAdapters))
            {
                results.Add(new CheckResult("Graphics", CheckStatus.Info, "unknown"));
            }
            else
            {
                bool software = SoftwareAdapters.Any(name => s.GraphicsAdapters!.Contains(name, StringComparison.OrdinalIgnoreCase));

                results.Add(new CheckResult("Graphics", software ? CheckStatus.Warning : CheckStatus.Ok, s.GraphicsAdapters!));
            }

            results.Add(s.RobloxReachable switch
            {
                true => new CheckResult("Connection", CheckStatus.Ok, "reachable"),
                false => new CheckResult("Connection", CheckStatus.Problem, String.IsNullOrWhiteSpace(s.ConnectionError) ? "not reachable" : s.ConnectionError!),
                _ => new CheckResult("Connection", CheckStatus.Info, "not tested")
            });

            return results;
        }

        public static CheckStatus Worst(IEnumerable<CheckResult> results) =>
            results.Select(r => r.Status).DefaultIfEmpty(CheckStatus.Ok).Max();

        private static readonly Regex Cookie = new(@"_\|WARNING:-DO-NOT-SHARE-THIS[^\s""']*|\.ROBLOSECURITY\s*[=:]\s*\S+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Authorization = new(@"Authorization\s*[=:]\s*(?:(?:Bearer|Basic|Token)\s+)?\S+|(?:Bearer|Basic)\s+[A-Za-z0-9._~+/=-]{8,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Email = new(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)+", RegexOptions.CultureInvariant);
        private static readonly Regex Ipv4 = new(@"(?<![\d.])(?:\d{1,3}\.){3}\d{1,3}(?![\d.])", RegexOptions.CultureInvariant);
        private static readonly Regex Ipv6 = new(@"(?<![0-9A-Fa-f:])(?:[0-9A-Fa-f]{1,4}:){3,7}[0-9A-Fa-f]{1,4}(?![0-9A-Fa-f:])", RegexOptions.CultureInvariant);
        private static readonly Regex UserId = new(@"(user\s?id|userid|account\s?id)(\W{1,3})\d{3,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex LongToken = new(@"(?<![A-Za-z0-9_-])[A-Za-z0-9_-]{40,}(?![A-Za-z0-9_-])", RegexOptions.CultureInvariant);

        /// <summary>
        /// Removes what could identify the person or give access to their account from a piece of text: the Windows user name,
        /// profile folder and computer name, session cookies, authorization headers, addresses, emails, account numbers and
        /// anything that looks like a long key.
        /// </summary>
        public static string Sanitize(string? text, SanitizeContext? context = null)
        {
            if (String.IsNullOrEmpty(text))
                return "";

            string result = text;

            // credentials first, so nothing below can leave half of one behind
            result = Cookie.Replace(result, "<cookie removed>");
            result = Authorization.Replace(result, "<credential removed>");

            if (context is not null)
            {
                if (!String.IsNullOrWhiteSpace(context.UserProfilePath))
                    result = Regex.Replace(result, Regex.Escape(context.UserProfilePath.TrimEnd('\\', '/')), "%USERPROFILE%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

                // the computer name goes first: it can contain the user name ("MARIA-PC")
                result = ReplaceWord(result, context.MachineName, "<computer>");
                result = ReplaceWord(result, context.UserName, "<user>");
            }

            result = Email.Replace(result, "<email>");
            result = UserId.Replace(result, "$1$2<id>");
            result = Ipv6.Replace(result, "<ip>");
            result = Ipv4.Replace(result, "<ip>");
            result = LongToken.Replace(result, "<key>");

            return result;
        }

        // a short name is not replaced: "ab" would also match inside unrelated words
        private static string ReplaceWord(string text, string? word, string replacement)
        {
            if (String.IsNullOrWhiteSpace(word) || word.Trim().Length < 3)
                return text;

            return Regex.Replace(text, $@"(?<![A-Za-z0-9]){Regex.Escape(word.Trim())}(?![A-Za-z0-9])", replacement, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        /// <summary>Keeps the last lines of a log, the part that says what just went wrong.</summary>
        public static string Tail(string? text, int maxLines)
        {
            if (String.IsNullOrEmpty(text) || maxLines <= 0)
                return "";

            // the newline that ends the last line does not start another one
            var lines = text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');

            return String.Join("\n", lines.Skip(Math.Max(0, lines.Length - maxLines)));
        }

        /// <summary>The text the person can copy into a bug report. Everything in it has been through <see cref="Sanitize"/>.</summary>
        public static string BuildReport(DiagnosticSnapshot snapshot, IReadOnlyList<CheckResult> results, string? settingsSummary, string? logTail, SanitizeContext? context, DateTime? now = null)
        {
            var builder = new StringBuilder();
            var timestamp = (now ?? DateTime.UtcNow).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

            builder.AppendLine("Prismstrap diagnostic report");
            builder.AppendLine($"Generated: {timestamp} UTC");
            builder.AppendLine($"Prismstrap {snapshot.AppVersion}" + (String.IsNullOrWhiteSpace(snapshot.CommitHash) ? "" : $" ({snapshot.CommitHash})"));
            builder.AppendLine();
            builder.AppendLine("== Checks ==");

            foreach (var result in results)
            {
                string tag = result.Status switch
                {
                    CheckStatus.Ok => "OK",
                    CheckStatus.Info => "INFO",
                    CheckStatus.Warning => "WARN",
                    _ => "PROBLEM"
                };

                string title = EnglishTitles.TryGetValue(result.Id, out string? known) ? known : result.Id;

                // the measured values are ours (versions, sizes, adapter names); only an error message from the network can carry more
                string detail = result.Id == "Connection" ? Sanitize(result.Detail, context) : result.Detail;

                builder.AppendLine($"[{tag}] {title}: {detail}");
            }

            if (!String.IsNullOrWhiteSpace(settingsSummary))
            {
                builder.AppendLine();
                builder.AppendLine("== Settings ==");
                builder.AppendLine(Sanitize(settingsSummary, context));
            }

            if (!String.IsNullOrWhiteSpace(logTail))
            {
                builder.AppendLine();
                builder.AppendLine("== Recent log (personal data removed) ==");
                builder.AppendLine(Sanitize(logTail, context));
            }

            builder.AppendLine();
            builder.AppendLine("No cookies, passwords or account details are included.");

            return builder.ToString();
        }
    }
}
