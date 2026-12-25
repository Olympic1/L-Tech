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
using System.Reflection;
using LtScience.Utilities;
using UnityEngine;

namespace LtScience.Modules.Camera;

/// <remarks>
/// Living together with HullcamVDS (optional, found at runtime). Its own module may look through the cameras and zoom the digital one and the telescopes, within their lens
/// </remarks>
internal partial class HullCamera
{
    private const string HullcamClass = "MuMechModuleHullCamera";
    private const string HullcamPartModule = "MuMechModuleHullCameraZoom";
    private const string HullcamCurrentField = "sCurrentCamera";
    private const string HullcamToggleEvent = "ActivateCamera";
    private const string HullcamEnabledField = "camEnabled";

    // The angle of view HullcamVDS uses, and the limits of its zoom
    private const string HullcamViewField = "cameraFoV";
    private const string HullcamMinViewField = "cameraFoVMin";
    private const string HullcamMaxViewField = "cameraFoVMax";

    // The HullcamVDS camera that is looked through; null when that mod is not installed
    private static FieldInfo _hullcamCurrent;
    private static bool _hullcamChecked;

    // The HullcamVDS module on this part, and the angle of view it was given last
    private PartModule _hullcam;
    private float _hullcamFoV;

    /// <summary>
    /// The viewfinder bars are shown for HullcamVDS
    /// </summary>
    private bool _hullcamBars;

    /// <summary>
    /// HullcamVDS skips this telescope while cycling, because it can't look now
    /// </summary>
    private bool _hullcamSkips;

    /// <summary>
    /// The camera HullcamVDS looks through now, on any part; null when there is none
    /// </summary>
    private static PartModule HullcamCurrent => _hullcamCurrent?.GetValue(null) as PartModule;

    /// <summary>
    /// Whether HullcamVDS shows the view through this camera now (not in the map or inside the vessel)
    /// </summary>
    private bool HullcamLooks => _hullcam != null && HullcamCurrent == _hullcam && CameraManager.Instance != null && CameraManager.Instance.currentCameraMode == CameraManager.CameraMode.Flight;

    /// <summary>
    /// Finds HullcamVDS and its module on this part
    /// </summary>
    private void SetupHullcam()
    {
        if (!_hullcamChecked)
        {
            _hullcamChecked = true;
            Type type = AssemblyLoader.GetClassByName(typeof(PartModule), HullcamClass);
            _hullcamCurrent = type?.GetField(HullcamCurrentField, BindingFlags.Public | BindingFlags.Static);
        }

        if (_hullcamCurrent == null)
            return;

        _hullcam = part.Modules.Contains(HullcamPartModule) ? part.Modules[HullcamPartModule] : null;

        // Before the FixedUpdate of any part: HullcamVDS then remembers the normal flight view, not the view through our camera
        TimingManager.FixedUpdateAdd(TimingManager.TimingStage.ObscenelyEarly, YieldToHullcam);
    }

    /// <summary>
    /// Stops watching HullcamVDS; no viewfinder bars left over when this part is gone
    /// </summary>
    private void RemoveHullcam()
    {
        if (_hullcamBars)
            ViewfinderBars.Hide();

        TimingManager.FixedUpdateRemove(TimingManager.TimingStage.ObscenelyEarly, YieldToHullcam);
    }

    /// <summary>
    /// Keeps the angle of view the same in HullcamVDS and in this camera. HullcamVDS can zoom the digital camera and the telescopes within their own lens;
    /// on the film camera both ends of its zoom range are the angle of the lens, so its zoom does nothing.
    /// </summary>
    private void SyncHullcamView()
    {
        if (_hullcam == null)
            return;

        bool canZoom = TryZoom(out float min, out float max);

        // HullcamVDS zoomed since the last time: this camera follows (0: it was not given an angle yet)
        if (canZoom && _hullcamFoV > 0f)
        {
            float view = _hullcam.Fields.GetValue<float>(HullcamViewField);

            if (view != _hullcamFoV)
                ZoomTo((float)FocalLength(SensorHalfHeight, view), min, max);
        }

        if (_hullcamFoV == CameraFoV && _hullcam.Fields.GetValue<float>(HullcamViewField) == CameraFoV)
            return;

        _hullcamFoV = CameraFoV;
        _hullcam.Fields.SetValue(HullcamMinViewField, canZoom ? (float)ViewAngle(SensorHalfHeight, max) : _hullcamFoV);
        _hullcam.Fields.SetValue(HullcamMaxViewField, canZoom ? (float)ViewAngle(SensorHalfHeight, min) : _hullcamFoV);
        _hullcam.Fields.SetValue(HullcamViewField, _hullcamFoV);
    }

    /// <summary>
    /// The viewfinder bars also while HullcamVDS looks through this camera; not in the map or inside the vessel, nor while a picture is taken
    /// </summary>
    private void UpdateHullcamBars()
    {
        if (_hullcam == null)
            return;

        bool show = PictureAspect > 0f && !_takingPic && HullcamLooks;

        if (show)
            ViewfinderBars.Show(PictureAspect);
        else if (_hullcamBars)
            ViewfinderBars.Hide();

        _hullcamBars = show;
    }

    /// <summary>
    /// Fine pointing while HullcamVDS looks through this telescope: HullcamVDS itself only looks straight ahead.
    /// Only after it moved the flight camera to this part; before that, it still has to remember the normal view.
    /// </summary>
    private void AimHullcam()
    {
        if (finePointing <= 0f || !HullcamLooks)
            return;

        if (_cam == null)
            _cam = FlightCamera.fetch;

        if (_cam != null && _cam.transform.parent == part.transform)
            AimCamera();
    }

    /// <summary>
    /// The lens cover and the atmosphere stop HullcamVDS too: it leaves a telescope that can't look, and skips it while cycling through the cameras
    /// </summary>
    private void CheckHullcamTelescope()
    {
        if (_hullcam == null || !IsTelescope)
            return;

        bool canObserve = CanObserve(out string reason);

        if (!canObserve && !_takingPic && HullcamLooks)
        {
            Utils.DisplayScreenMsg(reason);
            LeaveHullcam();
        }

        // A camera the player disabled in HullcamVDS stays disabled
        if (!canObserve && _hullcam.Fields.GetValue<bool>(HullcamEnabledField))
        {
            _hullcam.Fields.SetValue(HullcamEnabledField, false);
            _hullcamSkips = true;
        }
        else if (canObserve && _hullcamSkips)
        {
            _hullcam.Fields.SetValue(HullcamEnabledField, true);
            _hullcamSkips = false;
        }
    }

    /// <summary>
    /// HullcamVDS started looking through a camera: this one stops, or both would move the flight camera
    /// </summary>
    private void YieldToHullcam()
    {
        CheckHullcamTelescope();

        if (ltCamActive && _currentCamera == this && HullcamCurrent != null)
            LeaveCamera();
    }

    /// <summary>
    /// Leaves the HullcamVDS camera that is looked through, if any, before this one takes over the flight camera
    /// </summary>
    private static void LeaveHullcam()
    {
        PartModule current = HullcamCurrent;

        if (current != null)
            current.Events[HullcamToggleEvent]?.Invoke();
    }
}