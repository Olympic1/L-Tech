/**
 * Based on the InstallChecker from the Kethane mod for Kerbal Space Program.
 * https://github.com/Majiir/Kethane/blob/b93b1171ec42b4be6c44b257ad31c7efd7ea1702/Plugin/InstallChecker.cs
 *
 * Original is (C) Copyright Majiir.
 * CC0 Public Domain (http://creativecommons.org/publicdomain/zero/1.0/)
 * http://forum.kerbalspaceprogram.com/threads/65395-CompatibilityChecker-Discussion-Thread?p=899895&viewfull=1#post899895
 *
 * This file has been modified extensively and is released under the same license.
 */
using System;
using System.IO;
using KSP.Localization;
using System.Linq;
using System.Reflection;
using LtScience.Utilities;
using UnityEngine;

namespace LtScience
{
    // At the main menu: warns with a popup when LtScience.dll is not in GameData/LTech/Plugins.
    // All paths in the mod (models, icons, settings) assume that folder.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    internal class InstallChecker : MonoBehaviour
    {
        private const string MODNAME = "L-Tech";
        private const string FOLDERNAME = "LTech";
        private const string EXPECTEDPATH = FOLDERNAME + "/Plugins";

        protected void Start()
        {
            // This DLL anywhere else than the expected folder; also catches duplicate copies, since only one can be in the right place
            string asmName = Assembly.GetExecutingAssembly().GetName().Name;
            var badAssemblies = AssemblyLoader.loadedAssemblies.Where(a => a.assembly.GetName().Name == asmName && a.url != EXPECTEDPATH).ToList();
            if (badAssemblies.Count == 0)
                return;

            // Paths relative to the KSP folder, for the message
            Uri root = new Uri(Path.GetFullPath(KSPUtil.ApplicationRootPath));
            string badPaths = string.Join("\n", badAssemblies.Select(a => Uri.UnescapeDataString(root.MakeRelativeUri(new Uri(a.path)).ToString()).Replace('/', Path.DirectorySeparatorChar)));

            string title = Localizer.Format("#autoLOC_LTech_Install_001", MODNAME);
            string message = Localizer.Format("#autoLOC_LTech_Install_002", MODNAME, FOLDERNAME, badPaths);

            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "LTechInstallChecker", title, message, Localizer.Format("#autoLOC_LTech_Install_003"), false, HighLogic.UISkin);
            Log.Error(title + ": " + message);
        }
    }
}
