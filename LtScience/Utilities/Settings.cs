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
using System.Globalization;
using System.IO;
using UnityEngine;

namespace LtScience.Utilities;

/// <summary>
/// Player settings that are not per savegame (camera screenshot options, stopping warp, detailed logging), stored in GameData/LTech/PluginData/Settings.cfg.
/// Per-savegame options are in StockSettings.
/// </summary>
internal static class Settings
{
    #region Properties

    // Node and value names in Settings.cfg
    private const string LT_SETTINGS = "LT_Settings";
    private const string LT_WINDOWS = "LT_Windows";
    private const string RESOLUTION = "Resolution";
    private const string SHUTTERTIME = "Shuttertime";
    private const string HIDE_UI = "HideUIOnScreenshot";
    private const string SAVE_PICTURES = "SavePictures";
    private const string EXIT_WARP = "ExitWarpWhenDone";
    private const string ALARM = "AlarmForLongExperiments";
    private const string DETAILED_LOGGING = "DetailedLogging";

    /// <summary>
    /// The settings were read; before that they are not saved
    /// </summary>
    internal static bool loaded;

    /// <summary>
    /// The whole settings file; null until it is read
    /// </summary>
    private static ConfigNode settings;

    // The folder and the file
    private static readonly string settingsPath = $"{KSPUtil.ApplicationRootPath}GameData/LTech/PluginData";
    private static readonly string settingsFile = $"{settingsPath}/Settings.cfg";

    // Screenshot size multiplier. The resolution is a whole multiple of the screen size (Unity's screenshot "superSize").
    internal static float resolution = 1f;
    internal const float minResolution = 1f;
    internal const float maxResolution = 4f;

    // Shutter time for the camera, in seconds. The camera takes a picture for this long, then the picture is processed and saved.
    internal static float shuttertime = 0.2f;
    internal const float minShuttertime = 0.2f;
    internal const float maxShuttertime = 3f;

    /// <summary>
    /// Hide the UI when taking a screenshot
    /// </summary>
    internal static bool hideUiOnScreenshot = true;

    /// <summary>
    /// Save the pictures of the cameras as screenshots in Screenshots/LTech; the science does not need them
    /// </summary>
    internal static bool savePictures = true;

    /// <summary>
    /// Stop time warp when a Skylab experiment is completed; also switched in the Skylab window
    /// </summary>
    internal static bool exitWarpWhenDone = true;

    /// <summary>
    /// Put long Skylab experiments in the stock alarm clock; also switched in the Skylab window
    /// </summary>
    internal static bool alarmForLongExperiments = false;

    /// <summary>
    /// Detailed logging (Log.Debug) also in Release builds, for bug reports; Debug builds always log it
    /// </summary>
    internal static bool detailedLogging = false;

    #endregion

    #region Methods

    /// <summary>
    /// Reads the file once; an empty node when it does not exist yet.
    /// </summary>
    /// <returns>The settings node of the file</returns>
    private static ConfigNode LoadSettingsFile()
    {
        return settings ??= ConfigNode.Load(settingsFile) ?? new ConfigNode();
    }

    /// <summary>
    /// Reads the settings file once; missing values keep their defaults.
    /// </summary>
    internal static void LoadSettings()
    {
        if (settings == null)
            LoadSettingsFile();

        if (settings != null)
        {
            ConfigNode settingsNode = settings.HasNode(LT_SETTINGS) ? settings.GetNode(LT_SETTINGS) : settings.AddNode(LT_SETTINGS);

            if (settingsNode.HasValue(RESOLUTION) && float.TryParse(settingsNode.GetValue(RESOLUTION), NumberStyles.Float, CultureInfo.InvariantCulture, out float res))
                resolution = res;

            if (settingsNode.HasValue(SHUTTERTIME) && float.TryParse(settingsNode.GetValue(SHUTTERTIME), NumberStyles.Float, CultureInfo.InvariantCulture, out float shutter))
                shuttertime = shutter;

            // Older versions allowed 0.5x and fractions; keep the values within the current range
            resolution = Mathf.Clamp(Mathf.Round(resolution), minResolution, maxResolution);
            shuttertime = Mathf.Clamp(shuttertime, minShuttertime, maxShuttertime);

            if (settingsNode.HasValue(HIDE_UI) && bool.TryParse(settingsNode.GetValue(HIDE_UI), out bool hideUi))
                hideUiOnScreenshot = hideUi;

            if (settingsNode.HasValue(SAVE_PICTURES) && bool.TryParse(settingsNode.GetValue(SAVE_PICTURES), out bool save))
                savePictures = save;

            if (settingsNode.HasValue(EXIT_WARP) && bool.TryParse(settingsNode.GetValue(EXIT_WARP), out bool exitWarp))
                exitWarpWhenDone = exitWarp;

            if (settingsNode.HasValue(ALARM) && bool.TryParse(settingsNode.GetValue(ALARM), out bool alarm))
                alarmForLongExperiments = alarm;

            if (settingsNode.HasValue(DETAILED_LOGGING) && bool.TryParse(settingsNode.GetValue(DETAILED_LOGGING), out bool detailed))
                detailedLogging = detailed;

            loaded = true;
        }
    }

