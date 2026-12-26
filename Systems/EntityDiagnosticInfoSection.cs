using System;
using System.IO;
using System.Security;
using System.Text;
using Colossal.UI.Binding;
using Game.Common;
using Game.Objects;
using Game.Prefabs;
using Game.Tools;
using Game.UI.InGame;
using Game.Vehicles;
using Unity.Collections;
using Unity.Entities;

namespace StuckEntityCleaner.Systems
{
    /// <summary>
    /// Adds a debug section to the selected-object info panel with a button that exports the
    /// selected entity's prefab, components, and trailer relationships to a Desktop text file.
    /// </summary>
    /// <remarks>
    /// The section is rendered by the UI module in <c>UI/StuckEntityCleaner.mjs</c>, which registers a
    /// component under this type's full name. It is only visible while Debug logs are enabled.
    /// </remarks>
    public partial class EntityDiagnosticInfoSection : InfoSectionBase
    {
        /// <summary>
        /// Binding group shared with the UI module.
        /// </summary>
        public const string BindingGroup = nameof(StuckEntityCleaner);

        /// <summary>
        /// Trigger name the UI button invokes to export the selected entity.
        /// </summary>
        public const string ExportTrigger = "exportSelectedEntity";

        /// <inheritdoc/>
        protected override string group => nameof(EntityDiagnosticInfoSection);

        /// <inheritdoc/>
        protected override bool displayForDestroyedObjects => true;

        /// <inheritdoc/>
        protected override bool displayForOutsideConnections => true;

        /// <inheritdoc/>
        protected override bool displayForUnderConstruction => true;

        /// <inheritdoc/>
        protected override bool displayForUpgrades => true;

        /// <summary>
        /// Registers the section with the selected-info panel and binds the export trigger.
        /// </summary>
        protected override void OnCreate()
        {
            base.OnCreate();
            m_InfoUISystem.AddMiddleSection(this);
            AddBinding(new TriggerBinding(BindingGroup, ExportTrigger, ExportSelectedEntity));
        }

        /// <summary>
        /// Shows the section only while debug logs are enabled and a live entity is selected.
        /// </summary>
        protected override void OnUpdate()
        {
            base.OnUpdate();
            ModSettings settings = ModSettings.Current;
            visible = settings != null
                && settings.DebugLogs
                && selectedEntity != Entity.Null
                && EntityManager.Exists(selectedEntity);
        }

        /// <inheritdoc/>
        protected override void Reset()
        {
        }

        /// <inheritdoc/>
        protected override void OnProcess()
        {
        }

        /// <inheritdoc/>
        public override void OnWriteProperties(IJsonWriter writer)
        {
        }

        /// <summary>
        /// Exports the entity currently shown in the selected-object info panel.
        /// </summary>
        public void ExportSelectedEntity()
        {
            if (ModSettings.Current == null || !ModSettings.Current.DebugLogs)
            {
                Mod.log.Warn("Entity diagnostic requires Debug logs to be enabled");
                return;
            }

            Entity selected = selectedEntity;
            if (selected == Entity.Null || !EntityManager.Exists(selected))
            {
                Mod.log.Warn("Entity diagnostic requested, but there is no valid selected object.");
                return;
            }

            ExportEntity(selected);
        }

        private void ExportEntity(Entity entity)
        {
            string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrWhiteSpace(desktopPath))
            {
                Mod.log.Error("Could not export entity diagnostic: the Desktop folder could not be resolved.");
                return;
            }

            StringBuilder output = new StringBuilder(2048);
            output.AppendLine("Stuck Entity Cleaner entity diagnostic");
            output.AppendLine($"Captured: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            AppendEntityDetails(output, "Selected entity", entity);

            if (EntityManager.HasComponent<Attached>(entity))
            {
                Attached attached = EntityManager.GetComponentData<Attached>(entity);
                AppendEntityDetails(output, "Attached parent", attached.m_Parent);
            }

            if (EntityManager.HasComponent<Owner>(entity))
            {
                Owner owner = EntityManager.GetComponentData<Owner>(entity);
                AppendEntityDetails(output, "Owner", owner.m_Owner);
            }

            string fileName = $"StuckEntityCleaner-Entity-{entity.Index}-{DateTime.Now:yyyyMMdd-HHmmss}.txt";
            string filePath = Path.Combine(desktopPath, fileName);
            try
            {
                File.WriteAllText(filePath, output.ToString());
                Mod.log.Info($"Entity diagnostic exported: {filePath}");
            }
            catch (IOException exception)
            {
                Mod.log.Error($"Could not write entity diagnostic to '{filePath}': {exception}");
            }
            catch (UnauthorizedAccessException exception)
            {
                Mod.log.Error($"Could not write entity diagnostic to '{filePath}': {exception}");
            }
            catch (ArgumentException exception)
            {
                Mod.log.Error($"Could not write entity diagnostic to '{filePath}': {exception}");
            }
            catch (NotSupportedException exception)
            {
                Mod.log.Error($"Could not write entity diagnostic to '{filePath}': {exception}");
            }
            catch (SecurityException exception)
            {
                Mod.log.Error($"Could not write entity diagnostic to '{filePath}': {exception}");
            }
        }

