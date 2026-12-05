using System.Text.Json;

namespace Prismstrap
{
    public enum ImportSource
    {
        Bloxstrap,
        Corestrap,
        Fishstrap
    }

    /// <summary>What reading another launcher's configuration produced. Nothing has been changed yet when you hold one.</summary>
    public sealed class ImportPlan
    {
        public ImportSource Source { get; init; }

        /// <summary>True/false settings, by property name.</summary>
        public Dictionary<string, bool> Booleans { get; } = new();

        /// <summary>One of Default, Light, Dark.</summary>
        public string? Theme { get; set; }

        /// <summary>The name of the dialog style, in Prismstrap's own list.</summary>
        public string? BootstrapperStyle { get; set; }

        public string? Locale { get; set; }

        /// <summary>FastFlags that are on Roblox's allowlist, with their values as text.</summary>
        public Dictionary<string, string> Flags { get; } = new();

        /// <summary>FastFlags that were left out because Roblox ignores them.</summary>
        public List<string> SkippedFlags { get; } = new();

        /// <summary>Settings that exist in the other launcher and were left out on purpose, with the reason.</summary>
        public List<string> SkippedSettings { get; } = new();

        public int SettingCount => Booleans.Count + (Theme is null ? 0 : 1) + (BootstrapperStyle is null ? 0 : 1) + (Locale is null ? 0 : 1);

        public bool IsEmpty => SettingCount == 0 && Flags.Count == 0;
    }

    /// <summary>
    /// Reads the configuration of Bloxstrap, Corestrap or Fishstrap and decides what Prismstrap takes from it.
    /// It only reads: nothing here writes to the other launcher's folder, and it does no I/O of its own (it is given the text).
    ///
    /// Only a closed list is taken: plain on/off settings, the theme, the dialog style, the language, and FastFlags that are
    /// on Roblox's allowlist. Never taken: cookie access, analytics, anything that runs programs (custom integrations),
    /// channel and domain overrides, window manipulation, and FastFlags Roblox ignores.
    ///
    /// The other launchers store enums as numbers, and the numbers depend on the order each project declares its values in,
    /// so every number is turned into a name through that project's own order before it is looked at.
    /// </summary>
    public static class SettingsImporter
    {
        public const string SettingsFileName = "Settings.json";

        public static readonly string FlagsRelativePath = Path.Combine("Modifications", "ClientSettings", "ClientAppSettings.json");

        /// <summary>The on/off settings that exist under the same name and meaning in Prismstrap and in the three launchers.</summary>
        public static readonly IReadOnlyList<string> ImportableBooleans = new[]
        {
            "CheckForUpdates",
            "ConfirmLaunches",
            "WPFSoftwareRender",
            "EnableActivityTracking",
            "UseDiscordRichPresence",
            "HideRPCButtons",
            "ShowAccountOnRichPresence",
            "ShowServerDetails",
        };

        // declaration order of each project's BootstrapperStyle enum
        private static readonly string[] BloxstrapStyles =
        {
            "VistaDialog", "LegacyDialog2008", "LegacyDialog2011", "ProgressDialog", "ClassicFluentDialog",
            "RetiredStyle1", "FluentDialog", "FluentAeroDialog", "CustomDialog"
        };

        private static readonly string[] FishstrapStyles =
        {
            "VistaDialog", "LegacyDialog2008", "LegacyDialog2011", "ProgressDialog", "ClassicFluentDialog",
            "TwentyFiveDialog", "TerminalDialog", "RetiredStyle1", "FluentDialog", "FluentAeroDialog", "CustomDialog"
        };

        // the dialog styles Prismstrap has, and that work without extra files
        private static readonly HashSet<string> OwnStyles = new(StringComparer.Ordinal)
        {
            "VistaDialog", "LegacyDialog2008", "LegacyDialog2011", "ProgressDialog", "ClassicFluentDialog", "FluentDialog", "FluentAeroDialog"
        };

        private static readonly string[] Themes = { "Default", "Light", "Dark" };

