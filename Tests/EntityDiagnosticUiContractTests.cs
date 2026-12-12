using System.IO;
using StuckEntityCleaner;
using StuckEntityCleaner.Systems;
using Xunit;

namespace StuckEntityCleaner.Tests
{
    /// <summary>
    /// Verifies the hand-written UI module uses the same identifiers as the C# info section,
    /// since a mismatch silently hides the export button in game.
    /// </summary>
    public class EntityDiagnosticUiContractTests
    {
        private static string ReadUiModule()
        {
            DirectoryInfo directory = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (directory != null)
            {
                string candidate = Path.Combine(directory.FullName, "UI", "StuckEntityCleaner.mjs");
                if (File.Exists(candidate))
                    return File.ReadAllText(candidate);
                directory = directory.Parent;
            }

            throw new FileNotFoundException("UI/StuckEntityCleaner.mjs was not found above the test output directory.");
        }

        [Fact]
        public void UiModuleRegistersSectionUnderInfoSectionTypeName()
        {
            Assert.Contains($"\"{typeof(EntityDiagnosticInfoSection).FullName}\"", ReadUiModule());
        }

        [Fact]
        public void UiModuleUsesInfoSectionTriggerBinding()
        {
            string module = ReadUiModule();
            Assert.Contains($"\"{EntityDiagnosticInfoSection.BindingGroup}\"", module);
            Assert.Contains($"\"{EntityDiagnosticInfoSection.ExportTrigger}\"", module);
        }

        [Theory]
        [InlineData(EntityDiagnosticLocaleKeys.SectionTitle)]
        [InlineData(EntityDiagnosticLocaleKeys.ExportButton)]
        [InlineData(EntityDiagnosticLocaleKeys.ExportTooltip)]
        public void UiModuleUsesLocaleKeys(string key)
        {
            Assert.Contains($"\"{key}\"", ReadUiModule());
        }
    }
}
