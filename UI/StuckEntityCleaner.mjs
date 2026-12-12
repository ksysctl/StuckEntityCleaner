// Stuck Entity Cleaner UI module.
// Adds a debug section with an "Export object" button to the selected-object info panel
// (the window opened by left-clicking an object). Hand-written ES module: the game exposes
// React and the cs2/* APIs as window globals, so no bundler is needed.

const React = window.React;
const api = window["cs2/api"];
const modding = window["cs2/modding"];
const l10n = window["cs2/l10n"];
const ui = window["cs2/ui"];

// Must match the full C# type name of EntityDiagnosticInfoSection.
const SECTION_TYPE = "StuckEntityCleaner.Systems.EntityDiagnosticInfoSection";
// Must match EntityDiagnosticInfoSection.BindingGroup / ExportTrigger.
const BINDING_GROUP = "StuckEntityCleaner";
const EXPORT_TRIGGER = "exportSelectedEntity";
// Must match EntityDiagnosticLocaleKeys.
const KEY_TITLE = "StuckEntityCleaner.EntityDiagnostic.Title";
const KEY_EXPORT = "StuckEntityCleaner.EntityDiagnostic.Export";
const KEY_TOOLTIP = "StuckEntityCleaner.EntityDiagnostic.ExportTooltip";

const SECTIONS_MODULE = "game-ui/game/components/selected-info-panel/selected-info-sections/selected-info-sections.tsx";
const INFO_SECTION_MODULE = "game-ui/game/components/selected-info-panel/shared-components/info-section/info-section.tsx";
const INFO_ROW_MODULE = "game-ui/game/components/selected-info-panel/shared-components/info-row/info-row.tsx";

function tryGetModule(path, name) {
    try {
        return modding && modding.getModule ? modding.getModule(path, name) : undefined;
    } catch (e) {
        return undefined;
    }
}

const InfoSection = tryGetModule(INFO_SECTION_MODULE, "InfoSection");
const InfoRow = tryGetModule(INFO_ROW_MODULE, "InfoRow");

function useTranslate() {
    const localization = l10n && l10n.useLocalization ? l10n.useLocalization() : undefined;
    return (key, fallback) => {
        const value = localization ? localization.translate(key, fallback) : undefined;
        return value || fallback;
    };
}

function exportSelected() {
    api.trigger(BINDING_GROUP, EXPORT_TRIGGER);
}

function ExportButton(props) {
    const h = React.createElement;
    if (ui && ui.Button) {
        return h(ui.Button, { variant: "flat", onSelect: exportSelected, style: { padding: "4rem 12rem" } }, props.label);
    }
    return h("button", { onClick: exportSelected, style: { padding: "4rem 12rem", cursor: "pointer" } }, props.label);
}

function EntityDiagnosticSection() {
    const h = React.createElement;
    const t = useTranslate();
    const title = t(KEY_TITLE, "Stuck Entity Cleaner (debug)");
    const button = h(ExportButton, { label: t(KEY_EXPORT, "Export object") });
    const tooltip = t(KEY_TOOLTIP, "");

    if (InfoSection && InfoRow) {
        return h(InfoSection, { focusKey: undefined, disableFocus: true },
            h(InfoRow, { left: title, right: button, uppercase: true, disableFocus: true, tooltip: tooltip || undefined }));
    }

    return h("div", { style: { display: "flex", alignItems: "center", justifyContent: "space-between", padding: "8rem" } },
        h("div", null, title), button);
}

export default function register(moduleRegistry) {
    moduleRegistry.extend(SECTIONS_MODULE, "selectedInfoSectionComponents", (components) => {
        components[SECTION_TYPE] = EntityDiagnosticSection;
        return components;
    });
}
