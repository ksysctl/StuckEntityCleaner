using Colossal.IO.AssetDatabase;
using Game.Modding;
using Game.Settings;
using System;

namespace StuckEntityCleaner
{
    /// <summary>
    /// Stores the automatic cleanup options and exposes the manual cleanup action.
    /// </summary>
    [FileLocation(nameof(StuckEntityCleaner))]
    [SettingsUIGroupOrder(kGeneralGroup, kActionsGroup)]
    [SettingsUIShowGroupName(kGeneralGroup, kActionsGroup)]
    public class ModSettings : ModSetting
    {
        public const string kSection = "Main";
        public const string kGeneralGroup = "General";
        public const string kActionsGroup = "Actions";

        /// <summary>
        /// Initializes mod settings against the hosting mod instance.
        /// </summary>
        public ModSettings(IMod mod) : base(mod)
        {
        }

        public static Action ForceCleanRequested;
        public static Action CaptureSelectedObjectRequested;
        public static ModSettings Current { get; private set; }

        /// <summary>
        /// Sets the settings instance used by ECS systems.
        /// </summary>
        public static void SetCurrent(ModSettings settings)
        {
            Current = settings;
        }

        [SettingsUISection(kSection, kGeneralGroup)]
        public bool EnableCleaner { get; set; }

        [SettingsUISection(kSection, kGeneralGroup)]
        public bool CleanVehicles { get; set; }

        [SettingsUISection(kSection, kGeneralGroup)]
        public bool CleanHearses { get; set; }

        [SettingsUISection(kSection, kGeneralGroup)]
        public bool CleanCitizens { get; set; }

        [SettingsUISection(kSection, kGeneralGroup)]
        public bool DebugLogs { get; set; }

        [SettingsUIButton]
        [SettingsUISection(kSection, kActionsGroup)]
        public bool CleanNow
        {
            set
            {
                if (Current != null && Current.DebugLogs)
                    Mod.log.Info("Manual cleanup requested");
                // Notify the ECS system; the cleanup itself runs on the next simulation update.
                ForceClean();
            }
        }

        [SettingsUIButton]
        [SettingsUISection(kSection, kActionsGroup)]
        [SettingsUIDisableByCondition(typeof(ModSettings), nameof(IsEntityDumpDisabled))]
        public bool DumpSelectedObject
        {
            set
            {
                if (Current == null || !Current.DebugLogs)
                {
                    Mod.log.Warn("Entity diagnostic requires Debug logs to be enabled");
                }
                else if (CaptureSelectedObjectRequested != null)
                    CaptureSelectedObjectRequested.Invoke();
                else
                    Mod.log.Warn("Object diagnostic requested, but no cleanup system is registered");
            }
        }

        /// <summary>
        /// Disables the temporary entity diagnostic while debug logging is off.
        /// </summary>
        public bool IsEntityDumpDisabled()
        {
            return !DebugLogs;
        }

        /// <summary>
        /// Requests an immediate cleanup pass from a registered cleanup system.
        /// </summary>
        public static void ForceClean()
        {
            if (ForceCleanRequested != null)
                ForceCleanRequested.Invoke();
            else
                Mod.log.Warn("Manual cleanup requested, but no cleanup system is registered");
        }

        /// <summary>
        /// Applies default options used when no persisted settings exist.
        /// </summary>
        public override void SetDefaults()
        {
            EnableCleaner = true;
            CleanVehicles = true;
            CleanHearses = true;
            CleanCitizens = true;
            DebugLogs = false;
        }
    }
}
