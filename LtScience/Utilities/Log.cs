/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using UnityEngine;

namespace LtScience.Utilities
{
    /// <summary>
    /// Minimal logger writing to KSP.log / Player.log with an [L-Tech] prefix.
    /// Info messages only appear in Debug builds or when KSP's "Verbose Logging" setting is on.
    /// </summary>
    internal static class Log
    {
        private const string Prefix = "[L-Tech] ";

        internal static bool Verbose
        {
            get
            {
#if DEBUG
                return true;
#else
                return GameSettings.VERBOSE_DEBUG_LOG;
#endif
            }
        }

        internal static void Info(string message)
        {
            if (Verbose)
                Debug.Log(Prefix + message);
        }

        internal static void Warning(string message)
        {
            Debug.LogWarning(Prefix + message);
        }

        internal static void Error(string message)
        {
            Debug.LogError(Prefix + message);
        }
    }
}
