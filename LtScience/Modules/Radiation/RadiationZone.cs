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

namespace LtScience.Modules.Radiation;

/// <summary>
/// Where the vessel was at the end of a measurement, for the note in the result dialog
/// </summary>
internal enum RadiationZone
{
    /// <summary>
    /// Outside every magnetosphere and belt
    /// </summary>
    None,

    /// <summary>
    /// In a magnetosphere, outside its belts
    /// </summary>
    Magnetosphere,

    /// <summary>
    /// In an outer belt
    /// </summary>
    OuterBelt,

    /// <summary>
    /// In an inner belt
    /// </summary>
    InnerBelt
}