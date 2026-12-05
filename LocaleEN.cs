using Colossal;
using Game.Settings;
using System.Collections.Generic;

namespace StuckEntityCleaner
{
    /// <summary>
    /// Provides English labels and descriptions for the mod settings.
    /// </summary>
    public class LocaleEN : IDictionarySource
    {
        private readonly ModSettings m_Settings;

        /// <summary>
        /// Initializes the English localization source with the active settings instance.
        /// </summary>
        public LocaleEN(ModSettings settings)
        {
            m_Settings = settings;
        }

        /// <summary>
        /// Builds the English localization entries for settings labels and descriptions.
        /// </summary>
        public IEnumerable<KeyValuePair<string, string>> ReadEntries(
            IList<IDictionaryEntryError> errors,
            Dictionary<string, int> indexCounts)
        {
            return new Dictionary<string, string>
            {
                { m_Settings.GetSettingsLocaleID(), "Stuck Entity Cleaner" },
                { m_Settings.GetOptionTabLocaleID(ModSettings.kSection), "Main" },
                { m_Settings.GetOptionGroupLocaleID(ModSettings.kGeneralGroup), "Cleaner" },
                { m_Settings.GetOptionGroupLocaleID(ModSettings.kActionsGroup), "Actions" },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.EnableCleaner)), "Enable cleaner" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.EnableCleaner)), "Enable or disable automatic stuck-entity cleanup." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.CleanVehicles)), "Clean vehicles" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.CleanVehicles)), "Allow cleanup of stuck vehicles." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.CleanHearses)), "Clean hearses" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.CleanHearses)), "Allow cleanup of stuck hearses." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.CleanCitizens)), "Clean citizens" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.CleanCitizens)), "Allow cleanup of stuck citizens." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.DebugLogs)), "Enable debug logs" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.DebugLogs)), "Write stuck-entity detection, settings, and cleanup details to the mod log. Find it at %USERPROFILE%/AppData/LocalLow/Colossal Order/Cities Skylines II/Logs/StuckEntityCleaner.Mod.log; the game's Player.log is in the same folder." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.CleanNow)), "Clean now" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.CleanNow)), "Immediately request a cleanup pass." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.DumpSelectedObject)), "DEBUG - Export selected object" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.DumpSelectedObject)), "Enable Debug logs, select an object in the city, then click this button to export its prefab, components, and trailer relationships to a text file on your Desktop." },
            };
        }

        /// <summary>
        /// Releases resources when the localization source is unloaded.
        /// </summary>
        public void Unload()
        {
        }
    }
}
