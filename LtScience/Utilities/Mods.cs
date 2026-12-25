/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 * Copyright © 2016-2026, Jonathan Bayer (linuxgurugamer)
 *
 * Kerbal Space Program is Copyright © 2011-2022 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 *
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System;

namespace LtScience.Utilities;

/// <summary>
/// Detects other mods through KSP's own list of loaded plugin assemblies.
/// </summary>
internal static class Mods
{
    /// <summary>
    /// Finds a type in a loaded plugin assembly, or null when that mod is not installed.
    /// </summary>
    /// <param name="assemblyName">The name of the plugin assembly</param>
    /// <param name="className">The full name of the type</param>
    /// <returns>The type, or null</returns>
    internal static Type FindType(string assemblyName, string className)
    {
        foreach (AssemblyLoader.LoadedAssembly modDll in AssemblyLoader.loadedAssemblies)
        {
            if (modDll.name != assemblyName)
                continue;

            Type modClass = modDll.assembly.GetType(className, false);

            if (modClass != null)
                return modClass;
        }

        return null;
    }
}