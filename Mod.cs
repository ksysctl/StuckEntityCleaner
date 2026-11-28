using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.SceneFlow;
using StuckEntityCleaner.Systems;

namespace StuckEntityCleaner
{
    public class Mod : IMod
    {
        public static ILog log = LogManager.GetLogger($"{nameof(StuckEntityCleaner)}.{nameof(Mod)}").SetShowsErrorsInUI(false);
        private ModSettings m_Settings;

        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info(nameof(OnLoad));
            updateSystem.UpdateAt<StuckEntityCleanerSystem>(SystemUpdatePhase.GameSimulation);

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
                log.Info($"Current mod asset at {asset.path}");

            m_Settings = new ModSettings(this);
            m_Settings.RegisterInOptionsUI();
            GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(m_Settings));
            GameManager.instance.localizationManager.AddSource("es-ES", new LocaleES(m_Settings));
            AssetDatabase.global.LoadSettings(nameof(StuckEntityCleaner), m_Settings, new ModSettings(this));
        }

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
