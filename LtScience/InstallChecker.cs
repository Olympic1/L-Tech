/*
 * Based on the InstallChecker from the Kethane mod for Kerbal Space Program.
 * https://github.com/Majiir/Kethane/blob/b93b1171ec42b4be6c44b257ad31c7efd7ea1702/Plugin/InstallChecker.cs
 *
 * Original is (C) Copyright Majiir.
 * CC0 Public Domain (http://creativecommons.org/publicdomain/zero/1.0/)
 * https://forum.kerbalspaceprogram.com/topic/59388-compatibilitychecker-discussion-thread/
 *
 * This file has been modified extensively and is released under the same license.
 */

using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;

namespace LtScience;

/// <summary>
/// At the main menu: warns with a popup when LtScience.dll is not in GameData/LTech/Plugins.
/// All paths in the mod (models, icons, settings) assume that folder.
/// </summary>
[KSPAddon(KSPAddon.Startup.MainMenu, true)]
internal class InstallChecker : MonoBehaviour
{
    // The name in the messages, and the folder of the DLL inside GameData
    private const string ModName = "L-Tech";
    private const string FolderName = "LTech";
    private const string ExpectedPath = FolderName + "/Plugins";

    /// <summary>
    /// Warns when this DLL is loaded from another folder than GameData/LTech/Plugins (a wrong or double install).
    /// </summary>
    protected void Start()
    {
        // This DLL anywhere else than the expected folder; also catches duplicate copies, since only one can be in the right place
        string dllName = Assembly.GetExecutingAssembly().GetName().Name;
        List<AssemblyLoader.LoadedAssembly> badAssemblies = [.. AssemblyLoader.loadedAssemblies.Where(a => a.assembly.GetName().Name == dllName && a.url != ExpectedPath)];

        if (badAssemblies.Count == 0)
            return;

        // Paths relative to the KSP folder, for the message
        Uri root = new(Path.GetFullPath(KSPUtil.ApplicationRootPath));
        string badPaths = string.Join("\n", badAssemblies.Select(a => Uri.UnescapeDataString(root.MakeRelativeUri(new Uri(a.path)).ToString()).Replace('/', Path.DirectorySeparatorChar)));

        string title = Localizer.Format("#autoLOC_LTech_Install_001", ModName);
        string message = Localizer.Format("#autoLOC_LTech_Install_002", ModName, FolderName, badPaths);

        PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "LTechInstallChecker", title, message, Localizer.Format("#autoLOC_LTech_Install_003"), false, HighLogic.UISkin);
        Log.Error(title + ": " + message);
    }
}