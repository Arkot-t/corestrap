using Prismstrap.Enums.FlagPresets;

namespace Prismstrap
{
    public class FastFlagManager : JsonManager<Dictionary<string, object>>
    {
        private Dictionary<string, object> OriginalProp = new();

        public override string ClassName => nameof(FastFlagManager);

        public override string LOG_IDENT_CLASS => ClassName;

        public override string FileName => "ClientAppSettings.json";

        public override string FileLocation => Path.Combine(Paths.Modifications, "ClientSettings", FileName);

        public bool Changed => !OriginalProp.SequenceEqual(Prop);

        public static IReadOnlyDictionary<string, string> PresetFlags = new Dictionary<string, string>
        {
            { "Rendering.ManualFullscreen", "FFlagHandleAltEnterFullscreenManually" },
            { "Rendering.DisableScaling", "DFFlagDisableDPIScale" },
            { "Rendering.MSAA", "FIntDebugForceMSAASamples" },

            { "Rendering.TextureQuality.OverrideEnabled", "DFFlagTextureQualityOverrideEnabled" },
            { "Rendering.TextureQuality.Level", "DFIntTextureQualityOverride" },

            { "Rendering.GraphicsApi.Direct3D11", "FFlagDebugGraphicsPreferD3D11" },
            { "Rendering.GraphicsApi.Vulkan", "FFlagDebugGraphicsPreferVulkan" },
            { "Rendering.GraphicsApi.OpenGL", "FFlagDebugGraphicsPreferOpenGL" },
        };

        // the value each graphics API preset names; Default sets none of them
        public static IReadOnlyDictionary<GraphicsApi, string> GraphicsApis => new Dictionary<GraphicsApi, string>
        {
            { GraphicsApi.Default, "None" },
            { GraphicsApi.Direct3D11, "Direct3D11" },
            { GraphicsApi.Vulkan, "Vulkan" },
            { GraphicsApi.OpenGL, "OpenGL" },
        };

        /// <summary>
        /// Names that were found in the saved file but are not on Roblox's allowlist, and were therefore removed when it was loaded.
        /// </summary>
        public IReadOnlyList<string> RemovedFlags { get; private set; } = Array.Empty<string>();

        public static IReadOnlyDictionary<MSAAMode, string?> MSAAModes => new Dictionary<MSAAMode, string?>
        {
            { MSAAMode.Default, null },
            { MSAAMode.x1, "1" },
            { MSAAMode.x2, "2" },
            { MSAAMode.x4, "4" }
        };

        public static IReadOnlyDictionary<TextureQuality, string?> TextureQualityLevels => new Dictionary<TextureQuality, string?>
        {
            { TextureQuality.Default, null },
            { TextureQuality.Level0, "0" },
            { TextureQuality.Level1, "1" },
            { TextureQuality.Level2, "2" },
            { TextureQuality.Level3, "3" },
        };

        // all fflags are stored as strings
        // to delete a flag, set the value as null
        public void SetValue(string key, object? value)
        {
            const string LOG_IDENT = "FastFlagManager::SetValue";

            // closed list (POLICY.md, section 3): a flag Roblox does not allow would be ignored by the client,
            // so it is never written at all. Removing a flag is always fine.
            if (value is not null && !FastFlagAllowlist.IsAllowed(key))
            {
                App.Logger.WriteLine(LOG_IDENT, $"Refused '{key}': it is not on Roblox's FastFlag allowlist");
                return;
            }

            if (value is null)
            {
                if (Prop.ContainsKey(key))
                    App.Logger.WriteLine(LOG_IDENT, $"Deletion of '{key}' is pending");

                Prop.Remove(key);
            }
            else
            {
                if (Prop.ContainsKey(key))
                {
                    if (value.ToString() == Prop[key].ToString())
                        return;

                    App.Logger.WriteLine(LOG_IDENT, $"Changing of '{key}' from '{Prop[key]}' to '{value}' is pending");
                }
                else
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Setting of '{key}' to '{value}' is pending");
                }

                Prop[key] = value.ToString()!;
            }
        }

