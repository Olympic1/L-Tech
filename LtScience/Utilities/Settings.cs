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
    private const string SettingsNode = "LT_Settings";
    private const string WindowsNode = "LT_Windows";
    private const string ResolutionValue = "Resolution";
    private const string ShuttertimeValue = "Shuttertime";
    private const string HideUiValue = "HideUIOnScreenshot";
    private const string SavePicturesValue = "SavePictures";
    private const string ExitWarpValue = "ExitWarpWhenDone";
    private const string AlarmValue = "AlarmForLongExperiments";
    private const string DetailedLoggingValue = "DetailedLogging";

    /// <summary>
    /// The settings were read; before that they are not saved
    /// </summary>
    internal static bool Loaded;

    /// <summary>
    /// The whole settings file; null until it is read
    /// </summary>
    private static ConfigNode _settings;

    // The folder and the file
    private static readonly string SettingsPath = $"{KSPUtil.ApplicationRootPath}GameData/LTech/PluginData";
    private static readonly string SettingsFile = $"{SettingsPath}/Settings.cfg";

    // Screenshot size multiplier. The resolution is a whole multiple of the screen size (Unity's screenshot "superSize").
    internal static float Resolution = 1f;
    internal const float MinResolution = 1f;
    internal const float MaxResolution = 4f;

    // Shutter time for the camera, in seconds. The camera takes a picture for this long, then the picture is processed and saved.
    internal static float Shuttertime = 0.2f;
    internal const float MinShuttertime = 0.2f;
    internal const float MaxShuttertime = 3f;

    /// <summary>
    /// Hide the UI when taking a screenshot
    /// </summary>
    internal static bool HideUiOnScreenshot = true;

    /// <summary>
    /// Save the pictures of the cameras as screenshots in Screenshots/LTech; the science does not need them
    /// </summary>
    internal static bool SavePictures = true;

    /// <summary>
    /// Stop time warp when a Skylab experiment is completed; also switched in the Skylab window
    /// </summary>
    internal static bool ExitWarpWhenDone = true;

    /// <summary>
    /// Put long Skylab experiments in the stock alarm clock; also switched in the Skylab window
    /// </summary>
    internal static bool AlarmForLongExperiments;

    /// <summary>
    /// Detailed logging (Log.Debug) also in Release builds, for bug reports; Debug builds always log it
    /// </summary>
    internal static bool DetailedLogging;

    #endregion

    #region Methods

    /// <summary>
    /// Reads the file once; an empty node when it does not exist yet.
    /// </summary>
    /// <returns>The settings node of the file</returns>
    private static ConfigNode LoadSettingsFile()
    {
        return _settings ??= ConfigNode.Load(SettingsFile) ?? new ConfigNode();
    }

    /// <summary>
    /// Reads the settings file once; missing values keep their defaults.
    /// </summary>
    internal static void LoadSettings()
    {
        if (_settings == null)
            LoadSettingsFile();

        if (_settings != null)
        {
            ConfigNode settingsNode = _settings.HasNode(SettingsNode) ? _settings.GetNode(SettingsNode) : _settings.AddNode(SettingsNode);

            if (settingsNode.HasValue(ResolutionValue) && float.TryParse(settingsNode.GetValue(ResolutionValue), NumberStyles.Float, CultureInfo.InvariantCulture, out float res))
                Resolution = res;

            if (settingsNode.HasValue(ShuttertimeValue) && float.TryParse(settingsNode.GetValue(ShuttertimeValue), NumberStyles.Float, CultureInfo.InvariantCulture, out float shutter))
                Shuttertime = shutter;

            // Older versions allowed 0.5x and fractions; keep the values within the current range
            Resolution = Mathf.Clamp(Mathf.Round(Resolution), MinResolution, MaxResolution);
            Shuttertime = Mathf.Clamp(Shuttertime, MinShuttertime, MaxShuttertime);

            if (settingsNode.HasValue(HideUiValue) && bool.TryParse(settingsNode.GetValue(HideUiValue), out bool hideUi))
                HideUiOnScreenshot = hideUi;

            if (settingsNode.HasValue(SavePicturesValue) && bool.TryParse(settingsNode.GetValue(SavePicturesValue), out bool save))
                SavePictures = save;

            if (settingsNode.HasValue(ExitWarpValue) && bool.TryParse(settingsNode.GetValue(ExitWarpValue), out bool exitWarp))
                ExitWarpWhenDone = exitWarp;

            if (settingsNode.HasValue(AlarmValue) && bool.TryParse(settingsNode.GetValue(AlarmValue), out bool alarm))
                AlarmForLongExperiments = alarm;

            if (settingsNode.HasValue(DetailedLoggingValue) && bool.TryParse(settingsNode.GetValue(DetailedLoggingValue), out bool detailed))
                DetailedLogging = detailed;

            Loaded = true;
        }
    }

    /// <summary>
    /// Writes the settings, but only after they were loaded and from the scenes where they can change.
    /// </summary>
    internal static void SaveSettings()
    {
        if (Loaded && (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsFlight))
        {
            _settings ??= LoadSettingsFile();

            // Window positions were saved by older versions; the stock dialog opens centered
            _settings.RemoveNode(WindowsNode);
            ConfigNode settingsNode = _settings.HasNode(SettingsNode) ? _settings.GetNode(SettingsNode) : _settings.AddNode(SettingsNode);

            WriteValue(settingsNode, ResolutionValue, Resolution.ToString("0", CultureInfo.InvariantCulture));
            WriteValue(settingsNode, ShuttertimeValue, Shuttertime.ToString("0.#", CultureInfo.InvariantCulture));

            WriteValue(settingsNode, HideUiValue, HideUiOnScreenshot);
            WriteValue(settingsNode, SavePicturesValue, SavePictures);
            WriteValue(settingsNode, ExitWarpValue, ExitWarpWhenDone);
            WriteValue(settingsNode, AlarmValue, AlarmForLongExperiments);
            WriteValue(settingsNode, DetailedLoggingValue, DetailedLogging);

            if (!Directory.Exists(SettingsPath))
                Directory.CreateDirectory(SettingsPath);

            _settings.Save(SettingsFile);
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
        _snapResolution = Resolution;
        _snapShuttertime = Shuttertime;
        _snapHideUi = HideUiOnScreenshot;
        _snapSavePictures = SavePictures;
        _snapExitWarp = ExitWarpWhenDone;
        _snapAlarm = AlarmForLongExperiments;
        _snapDetailedLogging = DetailedLogging;
    }

    /// <summary>
    /// Puts back the values of the last snapshot.
    /// </summary>
    internal static void RestoreSnapshot()
    {
        Resolution = _snapResolution;
        Shuttertime = _snapShuttertime;
        HideUiOnScreenshot = _snapHideUi;
        SavePictures = _snapSavePictures;
        ExitWarpWhenDone = _snapExitWarp;
        AlarmForLongExperiments = _snapAlarm;
        DetailedLogging = _snapDetailedLogging;
    }

    /// <summary>
    /// The toggle in the Skylab window: takes effect and is saved at once, also when the settings window is open (its Cancel does not undo it).
    /// </summary>
    /// <param name="value">True to stop time warp</param>
    internal static void SetExitWarpWhenDone(bool value)
    {
        ExitWarpWhenDone = value;
        _snapExitWarp = value;
        SaveSettings();
    }

    /// <summary>
    /// The alarm toggle in the Skylab window: takes effect and is saved at once, like SetExitWarpWhenDone.
    /// </summary>
    /// <param name="value">True to add alarms</param>
    internal static void SetAlarmForLongExperiments(bool value)
    {
        AlarmForLongExperiments = value;
        _snapAlarm = value;
        SaveSettings();
    }

    /// <summary>
    /// Back to the defaults; like the sliders, kept with Save and undone by Cancel or closing.
    /// </summary>
    internal static void ResetSettings()
    {
        Resolution = 1f;
        Shuttertime = 0.2f;
        HideUiOnScreenshot = true;
        SavePictures = true;
        ExitWarpWhenDone = true;
        AlarmForLongExperiments = false;
        DetailedLogging = false;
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