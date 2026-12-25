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

using LtScience.Utilities;
using UnityEngine;

namespace LtScience.Modules.Camera;

/// <remarks>
/// Switching the flight camera to the part's view and back, and keeping the part menu open
/// </remarks>
internal partial class HullCamera
{
    /// <summary>
    /// Remembers the flight camera as it is (parent, position, view and clip), to put it back when leaving the camera
    /// </summary>
    private static void SaveMainCamera()
    {
        _origParent = _cam.transform.parent;
        _origClip = UnityEngine.Camera.main.nearClipPlane;
        _origFoV = UnityEngine.Camera.main.fieldOfView;
        _origPosition = _cam.transform.localPosition;
        _origRotation = _cam.transform.localRotation;

        // Zoom and angle around the vessel: SetTarget would otherwise reset them (zoomed far out)
        _origDistance = _cam.Distance;
        _origPitch = _cam.camPitch;
        _origHeading = _cam.camHdg;

        // SetTargetNone switches to the Free mode
        _origMode = _cam.mode;
        _mainSaved = true;
    }

    /// <summary>
    /// Puts the flight camera back as it was and follows the active vessel again.
    /// Only when it was taken over: a picture by action group, without looking through the camera, changes nothing.
    /// </summary>
    private static void ToMainCamera()
    {
        if (_cam != null && _mainSaved)
        {
            _cam.transform.parent = _origParent;
            _cam.transform.localPosition = _origPosition;
            _cam.transform.localRotation = _origRotation;
            _cam.SetFoV(_origFoV);
            _cam.ActivateUpdate();

            if (FlightGlobals.ActiveVessel != null && HighLogic.LoadedSceneIsFlight)
                _cam.SetTarget(FlightGlobals.ActiveVessel.transform, FlightCamera.TargetMode.Vessel);

            _cam.SetDistanceImmediate(_origDistance);
            _cam.camPitch = _origPitch;
            _cam.camHdg = _origHeading;

            // Not with setMode: that also resets how far the view was moved with the middle mouse button
            _cam.mode = _origMode;

            if (UnityEngine.Camera.main != null)
                UnityEngine.Camera.main.nearClipPlane = _origClip;

            _origParent = null;
            _mainSaved = false;
        }

        ViewfinderBars.Hide();

        if (_currentCamera != null)
            _currentCamera._ltCamActive = false;

        _currentCamera = null;
    }

    /// <summary>
    /// Back to the flight view from the camera that is in use, if any
    /// </summary>
    private static void LeaveCamera()
    {
        if (_currentCamera == null)
            return;

        ToMainCamera();
    }

    /// <summary>
    /// Toggles looking through this camera; FixedUpdate does the actual camera move
    /// </summary>
    private void ActivateCamera()
    {
        if (part.State == PartStates.DEAD)
            return;

        if (_ltCamActive)
        {
            ToMainCamera();
            return;
        }

        if (!CanObserve(out string reason))
        {
            Utils.DisplayScreenMsg(reason);
            return;
        }

        // Switching straight from another camera: that one stops, or both would move the flight camera
        if (_currentCamera != null && _currentCamera != this)
            _currentCamera._ltCamActive = false;

        LeaveHullcam();

        _currentCamera = this;
        _ltCamActive = true;
        _anomalyShown = null;
    }

    /// <summary>
    /// Reopens this camera's part menu when it was closed while looking through the camera (checked twice a second):
    /// without it there is no button to take a picture or to go back to the flight view
    /// </summary>
    private void KeepMenuOpen()
    {
        if (Time.realtimeSinceStartup < _nextMenuCheck)
            return;

        _nextMenuCheck = Time.realtimeSinceStartup + 0.5f;
        UIPartActionController paw = UIPartActionController.Instance;

        if (paw != null && paw.GetItem(part, false) == null)
            paw.SpawnPartActionWindow(part);
    }
}