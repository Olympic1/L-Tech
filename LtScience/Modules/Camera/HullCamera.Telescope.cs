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
using KSP.Localization;
using UnityEngine;

namespace LtScience.Modules.Camera;

/// <remarks>
/// What only the telescopes use: the long zoom, fine pointing at the target, the lens cover and working only outside an atmosphere
/// </remarks>
internal partial class HullCamera
{
    /// <summary>
    /// The lens cover, if the telescope has one
    /// </summary>
    private ModuleAnimateGeneric _lid;

    /// <summary>
    /// Finds the lens cover and shows the pointing line and "Control from here" only on a telescope
    /// </summary>
    private void SetupTelescope()
    {
        Fields[nameof(pointingText)].guiActive = finePointing > 0f;
        Events[nameof(ControlFromHereEvent)].guiActive = finePointing > 0f;

        if (lidAnimation.Length > 0)
            _lid = part.FindModulesImplementing<ModuleAnimateGeneric>().Find(m => m.animationName == lidAnimation);

        Fields[nameof(lidText)].guiActive = _lid != null;

        if (_lid == null)
            return;

        // Next to the line of the lens cover, "Status" alone does not say that it is about the solar panels
        foreach (ModuleDeployableSolarPanel panel in part.FindModulesImplementing<ModuleDeployableSolarPanel>())
            panel.Fields[nameof(panel.status)].guiName = Localizer.Format("#autoLOC_LTech_Telescope_Panels");
    }

    /// <summary>
    /// Whether this camera is a telescope: it only works outside an atmosphere
    /// </summary>
    internal bool IsTelescope => vacuumOnly;

    /// <summary>
    /// How big a planet or moon gets at most in the picture (0 to 1), fully zoomed in from this distance. Also works on the part prefab.
    /// </summary>
    /// <param name="radius">The radius of the planet or moon in m</param>
    /// <param name="distance">The distance to its middle in m</param>
    /// <returns>The size, 0 to 1; 0 without a zoom lens</returns>
    internal double LargestSize(double radius, double distance)
    {
        return TryZoom(out _, out float longest) ? Size(AngularRadius(radius, distance), ViewAngle(SensorHalfHeight, longest) / 2.0) : 0.0;
    }

    #region Long zoom

    /// <summary>
    /// The zoom slider of a telescope sets the focal length
    /// </summary>
    private void SetupLongZoom()
    {
        BaseField field = Fields[nameof(zoomLevel)];

        foreach (UI_Control control in new[] { field.uiControlEditor, field.uiControlFlight })
        {
            control.onFieldChanged = OnZoomLevelChanged;
            control.onSymmetryFieldChanged = OnZoomLevelChanged;
        }

        ApplyZoomLevel();
    }

    /// <summary>
    /// The player moved the zoom slider
    /// </summary>
    /// <param name="field">The zoom field</param>
    /// <param name="oldValue">The zoom level before the change</param>
    private void OnZoomLevelChanged(BaseField field, object oldValue)
    {
        ApplyZoomLevel();
    }

