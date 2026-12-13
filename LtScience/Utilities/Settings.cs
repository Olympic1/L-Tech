/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2018, Arne Peirs (Olympic1)
 * Copyright © 2016-2018, Jonathan Bayer (linuxgurugamer)
 * 
 * Kerbal Space Program is Copyright © 2011-2018 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 * 
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2018, Arne Peirs (Olympic1)
 * 
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using KSP.Localization;
using System.Globalization;
using System.IO;
using LtScience.Windows;
using UnityEngine;

namespace LtScience.Utilities
{
    /// <summary>
    /// Player settings that are not per savegame (camera screenshot options, window position),
    /// stored in GameData/LTech/PluginData/Settings.cfg. Per-savegame options are in StockSettings.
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

#endregion

#region Methods

        // Reads the file once; an empty node when it does not exist yet
        private static ConfigNode LoadSettingsFile()
        {
            return settings ?? (settings = ConfigNode.Load(settingsFile) ?? new ConfigNode());
        }

        internal static void LoadSettings()
        {
            if (settings == null)
                LoadSettingsFile();

            if (settings != null)
            {
                ConfigNode windowsNode = settings.HasNode("LT_Windows") ? settings.GetNode("LT_Windows") : settings.AddNode("LT_Windows");
                ConfigNode settingsNode = settings.HasNode("LT_Settings") ? settings.GetNode("LT_Settings") : settings.AddNode("LT_Settings");

                // Load window positions
                WindowSettings.position = GetRectangle(windowsNode, "SettingsPosition", WindowSettings.position);

                // Load settings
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

                // Set the loaded flag
                loaded = true;
            }

            // Force styles to refresh/load
            Style.Reset();

            // Lets make sure that the windows can be seen on the screen
            Addon.RepositionWindows();
        }

        // Writes the settings, but only after they were loaded and from the scenes where they can change
        internal static void SaveSettings()
        {
            if (loaded && (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsFlight))
            {
                if (settings == null)
                    settings = LoadSettingsFile();

                ConfigNode windowsNode = settings.HasNode("LT_Windows") ? settings.GetNode("LT_Windows") : settings.AddNode("LT_Windows");
                ConfigNode settingsNode = settings.HasNode("LT_Settings") ? settings.GetNode("LT_Settings") : settings.AddNode("LT_Settings");

                // Save window positions
                WriteRectangle(windowsNode, "SettingsPosition", WindowSettings.position);

                // Save settings
                WriteValue(settingsNode, "Resolution", resolution.ToString("0", CultureInfo.InvariantCulture));
                WriteValue(settingsNode, "Shuttertime", shuttertime.ToString("0.#", CultureInfo.InvariantCulture));

                WriteValue(settingsNode, "HideUIOnScreenshot", hideUiOnScreenshot);

                if (!Directory.Exists(settingsPath))
                    Directory.CreateDirectory(settingsPath);

                settings.Save(settingsFile);
            }
        }

        // Values from when the settings window was opened, for its Cancel button
        private static float _snapResolution = 1f;
        private static float _snapShuttertime = 0.2f;
        private static bool _snapHideUi;

        internal static void TakeSnapshot()
        {
            _snapResolution = resolution;
            _snapShuttertime = shuttertime;
            _snapHideUi = hideUiOnScreenshot;
        }

        internal static void RestoreSnapshot()
        {
            resolution = _snapResolution;
            shuttertime = _snapShuttertime;
            hideUiOnScreenshot = _snapHideUi;
        }

        // Back to the defaults; like the sliders, kept with Save and undone by Cancel or closing
        internal static void ResetSettings()
        {
            resolution = 1f;
            shuttertime = 0.2f;
            hideUiOnScreenshot = false;
        }

        // Reads a window rectangle; missing or invalid values keep the given default
        private static Rect GetRectangle(ConfigNode node, string name, Rect value)
        {
            Rect thisRect = new Rect();
            try
            {
                ConfigNode rectNode = node.HasNode(name) ? node.GetNode(name) : node.AddNode(name);
                thisRect.x = rectNode.HasValue("x") ? int.Parse(rectNode.GetValue("x")) : value.x;
                thisRect.y = rectNode.HasValue("y") ? int.Parse(rectNode.GetValue("y")) : value.y;
                thisRect.width = rectNode.HasValue("width") ? int.Parse(rectNode.GetValue("width")) : value.width;
                thisRect.height = rectNode.HasValue("height") ? int.Parse(rectNode.GetValue("height")) : value.height;
            }
            catch
            {
                thisRect = value;
            }

            return thisRect;
        }

        private static void WriteRectangle(ConfigNode node, string name, Rect value)
        {
            ConfigNode rectNode = node.HasNode(name) ? node.GetNode(name) : node.AddNode(name);
            WriteValue(rectNode, "x", (int)value.x);
            WriteValue(rectNode, "y", (int)value.y);
            WriteValue(rectNode, "width", (int)value.width);
            WriteValue(rectNode, "height", (int)value.height);
        }

        private static void WriteValue(ConfigNode node, string name, object value)
        {
            if (node.HasValue(name))
                node.RemoveValue(name);

            node.AddValue(name, value.ToString());
        }

#endregion
    }
}
