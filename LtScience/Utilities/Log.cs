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

using UnityEngine;

namespace LtScience.Utilities;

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