    /// <summary>
    /// Writes the settings, but only after they were loaded and from the scenes where they can change.
    /// </summary>
    internal static void SaveSettings()
    {
        if (loaded && (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsFlight))
        {
            settings ??= LoadSettingsFile();

            // Window positions were saved by older versions; the stock dialog opens centered
            settings.RemoveNode(LT_WINDOWS);
            ConfigNode settingsNode = settings.HasNode(LT_SETTINGS) ? settings.GetNode(LT_SETTINGS) : settings.AddNode(LT_SETTINGS);

            WriteValue(settingsNode, RESOLUTION, resolution.ToString("0", CultureInfo.InvariantCulture));
            WriteValue(settingsNode, SHUTTERTIME, shuttertime.ToString("0.#", CultureInfo.InvariantCulture));

            WriteValue(settingsNode, HIDE_UI, hideUiOnScreenshot);
            WriteValue(settingsNode, SAVE_PICTURES, savePictures);
            WriteValue(settingsNode, EXIT_WARP, exitWarpWhenDone);
            WriteValue(settingsNode, ALARM, alarmForLongExperiments);
            WriteValue(settingsNode, DETAILED_LOGGING, detailedLogging);

            if (!Directory.Exists(settingsPath))
                Directory.CreateDirectory(settingsPath);

            settings.Save(settingsFile);
        }
    }

    // Values from when the settings window was opened, for its Cancel button
    private static float _snapResolution = 1f;
    private static float _snapShuttertime = 0.2f;
    private static bool _snapHideUi = true;
    private static bool _snapSavePictures = true;
    private static bool _snapExitWarp = true;
    private static bool _snapAlarm;
    private static bool _snapDetailedLogging;

    /// <summary>
    /// Remembers the current values, so Cancel can put them back.
    /// </summary>
    internal static void TakeSnapshot()
    {
        _snapResolution = resolution;
        _snapShuttertime = shuttertime;
        _snapHideUi = hideUiOnScreenshot;
        _snapSavePictures = savePictures;
        _snapExitWarp = exitWarpWhenDone;
        _snapAlarm = alarmForLongExperiments;
        _snapDetailedLogging = detailedLogging;
    }

    /// <summary>
    /// Puts back the values of the last snapshot.
    /// </summary>
    internal static void RestoreSnapshot()
    {
        resolution = _snapResolution;
        shuttertime = _snapShuttertime;
        hideUiOnScreenshot = _snapHideUi;
        savePictures = _snapSavePictures;
        exitWarpWhenDone = _snapExitWarp;
        alarmForLongExperiments = _snapAlarm;
        detailedLogging = _snapDetailedLogging;
    }

    /// <summary>
    /// The toggle in the Skylab window: takes effect and is saved at once, also when the settings window is open (its Cancel does not undo it).
    /// </summary>
    /// <param name="value">True to stop time warp</param>
    internal static void SetExitWarpWhenDone(bool value)
    {
        exitWarpWhenDone = value;
        _snapExitWarp = value;
        SaveSettings();
    }

    /// <summary>
    /// The alarm toggle in the Skylab window: takes effect and is saved at once, like SetExitWarpWhenDone.
    /// </summary>
    /// <param name="value">True to add alarms</param>
    internal static void SetAlarmForLongExperiments(bool value)
    {
        alarmForLongExperiments = value;
        _snapAlarm = value;
        SaveSettings();
    }

    /// <summary>
    /// Back to the defaults; like the sliders, kept with Save and undone by Cancel or closing.
    /// </summary>
    internal static void ResetSettings()
    {
        resolution = 1f;
        shuttertime = 0.2f;
        hideUiOnScreenshot = true;
        savePictures = true;
        exitWarpWhenDone = true;
        alarmForLongExperiments = false;
        detailedLogging = false;
    }

    /// <summary>
    /// Sets a value in the node, written in the invariant culture.
    /// </summary>
    /// <param name="node">The settings node</param>
    /// <param name="name">The name of the value</param>
    /// <param name="value">The value</param>
    private static void WriteValue(ConfigNode node, string name, object value)
    {
        if (node.HasValue(name))
            node.RemoveValue(name);

        node.AddValue(name, Convert.ToString(value, CultureInfo.InvariantCulture));
    }

    #endregion
}