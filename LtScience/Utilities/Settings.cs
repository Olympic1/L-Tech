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

using System.Globalization;
using System.IO;
using UnityEngine;

namespace LtScience.Utilities;

/// <summary>
/// Player settings that are not per savegame (camera screenshot options, stopping warp), stored in GameData/LTech/PluginData/Settings.cfg.
/// Per-savegame options are in StockSettings.
/// </summary>
internal static class Settings
{
    #region Properties

    internal static bool loaded;

    private static ConfigNode settings;

    private static readonly string settingsPath = $"{KSPUtil.ApplicationRootPath}GameData/LTech/PluginData";
    private static readonly string settingsFile = $"{settingsPath}/Settings.cfg";


    // Settings: screenshot size multiplier, seconds the camera view stays after a picture, and hiding the UI for it.
    // The resolution is a whole multiple of the screen size (Unity's screenshot "superSize").
    internal static float resolution = 1f;
    internal const float minResolution = 1f;
    internal const float maxResolution = 4f;

    internal static float shuttertime = 0.2f;
    internal const float minShuttertime = 0.2f;
    internal const float maxShuttertime = 3f;

    internal static bool hideUiOnScreenshot;

    // Stop time warp when a Skylab experiment is completed; also switched in the Skylab window
    internal static bool exitWarpWhenDone = true;

    #endregion

    #region Methods

    /// <summary>
    /// Reads the file once; an empty node when it does not exist yet
    /// </summary>
    /// <returns></returns>
    private static ConfigNode LoadSettingsFile()
    {
        return settings ??= ConfigNode.Load(settingsFile) ?? new ConfigNode();
    }

    internal static void LoadSettings()
    {
        if (settings == null)
            LoadSettingsFile();

        if (settings != null)
        {
            ConfigNode settingsNode = settings.HasNode("LT_Settings") ? settings.GetNode("LT_Settings") : settings.AddNode("LT_Settings");

            // Invariant culture: the file always uses a decimal point, whatever the system language
            if (settingsNode.HasValue("Resolution") && float.TryParse(settingsNode.GetValue("Resolution"), NumberStyles.Float, CultureInfo.InvariantCulture, out float res))
                resolution = res;

            if (settingsNode.HasValue("Shuttertime") && float.TryParse(settingsNode.GetValue("Shuttertime"), NumberStyles.Float, CultureInfo.InvariantCulture, out float shutter))
                shuttertime = shutter;

            // Older versions allowed 0.5x and fractions; keep the values within the current range
            resolution = Mathf.Clamp(Mathf.Round(resolution), minResolution, maxResolution);
            shuttertime = Mathf.Clamp(shuttertime, minShuttertime, maxShuttertime);

            if (settingsNode.HasValue("HideUIOnScreenshot") && bool.TryParse(settingsNode.GetValue("HideUIOnScreenshot"), out bool hideUi))
                hideUiOnScreenshot = hideUi;

            if (settingsNode.HasValue("ExitWarpWhenDone") && bool.TryParse(settingsNode.GetValue("ExitWarpWhenDone"), out bool exitWarp))
                exitWarpWhenDone = exitWarp;

            loaded = true;
        }
    }

    /// <summary>
    /// Writes the settings, but only after they were loaded and from the scenes where they can change
    /// </summary>
    internal static void SaveSettings()
    {
        if (loaded && (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsFlight))
        {
            settings ??= LoadSettingsFile();

            // Window positions were saved by older versions; the stock dialog opens centered
            settings.RemoveNode("LT_Windows");
            ConfigNode settingsNode = settings.HasNode("LT_Settings") ? settings.GetNode("LT_Settings") : settings.AddNode("LT_Settings");

            WriteValue(settingsNode, "Resolution", resolution.ToString("0", CultureInfo.InvariantCulture));
            WriteValue(settingsNode, "Shuttertime", shuttertime.ToString("0.#", CultureInfo.InvariantCulture));

            WriteValue(settingsNode, "HideUIOnScreenshot", hideUiOnScreenshot);
            WriteValue(settingsNode, "ExitWarpWhenDone", exitWarpWhenDone);

            if (!Directory.Exists(settingsPath))
                Directory.CreateDirectory(settingsPath);

            settings.Save(settingsFile);
        }
    }

    // Values from when the settings window was opened, for its Cancel button
    private static float _snapResolution = 1f;
    private static float _snapShuttertime = 0.2f;
    private static bool _snapHideUi;
    private static bool _snapExitWarp = true;

    internal static void TakeSnapshot()
    {
        _snapResolution = resolution;
        _snapShuttertime = shuttertime;
        _snapHideUi = hideUiOnScreenshot;
        _snapExitWarp = exitWarpWhenDone;
    }

    internal static void RestoreSnapshot()
    {
        resolution = _snapResolution;
        shuttertime = _snapShuttertime;
        hideUiOnScreenshot = _snapHideUi;
        exitWarpWhenDone = _snapExitWarp;
    }

    /// <summary>
    /// The toggle in the Skylab window: takes effect and is saved at once, also when the settings window is open (its Cancel does not undo it).
    /// </summary>
    internal static void SetExitWarpWhenDone(bool value)
    {
        exitWarpWhenDone = value;
        _snapExitWarp = value;
        SaveSettings();
    }

    /// <summary>
    /// Back to the defaults; like the sliders, kept with Save and undone by Cancel or closing
    /// </summary>
    internal static void ResetSettings()
    {
        resolution = 1f;
        shuttertime = 0.2f;
        hideUiOnScreenshot = false;
        exitWarpWhenDone = true;
    }

    private static void WriteValue(ConfigNode node, string name, object value)
    {
        if (node.HasValue(name))
            node.RemoveValue(name);

        node.AddValue(name, value.ToString());
    }

    #endregion
}