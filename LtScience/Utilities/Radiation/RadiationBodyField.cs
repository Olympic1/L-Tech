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
/// Calculated per body once: field strength, magnetosphere and belts, in planet radii
/// </summary>
internal sealed class RadiationBodyField
{
    /// <summary>
    /// Field strength, relative to the home world (1); 0 = no field
    /// </summary>
    internal double D;

    /// <summary>
    /// Radius of the magnetosphere, 0 = none
    /// </summary>
    internal double Magnetosphere;

    /// <summary>
    /// The part of the background radiation that gets through inside the magnetosphere
    /// </summary>
    internal double Pass = 1;

    /// <summary>
    /// The inner belt: where it starts and ends, and the dose in its middle in rad/h
    /// </summary>
    internal double InnerFrom, InnerTo, InnerPeak;

    /// <summary>
    /// The outer belt: where it starts and ends, and the dose in its middle in rad/h
    /// </summary>
    internal double OuterFrom, OuterTo, OuterPeak;

    /// <summary>
    /// Dose of the radiation from the surface itself in rad/h
    /// </summary>
    internal double SurfaceDose;

    /// <summary>
    /// Why the field is as strong as it is, for the log
    /// </summary>
    internal string Reason = "";
}