        /// <summary>Corestrap is a fork of Bloxstrap and keeps its order; Fishstrap added values in the middle.</summary>
        public static IReadOnlyList<string> StyleOrder(ImportSource source) =>
            source == ImportSource.Fishstrap ? FishstrapStyles : BloxstrapStyles;

        public static string FolderName(ImportSource source) => source.ToString();

        /// <exception cref="JsonException">The settings text is not valid JSON.</exception>
        public static ImportPlan Plan(ImportSource source, string settingsJson, string? flagsJson, Func<string, bool> isLocaleSupported)
        {
            var plan = new ImportPlan { Source = source };

            using (var document = JsonDocument.Parse(settingsJson, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
            {
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    throw new JsonException("The settings file is not a JSON object");

                var values = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);

                foreach (var property in document.RootElement.EnumerateObject())
                    values[property.Name] = property.Value.Clone();

                foreach (string name in ImportableBooleans)
                {
                    if (values.TryGetValue(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                        plan.Booleans[name] = value.GetBoolean();
                }

                if (values.TryGetValue("Theme", out var theme))
                    plan.Theme = EnumName(theme, Themes);

                if (values.TryGetValue("BootstrapperStyle", out var style))
                {
                    string? styleName = EnumName(style, StyleOrder(source));

                    if (styleName is not null && OwnStyles.Contains(styleName))
                        plan.BootstrapperStyle = styleName;
                    else if (styleName is not null)
                        plan.SkippedSettings.Add($"BootstrapperStyle: '{styleName}' is not available in Prismstrap, or needs files that are not imported");
                }

                if (values.TryGetValue("Locale", out var locale) && locale.ValueKind == JsonValueKind.String)
                {
                    string? code = locale.GetString();

                    if (!String.IsNullOrWhiteSpace(code) && code != "nil" && isLocaleSupported(code))
                        plan.Locale = code;
                }

                // things that are left out on purpose; reported only when the other launcher actually has them set
                if (values.TryGetValue("CustomIntegrations", out var integrations) && integrations.ValueKind == JsonValueKind.Array && integrations.GetArrayLength() > 0)
                    plan.SkippedSettings.Add("CustomIntegrations: they start programs, so they are never imported; add them again by hand");

                if (values.TryGetValue("AllowCookieAccess", out var cookies) && cookies.ValueKind == JsonValueKind.True)
                    plan.SkippedSettings.Add("AllowCookieAccess: Prismstrap never touches the session cookie");
            }

            if (flagsJson is not null)
                PlanFlags(plan, flagsJson);

            return plan;
        }

        private static void PlanFlags(ImportPlan plan, string flagsJson)
        {
            try
            {
                using var document = JsonDocument.Parse(flagsJson, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });

                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    plan.SkippedSettings.Add("FastFlags: the file is not a JSON object");
                    return;
                }

                foreach (var property in document.RootElement.EnumerateObject())
                {
                    string? text = property.Value.ValueKind switch
                    {
                        JsonValueKind.String => property.Value.GetString(),
                        JsonValueKind.Number => property.Value.GetRawText(),
                        JsonValueKind.True => "True",
                        JsonValueKind.False => "False",
                        _ => null
                    };

                    if (text is null || !FastFlagAllowlist.IsAllowed(property.Name))
                        plan.SkippedFlags.Add(property.Name);
                    else
                        plan.Flags[property.Name] = text;
                }
            }
            catch (JsonException)
            {
                plan.SkippedSettings.Add("FastFlags: the file could not be read");
            }
        }

        /// <summary>A number is looked up in the project's own order; a text is taken as the name itself. Anything else is null.</summary>
        private static string? EnumName(JsonElement value, IReadOnlyList<string> order)
        {
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int index))
                return index >= 0 && index < order.Count ? order[index] : null;

            if (value.ValueKind == JsonValueKind.String)
            {
                string? name = value.GetString();
                return name is not null && order.Contains(name, StringComparer.Ordinal) ? name : null;
            }

            return null;
        }
    }
}
