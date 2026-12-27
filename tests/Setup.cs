namespace System.Runtime.CompilerServices { [AttributeUsage(AttributeTargets.Method)] sealed class ModuleInitializerAttribute : Attribute { } }

namespace FrutigerAero.Tests
{
    static class Setup
    {
        /// <summary>Before any test: secrets of the tests stay apart from those of an installed Aero Mail.</summary>
        [System.Runtime.CompilerServices.ModuleInitializer] internal static void Apart() => Vault.Prefix = "Frutiger Aero (test)/";

        /// <summary>No test may reach the data of an installed copy, not even by mistake: a test that names no folder gets this one.</summary>
        [System.Runtime.CompilerServices.ModuleInitializer] internal static void Isolate() { System.Environment.SetEnvironmentVariable("FRUTIGER_AERO_DATA", Folder); System.AppDomain.CurrentDomain.DomainUnload += (s, e) => Clean(); System.AppDomain.CurrentDomain.ProcessExit += (s, e) => Clean(); }
        static readonly string Folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fa-tests-" + System.Diagnostics.Process.GetCurrentProcess().Id);
        static void Clean() { try { if (System.IO.Directory.Exists(Folder)) System.IO.Directory.Delete(Folder, true); } catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException) { } }
    }
    public class IsolationTests { [Xunit.Fact] public void Tests_never_use_the_data_of_the_installed_theme() => Xunit.Assert.StartsWith(System.IO.Path.GetTempPath(), new ProductPaths().Data, System.StringComparison.OrdinalIgnoreCase); }
}
