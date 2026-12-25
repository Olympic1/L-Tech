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

namespace LtScience.Utilities;

/// <summary>
/// Minimal logger writing to KSP.log / Player.log with an [L-Tech] prefix.
/// Release builds log warnings and errors (and the few info lines worth having in a player's log);
/// the Debug lines only with Detailed logging on in the settings window, so a player can send a full log with a bug report.
/// </summary>
internal static class Log
{
    private const string Prefix = "[L-Tech] ";

#if DEBUG
    private const bool DebugBuild = true;
#else
    private const bool DebugBuild = false;
#endif

    /// <summary>
    /// Detail for testing and debugging: always in Debug builds, in Release builds only with Detailed logging on in the settings window.
    /// </summary>
    /// <param name="message">The text to log</param>
    internal static void Debug(string message)
    {
        if (DebugBuild || Settings.DetailedLogging)
            UnityEngine.Debug.Log(Prefix + message);
    }

    /// <summary>
    /// Always logged, also in Release builds: keep it to rare, useful lines.
    /// </summary>
    /// <param name="message">The text to log</param>
    internal static void Info(string message)
    {
        UnityEngine.Debug.Log(Prefix + message);
    }

    /// <summary>
    /// Logs a warning, always.
    /// </summary>
    /// <param name="message">The text to log</param>
    internal static void Warning(string message)
    {
        UnityEngine.Debug.LogWarning(Prefix + message);
    }

    /// <summary>
    /// Logs an error, always.
    /// </summary>
    /// <param name="message">The text to log</param>
    internal static void Error(string message)
    {
        UnityEngine.Debug.LogError(Prefix + message);
    }
}