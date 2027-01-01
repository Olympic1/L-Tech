/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2027, Arne Peirs (Olympic1)
 * Copyright © 2016-2027, Jonathan Bayer (linuxgurugamer)
 *
 * Kerbal Space Program is Copyright © 2011-2022 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 *
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2027, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System.Globalization;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;

namespace LtScience.Windows;

/// <summary>
/// Settings window (stock PopupDialog), opened with the L-Tech toolbar button: hull camera screenshot options, with save, cancel and reset buttons.
/// Closing without Save drops the changes.
/// </summary>
internal static class WindowSettings
{
    // The name of the dialog (also its remembered position), and sizes in pixels
    private const string DialogName = "LTechSettings";
    private const float Width = 300f;
    private const float ContentWidth = Width - WindowTracker.DialogMargins;
    private const float SliderHeight = 20f;

    /// <summary>
    /// The open window, or null
    /// </summary>
    private static PopupDialog _dialog;

    /// <summary>
    /// Lets Addon switch the toolbar button off when Save or Cancel closes the window.
    /// </summary>
    internal static Callback OnClosedByWindow;

    /// <summary>
    /// Destroyed dialogs (scene change) compare equal to null in Unity.
    /// </summary>
    internal static bool IsOpen => _dialog != null;

    /// <summary>
    /// Opens the window; the current values are kept for Cancel.
    /// </summary>
    internal static void Open()
    {
        if (IsOpen)
            return;

        Settings.TakeSnapshot();
        Spawn();
    }

    /// <summary>
    /// Closes the window.
    /// </summary>
    /// <param name="keepChanges">If true, keeps the changes; otherwise, reverts them.</param>
    internal static void Close(bool keepChanges = false)
    {
        if (!IsOpen)
            return;

        if (!keepChanges)
            Settings.RestoreSnapshot();

        Dismiss();
    }

    /// <summary>
    /// Hidden with the rest of the UI (F2).
    /// </summary>
    /// <param name="visible">False to hide the window</param>
    internal static void SetVisible(bool visible)
    {
        if (IsOpen)
            _dialog.gameObject.SetActive(visible);
    }

    /// <summary>
    /// Closes the window.
    /// </summary>
    private static void Dismiss()
    {
        PopupDialog dialog = _dialog;
        _dialog = null;
        dialog.Dismiss();
    }

