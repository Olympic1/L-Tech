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
using LtScience.Utilities;
using UnityEngine;

namespace LtScience.Windows
{
    /// <summary>
    /// Settings window (stock PopupDialog), opened with the L-Tech toolbar button: hull camera
    /// screenshot options, with save, cancel and reset buttons. Closing without Save drops the changes.
    /// </summary>
    internal static class WindowSettings
    {
        private const string DialogName = "LTechSettings";
        private const float Width = 300f;
        private const float SliderHeight = 20f;

        private static PopupDialog _dialog;

        // Where the window was last, so it opens there again (screen position, for this game session)
        private static Vector3? _position;

        // Destroyed dialogs (scene change) compare equal to null in Unity
        internal static bool IsOpen { get { return _dialog != null; } }

        // Lets Addon switch the toolbar button off when Save or Cancel closes the window
        internal static Callback OnClosedByWindow;

        /// <summary>Opens the window; the current values are kept for Cancel.</summary>
        internal static void Open()
        {
            if (IsOpen)
                return;

            Settings.TakeSnapshot();
            Spawn();
        }

        /// <summary>Closes the window. Unless <paramref name="keepChanges"/>, unsaved changes are reverted.</summary>
        internal static void Close(bool keepChanges = false)
        {
            if (!IsOpen)
                return;

            if (!keepChanges)
                Settings.RestoreSnapshot();
            Dismiss();
        }

        // Hidden with the rest of the UI (F2)
        internal static void SetVisible(bool visible)
        {
            if (IsOpen)
                _dialog.gameObject.SetActive(visible);
        }

        private static void Dismiss()
        {
            _position = _dialog.RTrf.position;
            PopupDialog dialog = _dialog;
            _dialog = null;
            dialog.Dismiss();
        }

        private static void Spawn()
        {
            var dialog = new MultiOptionDialog(DialogName, "", Localizer.Format("#autoLOC_LTech_Settings_001"), HighLogic.UISkin, Width,
                new DialogGUIVerticalLayout(
                    // Screenshot
                    new DialogGUILabel("<b>" + Localizer.Format("#autoLOC_LTech_Settings_004") + "</b>", true),
                    new DialogGUIToggle(() => Settings.hideUiOnScreenshot, Localizer.Format("#autoLOC_LTech_Settings_005"), b => Settings.hideUiOnScreenshot = b)
                    {
                        tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_005")
                    },
                    new DialogGUISpace(6),

                    // Camera: resolution in whole steps (the only sizes a screenshot can be taken at) and shutter time
                    new DialogGUILabel("<b>" + Localizer.Format("#autoLOC_LTech_Settings_006") + "</b>", true),
                    new DialogGUILabel(ResolutionText, true) { tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_007a") },
                    new DialogGUISlider(() => Settings.resolution, Settings.minResolution, Settings.maxResolution, true, Width - 20, SliderHeight,
                        v => Settings.resolution = v)
                    {
                        tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_007b")
                    },
                    new DialogGUILabel(() => Localizer.Format("#autoLOC_LTech_Settings_008", Settings.shuttertime.ToString("0.#")), true)
                    {
                        tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_008a")
                    },
                    new DialogGUISlider(() => Settings.shuttertime, Settings.minShuttertime, Settings.maxShuttertime, false, Width - 20, SliderHeight,
                        v => Settings.shuttertime = Mathf.Round(v * 10f) / 10f)
                    {
                        tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_008b")
                    },
                    new DialogGUISpace(6),

                    new DialogGUIHorizontalLayout(
                        new DialogGUIButton(Localizer.Format("#autoLOC_LTech_Settings_009"), OnSave, false)
                        {
                            tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_009")
                        },
                        new DialogGUIButton(Localizer.Format("#autoLOC_LTech_Settings_010"), OnCancel, false)
                        {
                            tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_010")
                        },
                        new DialogGUIButton(Localizer.Format("#autoLOC_LTech_Settings_011"), OnReset, false)
                        {
                            tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_011")
                        })));

            PopupDialog spawned = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dialog, false, HighLogic.UISkin, false);
            _dialog = spawned;
            if (_position.HasValue)
                _dialog.RTrf.position = _position.Value;
            spawned.onDestroy.AddListener(() => OnDialogDestroyed(spawned));
        }

        // Closed by the game itself (Escape): same as Cancel. Our own Dismiss clears _dialog first, so it does not count.
        private static void OnDialogDestroyed(PopupDialog dialog)
        {
            if (!ReferenceEquals(_dialog, dialog))
                return;

            _dialog = null;
            Settings.RestoreSnapshot();
            OnClosedByWindow?.Invoke();
        }

        private static string ResolutionText()
        {
            return Localizer.Format("#autoLOC_LTech_Settings_007", (100 * Settings.resolution).ToString("0"),
                (Settings.resolution * Screen.width).ToString("0"), (Settings.resolution * Screen.height).ToString("0"));
        }

        // Save: write the file and close; the saved values stay
        private static void OnSave()
        {
            Settings.SaveSettings();
            Close(true);
            OnClosedByWindow?.Invoke();
        }

        // Cancel: back to the values from when the window was opened
        private static void OnCancel()
        {
            Close();
            OnClosedByWindow?.Invoke();
        }

        // Reset: defaults, still undone by Cancel. The sliders only read their value when created, so the window is rebuilt.
        private static void OnReset()
        {
            Settings.ResetSettings();
            Dismiss();
            Spawn();
        }
    }
}
