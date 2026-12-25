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

using LtScience.Modules.Camera;

namespace LtScience.CareerContracts;

/// <summary>
/// A contract that asks for a picture: LTechPictureParameter shows its goal and checks every picture with it
/// </summary>
internal interface IPhotoContract : ILTechContract
{
    /// <summary>
    /// Whether this picture is the one asked for
    /// </summary>
    /// <param name="shot">The picture just taken</param>
    /// <returns>True when it completes the contract</returns>
    bool Accepts(PhotoShot shot);
}