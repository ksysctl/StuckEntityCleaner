using Colossal;
using Game.Settings;
using System.Collections.Generic;

namespace StuckEntityCleaner
{
    /// <summary>
    /// Proporciona etiquetas y descripciones en español para los ajustes del mod.
    /// </summary>
    public class LocaleES : IDictionarySource
    {
        private readonly ModSettings m_Settings;

        /// <summary>
        /// Inicializa la fuente de localización en español con la instancia de ajustes activa.
        /// </summary>
        public LocaleES(ModSettings settings)
        {
            m_Settings = settings;
        }

        /// <summary>
        /// Construye las entradas de localización en español para etiquetas y descripciones.
        /// </summary>
        public IEnumerable<KeyValuePair<string, string>> ReadEntries(
            IList<IDictionaryEntryError> errors,
            Dictionary<string, int> indexCounts)
        {
            return new Dictionary<string, string>
            {
                { m_Settings.GetSettingsLocaleID(), "Limpiador de entidades atascadas" },
                { m_Settings.GetOptionTabLocaleID(ModSettings.kSection), "Principal" },
                { m_Settings.GetOptionGroupLocaleID(ModSettings.kGeneralGroup), "Limpieza" },
                { m_Settings.GetOptionGroupLocaleID(ModSettings.kActionsGroup), "Acciones" },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.EnableCleaner)), "Activar limpieza" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.EnableCleaner)), "Activa o desactiva la limpieza automática de entidades atascadas." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.CleanVehicles)), "Limpiar vehículos" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.CleanVehicles)), "Permite limpiar los vehículos atascados." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.CleanHearses)), "Limpiar coches fúnebres" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.CleanHearses)), "Permite limpiar los coches fúnebres atascados." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.CleanCitizens)), "Limpiar ciudadanos" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.CleanCitizens)), "Permite limpiar a los ciudadanos atascados." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.DebugLogs)), "Activar registros de depuración" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.DebugLogs)), "Escribe detalles de detección, ajustes y limpieza en el registro del mod. Está en %USERPROFILE%/AppData/LocalLow/Colossal Order/Cities Skylines II/Logs/StuckEntityCleaner.Mod.log; Player.log se encuentra en la misma carpeta." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.CleanNow)), "Limpiar ahora" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.CleanNow)), "Solicita una limpieza de inmediato." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ModSettings.DumpSelectedObject)), "DEBUG - Exportar objeto seleccionado" },
                { m_Settings.GetOptionDescLocaleID(nameof(ModSettings.DumpSelectedObject)), "Activa los registros de depuración, selecciona un objeto en la ciudad y pulsa este botón para exportar su prefab, componentes y relaciones de remolque a un archivo de texto en el Escritorio." },
            };
        }

        /// <summary>
        /// Libera recursos cuando se descarga la fuente de localización.
        /// </summary>
        public void Unload()
        {
        }
    }
}
