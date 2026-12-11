/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System.Collections.Generic;
using UnityEngine;

namespace LtScience.Utilities
{
    /// <summary>
    /// Stops clicks on an IMGUI window from reaching the game behind it, using stock input locks.
    /// While the mouse is over a window, a control lock is held; it is released when the mouse
    /// leaves, the window closes, or the owner is destroyed.
    /// </summary>
    internal static class ClickThroughLock
    {
        private static readonly HashSet<string> activeLocks = new HashSet<string>();

        /// <summary>Draws a GUILayout window and updates its click-through lock.</summary>
        internal static Rect Window(string lockId, int id, Rect position, GUI.WindowFunction func, string title, params GUILayoutOption[] options)
        {
            position = GUILayout.Window(id, position, func, title, options);
            Update(lockId, position.Contains(Event.current.mousePosition));
            return position;
        }

        internal static void Update(string lockId, bool mouseOver)
        {
            if (mouseOver)
            {
                if (activeLocks.Add(lockId))
                    InputLockManager.SetControlLock(ControlTypes.ALLBUTCAMERAS, lockId);
            }
            else
            {
                Release(lockId);
            }
        }

        internal static void Release(string lockId)
        {
            if (activeLocks.Remove(lockId))
                InputLockManager.RemoveControlLock(lockId);
        }

        internal static void ReleaseAll()
        {
            foreach (string lockId in activeLocks)
                InputLockManager.RemoveControlLock(lockId);
            activeLocks.Clear();
        }
    }
}
