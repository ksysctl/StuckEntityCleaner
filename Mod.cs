using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.SceneFlow;
using StuckEntityCleaner.Systems;

namespace StuckEntityCleaner
{
    /// <summary>
    /// Registers the mod's settings, localization sources, and simulation system.
    /// </summary>
    public class Mod : IMod
    {
        /// <summary>
        /// Writes mod lifecycle and diagnostics to the Cities: Skylines logging system.
        /// </summary>
        public static ILog log = LogManager.GetLogger($"{nameof(StuckEntityCleaner)}.{nameof(Mod)}").SetShowsErrorsInUI(false);
        private ModSettings m_Settings;

        /// <summary>
        /// Registers the cleanup system, settings UI, localization, and persisted settings.
        /// </summary>
        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info(nameof(OnLoad));
            // Run the cleanup pass only during game simulation updates.
            updateSystem.UpdateAt<StuckEntityCleanerSystem>(SystemUpdatePhase.GameSimulation);
            // Debug export button shown in the selected-object info panel (rendered by UI/StuckEntityCleaner.mjs).
            updateSystem.UpdateAt<EntityDiagnosticInfoSection>(SystemUpdatePhase.UIUpdate);

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
                log.Info($"Current mod asset at {asset.path}");

            m_Settings = new ModSettings(this);
            m_Settings.RegisterInOptionsUI();
            GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(m_Settings));
            GameManager.instance.localizationManager.AddSource("es-ES", new LocaleES(m_Settings));
            AssetDatabase.global.LoadSettings(nameof(StuckEntityCleaner), m_Settings, new ModSettings(this));
            ModSettings.SetCurrent(m_Settings);

            // Verify settings are present after loading; debug details are opt-in through DebugLogs.
            if (ModSettings.Current == null)
                log.Warn("Stuck Entity Cleaner settings were not loaded");
            else if (ModSettings.Current.DebugLogs)
                log.Info($"Stuck Entity Cleaner settings loaded; cleaner enabled={ModSettings.Current.EnableCleaner}");
        }

        /// <summary>
        /// Unregisters settings UI and releases the settings reference when the mod unloads.
        /// </summary>
        public void OnDispose()
        {
            log.Info(nameof(OnDispose));
            if (m_Settings != null)
            {
                m_Settings.UnregisterInOptionsUI();
                m_Settings = null;
            }
        }
    }
}
