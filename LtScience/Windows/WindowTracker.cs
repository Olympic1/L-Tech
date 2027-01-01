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

using System.Collections.Generic;
using UnityEngine;

namespace LtScience.Windows;

/// <summary>
/// Follows an open stock PopupDialog. Remembers where it is on the screen, so that it opens there again (for this game session),
/// and keeps clicks on it away from the map: a window opened in flight stays open there, and the map partly reads the mouse directly.
/// KSP moves a new window to its starting position once its size is known, so a position set right after spawning is lost.
/// </summary>
internal class WindowTracker : MonoBehaviour
{
    /// <summary>
    /// Middle of the windows, as a fraction of the screen
    /// </summary>
    private static readonly Dictionary<string, Vector2> Positions = [];

    /// <summary>
    /// The space KSP keeps free in a dialog, left and right together, in pixels
    /// </summary>
    internal const float DialogMargins = 12f;

    /// <summary>
    /// Everything in the map that listens to clicks. Not CAMERACONTROLS: that also stops the camera from moving to its place when the map opens.
    /// </summary>
    private const ControlTypes MapControls = ControlTypes.MAP_UI | ControlTypes.TARGETING | ControlTypes.MANNODE_ADDEDIT | ControlTypes.MANNODE_DELETE;

    /// <summary>
    /// Several Skylab windows can be open, each with its own lock
    /// </summary>
    private string LockName => "LTechWindowLock_" + GetInstanceID();

    /// <summary>
    /// The controls locked now
    /// </summary>
    private ControlTypes _lockedControls = ControlTypes.None;

    /// <summary>
    /// The right or middle mouse button was pressed on the window
    /// </summary>
    private bool _cameraButtonHeld;

    // The name the position is remembered by, and the window itself
    private string _key;
    private RectTransform _window;

    /// <summary>
    /// Frames until KSP has finished the layout of the new window
    /// </summary>
    private int _settling = 3;

    /// <summary>
    /// The rectangle to create the dialog with: starts the window where it was last, or in the middle of the screen
    /// </summary>
    /// <param name="key">Name of the window</param>
    /// <param name="width">Width of the window</param>
    /// <returns>The rectangle: its middle as a fraction of the screen, its size in pixels</returns>
    internal static Rect GetRect(string key, float width)
    {
        Vector2 position = GetPosition(key);
        return new Rect(position.x, position.y, width, 100f);
    }

    /// <summary>
    /// Starts following a window that was just opened
    /// </summary>
    /// <param name="key">Name of the window</param>
    /// <param name="dialog">The window</param>
    internal static void Track(string key, PopupDialog dialog)
    {
        WindowTracker tracker = dialog.gameObject.AddComponent<WindowTracker>();
        tracker._key = key;
        tracker._window = (RectTransform)dialog.popupWindow.transform;
    }

    /// <summary>
    /// Where the window was last, or the middle of the screen
    /// </summary>
    /// <param name="key">Name of the window</param>
    /// <returns>Its middle, as a fraction of the screen</returns>
    private static Vector2 GetPosition(string key)
    {
        return Positions.TryGetValue(key, out Vector2 position) ? position : new Vector2(0.5f, 0.5f);
    }

    /// <summary>
    /// The camera that draws the window, or null if it is drawn directly on the screen
    /// </summary>
    /// <param name="uiCamera">Gets the camera, or null</param>
    /// <returns>False if the window is not on a canvas</returns>
    private bool TryGetCamera(out Camera uiCamera)
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        uiCamera = null;

        if (canvas == null || _window == null)
            return false;

        canvas = canvas.rootCanvas;

        if (canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            uiCamera = canvas.worldCamera;

        return true;
    }

    /// <summary>
    /// Locks the map controls while the mouse is on the window. Outside the map, KSP already blocks the clicks itself.
    /// </summary>
    private void Update()
    {
        // In mouse look (double right click) the hidden mouse is kept in the middle of the screen: it is not really on a window there,
        // and the click that ends mouse look has to get through
        bool isOver = MapView.MapIsEnabled && !CameraMouseLook.MouseLocked && TryGetCamera(out Camera uiCamera)
            && RectTransformUtility.RectangleContainsScreenPoint(_window, Input.mousePosition, uiCamera);

        ControlTypes controls = ControlTypes.None;

        // Dragging the window may continue outside of it
        if (isOver || (MapView.MapIsEnabled && _lockedControls != ControlTypes.None && Input.GetMouseButton(0)))
            controls = MapControls;

        // Turning the camera is the only camera control that does not check for windows itself. A turn that started outside may continue.
        if (isOver && (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)))
            _cameraButtonHeld = true;

        if (!MapView.MapIsEnabled || (!Input.GetMouseButton(1) && !Input.GetMouseButton(2)))
            _cameraButtonHeld = false;

        if (_cameraButtonHeld)
            controls |= ControlTypes.CAMERACONTROLS;

        SetLock(controls);

        // Double-clicks on the map ignore the lock
        if (controls != ControlTypes.None)
            Mouse.Left.ClearMouseState();
    }

    /// <summary>
    /// The window is closed, or hidden with F2
    /// </summary>
    private void OnDisable()
    {
        _cameraButtonHeld = false;
        SetLock(ControlTypes.None);
    }

    /// <summary>
    /// Locks these controls instead of the ones locked now
    /// </summary>
    /// <param name="controls">The controls to lock, None to unlock</param>
    private void SetLock(ControlTypes controls)
    {
        if (_lockedControls == controls)
            return;

        if (_lockedControls != ControlTypes.None)
            InputLockManager.RemoveControlLock(LockName);

        if (controls != ControlTypes.None)
            InputLockManager.SetControlLock(controls, LockName);

        _lockedControls = controls;
    }

    /// <summary>
    /// First puts the window in its place (the starting position of KSP is only exact at a UI scale of 100%), then remembers where the player drags it
    /// </summary>
    private void LateUpdate()
    {
        if (!TryGetCamera(out Camera uiCamera))
            return;

        if (_settling > 0)
        {
            _settling--;
            Vector2 screenPoint = Vector2.Scale(GetPosition(_key), new Vector2(Screen.width, Screen.height));

            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(_window, screenPoint, uiCamera, out Vector3 world))
                _window.position = world;

            return;
        }

        Vector2 center = RectTransformUtility.WorldToScreenPoint(uiCamera, _window.position);
        Positions[_key] = new Vector2(Mathf.Clamp(center.x / Screen.width, 0.05f, 0.95f), Mathf.Clamp(center.y / Screen.height, 0.05f, 0.95f));
    }
}