    /// <summary>
    /// The focal length at this zoom level: every step makes it longer by the same factor, so far and near zoom equally smoothly
    /// </summary>
    private void ApplyZoomLevel()
    {
        if (!TryZoom(out float min, out float max))
            return;

        focal = min * Mathf.Pow(max / min, Mathf.Clamp01(zoomLevel / 100f));
        focalText = Localizer.Format("#autoLOC_LTech_Telescope_FocalValue", Meters(focal), CameraFoV.ToString("0.###", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// Zooms to this focal length in mm, or the nearest step of the zoom slider
    /// </summary>
    /// <param name="length">The focal length wanted in mm</param>
    /// <param name="min">The shortest focal length of the lens in mm</param>
    /// <param name="max">The longest focal length of the lens in mm</param>
    private void ZoomTo(float length, float min, float max)
    {
        length = Mathf.Clamp(length, min, max);

        if (!longZoom)
        {
            focal = Mathf.Round(length);
            return;
        }

        zoomLevel = Mathf.Round(100f * Mathf.Log(length / min) / Mathf.Log(max / min));
        ApplyZoomLevel();
    }

    /// <summary>
    /// A focal length in mm as text in meters
    /// </summary>
    /// <param name="millimeters">The focal length in mm</param>
    /// <returns>The number for the player, without its unit</returns>
    private static string Meters(float millimeters)
    {
        return (millimeters / 1000f).ToString("0.##", CultureInfo.CurrentCulture);
    }

    #endregion

    #region Pointing

    /// <summary>
    /// The lens cover line in the part menu: open, closed or moving
    /// </summary>
    private void UpdateLidText()
    {
        if (_lid == null || part.PartActionWindow == null)
            return;

        if (IsLidOpen)
            lidText = Localizer.Format("#autoLOC_LTech_Telescope_LidOpen");
        else if (!_lid.animSwitch)
            lidText = Localizer.Format("#autoLOC_LTech_Telescope_LidOpening");
        else if (_lid.animTime > 0.01f)
            lidText = Localizer.Format("#autoLOC_LTech_Telescope_LidClosing");
        else
            lidText = Localizer.Format("#autoLOC_LTech_Telescope_LidShut");
    }

    /// <summary>
    /// Whether the lens cover is fully open, or there is none (animSwitch: closed or closing).
    /// Not with IsMoving: that also sees the solar panels move, which share the animation player of the model.
    /// </summary>
    private bool IsLidOpen => _lid == null || (!_lid.animSwitch && _lid.animTime >= 0.99f);

    /// <summary>
    /// Whether the telescope can look now; the reason why not is ready to show. An ordinary camera always can.
    /// </summary>
    /// <param name="reason">Why it cannot, null when it can</param>
    /// <returns>True when it can look</returns>
    private bool CanObserve(out string reason)
    {
        reason = null;

        if (vacuumOnly && vessel.mainBody.atmosphere && ScienceUtil.GetExperimentSituation(vessel) is not (ExperimentSituations.InSpaceLow or ExperimentSituations.InSpaceHigh))
            reason = Localizer.Format("#autoLOC_LTech_Telescope_VacuumOnly");
        else if (!IsLidOpen)
            reason = Localizer.Format("#autoLOC_LTech_Telescope_LidClosed");

        return reason == null;
    }

    /// <summary>
    /// The direction to the targeted planet or moon, when fine pointing can reach it from where the telescope looks
    /// </summary>
    /// <param name="eye">Where the camera is</param>
    /// <param name="look">Where the telescope itself points</param>
    /// <param name="toTarget">The direction to the middle of the target</param>
    /// <returns>True when the telescope follows its target</returns>
    private bool TryTrack(Vector3d eye, Vector3d look, out Vector3d toTarget)
    {
        toTarget = look;

        if (finePointing <= 0f)
            return false;

        CelestialBody target = TargetBody();

        if (target == null)
            return false;

        Vector3d direction = (target.position - eye).normalized;

        if (Vector3d.Angle(look, direction) > finePointing)
            return false;

        toTarget = direction;

        return true;
    }

    /// <summary>
    /// Turns the flight camera the way this camera looks; the top of the picture stays at the same side of the part
    /// </summary>
    private void AimCamera()
    {
        // Only a telescope can look another way than its part
        if (finePointing <= 0f)
        {
            _cam.transform.localRotation = Quaternion.LookRotation(cameraForward, cameraUp);
            return;
        }

        View(out _, out Vector3d look);
        _cam.transform.rotation = Quaternion.LookRotation(look, _cam.transform.parent.TransformDirection(cameraUp));
    }

    /// <summary>
    /// The pointing line in the part menu: the target it follows, or what to do to get it in view
    /// </summary>
    private void UpdatePointingText()
    {
        // Only seen in the part menu: no new text every frame while it is closed
        if (finePointing <= 0f || !HighLogic.LoadedSceneIsFlight || part.PartActionWindow == null)
            return;

        CelestialBody target = TargetBody();

        if (target == null)
        {
            pointingText = Localizer.Format("#autoLOC_LTech_Telescope_NoTarget");
            return;
        }

        View(out Vector3d eye, out Vector3d look);
        Vector3d to = target.position - eye;
        string targetName = target.displayName.LocalizeRemoveGender();

        if (Hidden(target, eye, to, to.magnitude))
            pointingText = Localizer.Format("#autoLOC_LTech_Telescope_Hidden", targetName);
        else if (TryTrack(eye, look, out _))
            pointingText = Localizer.Format("#autoLOC_LTech_Telescope_Following", targetName);
        else
            pointingText = Localizer.Format("#autoLOC_LTech_Telescope_TurnTo", targetName, Vector3d.Angle(look, to).ToString("0", CultureInfo.CurrentCulture));
    }

    #endregion
}