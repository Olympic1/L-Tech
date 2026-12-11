/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

namespace LtScience.Utilities
{
    internal static class WindowHelper
    {
        // IMGUI window ids are global across all mods; start in a range unlikely to clash ("LT" << 16)
        private const int BaseId = 0x4C540000;
        private static int _next = BaseId;

        /// <summary>Returns a new, unique IMGUI window id. The name is only for readability at the call site.</summary>
        internal static int NextWindowId(string name)
        {
            return _next++;
        }
    }
}