    /// <summary>
    /// Builds and opens the window: screenshot, camera, Skylab and troubleshooting settings, with Save, Cancel and Reset.
    /// </summary>
    private static void Spawn()
    {
        MultiOptionDialog dialog = new(DialogName, "", Localizer.Format("#autoLOC_LTech_Settings_001"),
            HighLogic.UISkin, WindowTracker.GetRect(DialogName, Width),
            new DialogGUIVerticalLayout(
                // Screenshot: save the pictures, hide UI
                new DialogGUILabel("<b>" + Localizer.Format("#autoLOC_LTech_Settings_002") + "</b>", true),
                new DialogGUIToggle(() => Settings.SavePictures, Localizer.Format("#autoLOC_LTech_Settings_012"), b => Settings.SavePictures = b)
                {
                    tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_012")
                },
                new DialogGUIToggle(() => Settings.HideUiOnScreenshot, Localizer.Format("#autoLOC_LTech_Settings_003"), b => Settings.HideUiOnScreenshot = b)
                {
                    tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_003")
                },
                new DialogGUISpace(6),

                // Camera: resolution in whole steps (the only sizes a screenshot can be taken at) and shutter time
                new DialogGUILabel("<b>" + Localizer.Format("#autoLOC_LTech_Settings_004") + "</b>", true),
                new DialogGUILabel(ResolutionText, true)
                {
                    tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_005a")
                },
                new DialogGUISlider(() => Settings.Resolution, Settings.MinResolution, Settings.MaxResolution, true, ContentWidth, SliderHeight, v => Settings.Resolution = v)
                {
                    tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_005b")
                },
                new DialogGUILabel(() => Localizer.Format("#autoLOC_LTech_Settings_006", Settings.Shuttertime.ToString("0.#", CultureInfo.CurrentCulture)), true)
                {
                    tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_006a")
                },
                new DialogGUISlider(() => Settings.Shuttertime, Settings.MinShuttertime, Settings.MaxShuttertime, false, ContentWidth, SliderHeight, v => Settings.Shuttertime = Mathf.Round(v * 10f) / 10f)
                {
                    tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_006b")
                },
                new DialogGUISpace(6),

                // Skylab: stop warp, alarm
                new DialogGUILabel("<b>" + Localizer.Format("#autoLOC_LTech_Settings_011") + "</b>", true),
                new DialogGUIToggle(() => Settings.ExitWarpWhenDone, Localizer.Format("#autoLOC_LTech_Settings_010"), b => Settings.ExitWarpWhenDone = b)
                {
                    tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_010")
                },
                new DialogGUIToggle(() => Settings.AlarmForLongExperiments, Localizer.Format("#autoLOC_LTech_Settings_015"), b => Settings.AlarmForLongExperiments = b)
                {
                    tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_015")
                },
                new DialogGUISpace(6),

                // Troubleshooting: detailed logging
                new DialogGUILabel("<b>" + Localizer.Format("#autoLOC_LTech_Settings_013") + "</b>", true),
                new DialogGUIToggle(() => Settings.DetailedLogging, Localizer.Format("#autoLOC_LTech_Settings_014"), b => Settings.DetailedLogging = b)
                {
                    tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_014")
                },
                new DialogGUISpace(6),

                // Buttons
                new DialogGUIHorizontalLayout(
                    // Save
                    new DialogGUIButton(Localizer.Format("#autoLOC_LTech_Settings_007"), OnSave, false)
                    {
                        tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_007")
                    },
                    // Cancel
                    new DialogGUIButton(Localizer.Format("#autoLOC_LTech_Settings_008"), OnCancel, false)
                    {
                        tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_008")
                    },
                    // Reset to defaults
                    new DialogGUIButton(Localizer.Format("#autoLOC_LTech_Settings_009"), OnReset, false)
                    {
                        tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_009")
                    }
                )
            )
        );

        PopupDialog spawned = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dialog, false, HighLogic.UISkin, false);
        _dialog = spawned;
        Utils.AddTooltips(dialog.Options);

        WindowTracker.Track(DialogName, spawned);
        spawned.onDestroy.AddListener(() => OnDialogDestroyed(spawned));
    }

    /// <summary>
    /// Closed by the game itself (Escape): same as Cancel. Our own Dismiss clears _dialog first, so it does not count.
    /// </summary>
    /// <param name="dialog">The closed dialog</param>
    private static void OnDialogDestroyed(PopupDialog dialog)
    {
        // Not with ==: to Unity a destroyed dialog equals null, so a dialog we closed ourselves would count too
        if (!ReferenceEquals(_dialog, dialog))
            return;

        _dialog = null;
        Settings.RestoreSnapshot();
        OnClosedByWindow?.Invoke();
    }

    /// <summary>
    /// The resolution line: the percentage and the picture size in pixels.
    /// </summary>
    /// <returns>The localized text</returns>
    private static string ResolutionText()
    {
        return Localizer.Format("#autoLOC_LTech_Settings_005", (100 * Settings.Resolution).ToString("0", CultureInfo.CurrentCulture), (Settings.Resolution * Screen.width).ToString("0", CultureInfo.CurrentCulture), (Settings.Resolution * Screen.height).ToString("0", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// Save: write the file and close; the saved values stay.
    /// </summary>
    private static void OnSave()
    {
        Settings.SaveSettings();
        Close(true);
        OnClosedByWindow?.Invoke();
    }

    /// <summary>
    /// Cancel: back to the values from when the window was opened.
    /// </summary>
    private static void OnCancel()
    {
        Close();
        OnClosedByWindow?.Invoke();
    }

    /// <summary>
    /// Reset: defaults, still undone by Cancel. The sliders only read their value when created, so the window is rebuilt.
    /// </summary>
    private static void OnReset()
    {
        Settings.ResetSettings();
        Dismiss();
        Spawn();
    }
}