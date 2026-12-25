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
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KSP.Localization;
using UnityEngine;

namespace LtScience.Modules.Camera;

/// <remarks>
/// The zoom lens, the filters and the lenses to choose from in the editor (with their cost and mass)
/// </remarks>
internal partial class HullCamera
{
    #region Zoom and filters

    /// <summary>
    /// Whether the camera has a zoom lens
    /// </summary>
    private bool HasZoom => TryZoom(out _, out _);

    /// <summary>
    /// The shortest and longest focal length of the zoom lens, from "min, max"
    /// </summary>
    /// <param name="min">Gets the shortest focal length in mm</param>
    /// <param name="max">Gets the longest focal length in mm</param>
    /// <returns>True when the camera has a zoom lens</returns>
    private bool TryZoom(out float min, out float max)
    {
        string[] range = zoom.Split(',');
        min = max = 0f;

        return range.Length == 2
            && float.TryParse(range[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out min)
            && float.TryParse(range[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out max)
            && min > 0f && max >= min;
    }

    /// <summary>
    /// The zoom slider covers the lens; a camera saved without a focal length starts at the shortest
    /// </summary>
    private void SetupZoom()
    {
        BaseField field = Fields[nameof(focal)];
        bool hasZoom = TryZoom(out float min, out float max);

        field.guiActive = field.guiActiveEditor = hasZoom && !longZoom;

        foreach (string fieldName in new[] { nameof(zoomLevel), nameof(focalText) })
            Fields[fieldName].guiActive = Fields[fieldName].guiActiveEditor = hasZoom && longZoom;

        if (!hasZoom)
            return;

        if (longZoom)
        {
            SetupLongZoom();
            return;
        }

        focal = focal <= 0f ? min : Mathf.Clamp(focal, min, max);

        foreach (UI_Control control in new[] { field.uiControlEditor, field.uiControlFlight })
        {
            if (control is UI_FloatRange range)
            {
                range.minValue = min;
                range.maxValue = max;
            }
        }
    }

    /// <summary>
    /// Whether there are filters to choose from
    /// </summary>
    private bool HasFilters => !string.IsNullOrEmpty(filters);

    /// <summary>
    /// The filters of the config list (color, bw, sepia), in their order
    /// </summary>
    /// <returns>The filters</returns>
    private List<string> FilterList()
    {
        return [.. filters.Split(',').Select(f => f.Trim()).Where(f => f.Length > 0)];
    }

    /// <summary>
    /// The localized name of a filter
    /// </summary>
    /// <param name="tone">The filter: color, bw or sepia</param>
    /// <returns>Its name for the player</returns>
    private static string FilterName(string tone)
    {
        return Localizer.Format("#autoLOC_LTech_Hullcam_Filter_" + tone);
    }

    /// <summary>
    /// Fills the filter choice, in the editor and in flight
    /// </summary>
    private void SetupFilters()
    {
        BaseField field = Fields[nameof(filter)];

        if (!HasFilters)
        {
            field.guiActive = false;
            field.guiActiveEditor = false;
            return;
        }

        List<string> list = FilterList();

        if (!list.Contains(filter))
            filter = list[0];

        foreach (UI_Control control in new[] { field.uiControlEditor, field.uiControlFlight })
        {
            if (control is UI_ChooseOption choose)
            {
                choose.options = [.. list];
                choose.display = [.. list.Select(FilterName)];
            }
        }
    }

    #endregion
    
    #region Lenses

    /// <summary>
    /// Whether there are lenses to choose from
    /// </summary>
    private bool HasLenses => !string.IsNullOrEmpty(lenses);

    /// <summary>
    /// Vertical view in degrees: from the lens (a square frame, so the same horizontally), or the fixed view without lenses
    /// </summary>
    private float CameraFoV => HasZoom ? (float)ViewAngle(SensorHalfHeight, focal) : HasLenses && TryFocal(lens, out double lensFocal) ? (float)FieldOfView(lensFocal) : FixedFoV;

    /// <summary>
    /// Angle of view in degrees of a lens on the square film frame
    /// </summary>
    /// <param name="focal">The focal length in mm</param>
    /// <returns>The angle in degrees</returns>
    private static double FieldOfView(double focal)
    {
        return ViewAngle(FrameHalfSize, focal);
    }

    /// <summary>
    /// Angle of view in degrees across a frame of this half size, both in mm
    /// </summary>
    /// <param name="halfSize">Half the size of the frame in mm</param>
    /// <param name="focal">The focal length in mm</param>
    /// <returns>The angle in degrees</returns>
    private static double ViewAngle(double halfSize, double focal)
    {
        return 2.0 * Math.Atan(halfSize / focal) * 180.0 / Math.PI;
    }

    /// <summary>
    /// The focal length in mm that gives this angle of view in degrees: the reverse of ViewAngle
    /// </summary>
    /// <param name="halfSize">Half the size of the frame in mm</param>
    /// <param name="angle">The angle of view in degrees</param>
    /// <returns>The focal length in mm</returns>
    private static double FocalLength(double halfSize, double angle)
    {
        return halfSize / Math.Tan(angle * Math.PI / 360.0);
    }

    /// <summary>
    /// Reads a focal length in mm; false when it is not a positive number
    /// </summary>
    /// <param name="text">The text to read</param>
    /// <param name="focal">Gets the focal length in mm</param>
    /// <returns>True when it is a positive number</returns>
    private static bool TryFocal(string text, out double focal)
    {
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out focal) && focal > 0;
    }

    /// <summary>
    /// The lenses of the config list, in their order
    /// </summary>
    /// <returns>The focal lengths in mm, as text</returns>
    private List<string> LensList()
    {
        return [.. lenses.Split(',').Select(l => l.Trim()).Where(l => l.Length > 0)];
    }

    /// <summary>
    /// The lenses this game may use: those without an upgrade, and those whose upgrade is unlocked (in R&amp;D, or always where the game has no upgrades)
    /// </summary>
    /// <returns>The focal lengths in mm, as text</returns>
    private List<string> AvailableLenses()
    {
        return [.. LensList().Where(l =>
        {
            string upgrade = PairText(lensUpgrades, l);

            return string.IsNullOrEmpty(upgrade) || PartUpgradeManager.Handler == null || PartUpgradeManager.Handler.IsUnlocked(upgrade);
        })];
    }

    /// <summary>
    /// The text for a lens from "focal length: text" pairs, empty when it is not listed
    /// </summary>
    /// <param name="pairs">The config list</param>
    /// <param name="key">The focal length, or for a film list the resource</param>
    /// <returns>The text, or empty</returns>
    private static string PairText(string pairs, string key)
    {
        foreach (string pair in pairs.Split(','))
        {
            string[] kv = pair.Split(':');

            if (kv.Length == 2 && kv[0].Trim() == key)
                return kv[1].Trim();
        }

        return string.Empty;
    }

    /// <summary>
    /// The value for the chosen lens from "focal length: value" pairs, 0 when it is not listed
    /// </summary>
    /// <param name="pairs">The config list</param>
    /// <returns>The value, or 0</returns>
    private float LensValue(string pairs)
    {
        return float.TryParse(PairText(pairs, lens), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : 0f;
    }

    /// <summary>
    /// Fills the lens choice in the editor ("80 mm (37.9°)"). A craft with a lens that is not available (yet) gets the standard lens.
    /// </summary>
    /// <param name="state">Where the part starts (editor, flight, ...)</param>
    private void SetupLenses(StartState state)
    {
        BaseField field = Fields[nameof(lens)];

        if (!HasLenses)
        {
            field.guiActiveEditor = false;
            return;
        }

        List<string> list = AvailableLenses();

        if (state == StartState.Editor && !list.Contains(lens))
            lens = list.Contains(DefaultLens) ? DefaultLens : list[0];

        UI_ChooseOption choose = (UI_ChooseOption)field.uiControlEditor;
        choose.options = [.. list];
        choose.display = [.. list.Select(l => TryFocal(l, out double lensFocal) ? Localizer.Format("#autoLOC_LTech_Hullcam_LensOption", l, FieldOfView(lensFocal).ToString("0.#", CultureInfo.CurrentCulture)) : l)];
        choose.onFieldChanged = OnLensChanged;
    }

    /// <summary>
    /// Cost and mass follow the lens: let the editor recalculate them
    /// </summary>
    /// <param name="field">The lens field</param>
    /// <param name="oldValue">The lens before the change</param>
    private void OnLensChanged(BaseField field, object oldValue)
    {
        if (HighLogic.LoadedSceneIsEditor && EditorLogic.fetch != null)
            GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
    }

    /// <summary>
    /// The extra cost of the chosen lens
    /// </summary>
    /// <param name="defaultCost">The cost of the part without its modules</param>
    /// <param name="sit">When the part is staged (not used)</param>
    /// <returns>The cost to add</returns>
    public float GetModuleCost(float defaultCost, ModifierStagingSituation sit)
    {
        return HasLenses ? LensValue(lensCosts) : 0f;
    }

    /// <summary>
    /// The lens cost is fixed once the lens is chosen
    /// </summary>
    /// <returns>Always fixed</returns>
    public ModifierChangeWhen GetModuleCostChangeWhen()
    {
        return ModifierChangeWhen.FIXED;
    }

    /// <summary>
    /// The extra mass of the chosen lens
    /// </summary>
    /// <param name="defaultMass">The mass of the part without its modules</param>
    /// <param name="sit">When the part is staged (not used)</param>
    /// <returns>The mass to add in t</returns>
    public float GetModuleMass(float defaultMass, ModifierStagingSituation sit)
    {
        return HasLenses ? LensValue(lensMasses) : 0f;
    }

    /// <summary>
    /// The lens mass is fixed once the lens is chosen
    /// </summary>
    /// <returns>Always fixed</returns>
    public ModifierChangeWhen GetModuleMassChangeWhen()
    {
        return ModifierChangeWhen.FIXED;
    }

    #endregion
}