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

namespace LtScience.Utilities.Radiation;

/// <summary>
/// What the sensor sees, with the parts that make it up (for the log and the result text)
/// </summary>
internal struct RadiationReading
{
    /// <summary>
    /// The dose in rad/h
    /// </summary>
    internal double dose;

    /// <summary>
    /// The dose comes from Kerbalism, not from L-Tech's own model
    /// </summary>
    internal bool kerbalism;

    /// <summary>
    /// The vessel is in an inner belt
    /// </summary>
    internal bool innerBelt;

    /// <summary>
    /// The vessel is in an outer belt
    /// </summary>
    internal bool outerBelt;

    /// <summary>
    /// The vessel is in a magnetosphere
    /// </summary>
    internal bool magnetosphere;

    /// <summary>
    /// How the dose was made up, for the log
    /// </summary>
    internal string detail;
}