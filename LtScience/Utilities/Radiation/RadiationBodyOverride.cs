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
/// Per-body settings from a BODY block; NaN = not set, so the model calculates it
/// </summary>
internal sealed class RadiationBodyOverride
{
    /// <summary>
    /// Field strength, relative to the home world (1); 0 = no field
    /// </summary>
    internal double field = double.NaN;

    /// <summary>
    /// Dose of the radiation from the surface itself in rad/h
    /// </summary>
    internal double surfaceDose = double.NaN;
}