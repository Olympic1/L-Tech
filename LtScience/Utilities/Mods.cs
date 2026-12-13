/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System;

namespace LtScience.Utilities
{
    /// <summary>Detects other mods through KSP's own list of loaded plugin assemblies.</summary>
    internal static class Mods
    {
        /// <summary>True when a plugin assembly with this name (the DLL name without extension) is loaded.</summary>
        internal static bool IsLoaded(string assemblyName)
        {
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
            {
                if (a.name == assemblyName)
                    return true;
            }
            return false;
        }

        /// <summary>Finds a type in a loaded plugin assembly, or null when that mod is not installed.</summary>
        internal static Type FindType(string assemblyName, string typeName)
        {
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
            {
                if (a.name != assemblyName)
                    continue;

                Type t = a.assembly.GetType(typeName, false);
                if (t != null)
                    return t;
            }
            return null;
        }
    }
}