        private void AppendEntityDetails(StringBuilder output, string label, Entity entity)
        {
            output.AppendLine();
            output.AppendLine($"[{label}]");
            output.AppendLine($"Entity: {entity.Index}:{entity.Version}");
            output.AppendLine($"Exists: {EntityManager.Exists(entity)}");

            if (!EntityManager.Exists(entity))
                return;

            NativeArray<ComponentType> componentTypes = EntityManager.GetComponentTypes(entity, Allocator.Temp);
            try
            {
                output.AppendLine("Components:");
                for (int i = 0; i < componentTypes.Length; i++)
                    output.AppendLine($"- {componentTypes[i].GetManagedType().FullName}");
            }
            finally
            {
                componentTypes.Dispose();
            }

            output.AppendLine($"Vehicle: {EntityManager.HasComponent<Vehicle>(entity)}");
            output.AppendLine($"CarTrailer: {EntityManager.HasComponent<CarTrailer>(entity)}");
            output.AppendLine($"Deleted: {EntityManager.HasComponent<Deleted>(entity)}");
            output.AppendLine($"Temp: {EntityManager.HasComponent<Temp>(entity)}");

            if (EntityManager.HasComponent<PrefabRef>(entity))
            {
                PrefabRef prefabRef = EntityManager.GetComponentData<PrefabRef>(entity);
                string prefabName = EntityManager.Exists(prefabRef.m_Prefab)
                    ? m_PrefabSystem.GetPrefabName(prefabRef.m_Prefab)
                    : "<missing prefab>";
                output.AppendLine($"Prefab: {prefabName} ({prefabRef.m_Prefab.Index}:{prefabRef.m_Prefab.Version})");
            }

            if (EntityManager.HasComponent<Attached>(entity))
            {
                Attached attached = EntityManager.GetComponentData<Attached>(entity);
                output.AppendLine($"Attached parent: {attached.m_Parent.Index}:{attached.m_Parent.Version}");
            }

            if (EntityManager.HasComponent<Owner>(entity))
            {
                Owner owner = EntityManager.GetComponentData<Owner>(entity);
                output.AppendLine($"Owner: {owner.m_Owner.Index}:{owner.m_Owner.Version}");
            }

            if (EntityManager.HasComponent<Controller>(entity))
            {
                Controller controller = EntityManager.GetComponentData<Controller>(entity);
                AppendEntityReference(output, "Controller.m_Controller", controller.m_Controller);
                if (controller.m_Controller != entity
                    && controller.m_Controller != Entity.Null
                    && EntityManager.Exists(controller.m_Controller))
                    AppendLayout(output, "Controller.LayoutElement", controller.m_Controller);
            }

            if (EntityManager.HasComponent<CarTrailerLane>(entity))
            {
                CarTrailerLane trailerLane = EntityManager.GetComponentData<CarTrailerLane>(entity);
                output.AppendLine($"CarTrailerLane: Distance={trailerLane.m_Distance}, Duration={trailerLane.m_Duration}, CurvePosition={trailerLane.m_CurvePosition}, NextPosition={trailerLane.m_NextPosition}");
                AppendEntityReference(output, "CarTrailerLane.m_Lane", trailerLane.m_Lane);
                AppendEntityReference(output, "CarTrailerLane.m_NextLane", trailerLane.m_NextLane);
            }

            AppendLayout(output, "LayoutElement", entity);

            if (EntityManager.HasBuffer<Game.Objects.SubObject>(entity))
            {
                DynamicBuffer<Game.Objects.SubObject> subObjects = EntityManager.GetBuffer<Game.Objects.SubObject>(entity, true);
                output.AppendLine($"SubObject buffer entries: {subObjects.Length}");
                int entryCount = Math.Min(subObjects.Length, 64);
                for (int i = 0; i < entryCount; i++)
                    AppendEntityReference(output, $"SubObject[{i}].m_SubObject", subObjects[i].m_SubObject);
                if (entryCount < subObjects.Length)
                    output.AppendLine($"SubObject entries omitted: {subObjects.Length - entryCount}");
            }
        }

        private void AppendLayout(StringBuilder output, string label, Entity entity)
        {
            if (!EntityManager.HasBuffer<LayoutElement>(entity))
                return;

            DynamicBuffer<LayoutElement> layout = EntityManager.GetBuffer<LayoutElement>(entity, true);
            output.AppendLine($"{label} buffer entries: {layout.Length}");
            int entryCount = Math.Min(layout.Length, 64);
            for (int i = 0; i < entryCount; i++)
                AppendEntityReference(output, $"{label}[{i}].m_Vehicle", layout[i].m_Vehicle);
            if (entryCount < layout.Length)
                output.AppendLine($"{label} entries omitted: {layout.Length - entryCount}");
        }

        private void AppendEntityReference(StringBuilder output, string label, Entity entity)
        {
            bool exists = entity != Entity.Null && EntityManager.Exists(entity);
            output.AppendLine($"{label}: {entity.Index}:{entity.Version}; Exists={exists}");
            if (!exists)
                return;

            output.AppendLine($"  Vehicle={EntityManager.HasComponent<Vehicle>(entity)}, CarTrailer={EntityManager.HasComponent<CarTrailer>(entity)}, WorkVehicle={EntityManager.HasComponent<Game.Vehicles.WorkVehicle>(entity)}, Deleted={EntityManager.HasComponent<Deleted>(entity)}");
            if (EntityManager.HasComponent<PrefabRef>(entity))
            {
                PrefabRef prefabRef = EntityManager.GetComponentData<PrefabRef>(entity);
                string prefabName = EntityManager.Exists(prefabRef.m_Prefab)
                    ? m_PrefabSystem.GetPrefabName(prefabRef.m_Prefab)
                    : "<missing prefab>";
                output.AppendLine($"  Prefab: {prefabName} ({prefabRef.m_Prefab.Index}:{prefabRef.m_Prefab.Version})");
            }
        }

    }
}
