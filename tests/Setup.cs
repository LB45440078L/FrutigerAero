namespace System.Runtime.CompilerServices { [AttributeUsage(AttributeTargets.Method)] sealed class ModuleInitializerAttribute : Attribute { } }

namespace FrutigerAero.Tests
{
    static class Setup
    {
        /// <summary>Before any test: secrets of the tests stay apart from those of an installed Aero Mail.</summary>
        [System.Runtime.CompilerServices.ModuleInitializer] internal static void Apart() => Vault.Prefix = "Frutiger Aero (test)/";
    }
}