        // this returns null if the fflag doesn't exist
        public string? GetValue(string key)
        {
            // check if we have an updated change for it pushed first
            if (Prop.TryGetValue(key, out object? value) && value is not null)
                return value.ToString();

            return null;
        }

        public void SetPreset(string prefix, object? value)
        {
            foreach (var pair in PresetFlags.Where(x => x.Key.StartsWith(prefix)))
                SetValue(pair.Value, value);
        }

        public void SetPresetEnum(string prefix, string target, object? value)
        {
            foreach (var pair in PresetFlags.Where(x => x.Key.StartsWith(prefix)))
            {
                if (pair.Key.StartsWith($"{prefix}.{target}"))
                    SetValue(pair.Value, value);
                else
                    SetValue(pair.Value, null);
            }
        }

        public string? GetPreset(string name)
        {
            if (!PresetFlags.ContainsKey(name))
            {
                App.Logger.WriteLine("FastFlagManager::GetPreset", $"Could not find preset {name}");
                Debug.Assert(false, $"Could not find preset {name}");
                return null;
            }

            return GetValue(PresetFlags[name]);
        }

        public T GetPresetEnum<T>(IReadOnlyDictionary<T, string> mapping, string prefix, string value) where T : Enum
        {
            foreach (var pair in mapping)
            {
                if (pair.Value == "None")
                    continue;

                if (GetPreset($"{prefix}.{pair.Value}") == value)
                    return pair.Key;
            }

            return mapping.First().Key;
        }

        /// <summary>
        /// Replaces every flag with the given set, keeping only the ones on Roblox's allowlist. Used when a profile is applied.
        /// The change is kept in memory until <see cref="Save"/> is called.
        /// </summary>
        public void ReplaceAll(IReadOnlyDictionary<string, string> flags)
        {
            var (allowed, _) = FastFlagAllowlist.Filter(flags.Select(pair => new KeyValuePair<string, object>(pair.Key, pair.Value)));

            Prop = allowed;

            // the same rule Load applies: the manual Alt+Enter fullscreen stays off
            if (GetPreset("Rendering.ManualFullscreen") != "False")
                SetPreset("Rendering.ManualFullscreen", "False");
        }

        public override void Save()
        {
            // convert all flag values to strings before saving

            foreach (var pair in Prop)
                Prop[pair.Key] = pair.Value.ToString()!;

            base.Save();

            // clone the dictionary
            OriginalProp = new(Prop);
        }

        public override bool Load(bool alertFailure = true)
        {
            bool result = base.Load(alertFailure);

            RemoveDisallowedFlags();

            // clone the dictionary
            OriginalProp = new(Prop);

            if (GetPreset("Rendering.ManualFullscreen") != "False")
                SetPreset("Rendering.ManualFullscreen", "False");

            return result;
        }

        // A configuration written by another bootstrapper, or by an older version, can contain flags that Roblox ignores.
        // They are taken out of the working copy and the file, and the original is kept next to it, so nothing is lost.
        private void RemoveDisallowedFlags()
        {
            const string LOG_IDENT = "FastFlagManager::RemoveDisallowedFlags";

            var (allowed, rejected) = FastFlagAllowlist.Filter(Prop);

            if (rejected.Count == 0)
                return;

            App.Logger.WriteLine(LOG_IDENT, $"Removing {rejected.Count} flag(s) that are not on Roblox's allowlist");

            try
            {
                if (File.Exists(FileLocation))
                    File.Copy(FileLocation, Path.ChangeExtension(FileLocation, ".removed-flags.json"), true);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }

            Prop = allowed;
            RemovedFlags = rejected;

            if (File.Exists(FileLocation))
                Save();
        }
    }
}
