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

using Contracts;
using LtScience.Modules.Camera;
using LtScience.Utilities;

namespace LtScience.CareerContracts;

/// <summary>
/// The goal of a photo contract: complete as soon as a picture is taken that the contract accepts, before any film is recovered.
/// Everything it needs is saved with the contract itself. KSP finds this class by its name.
/// </summary>
internal class LTechPictureParameter : ContractParameter
{
    /// <summary>
    /// The goal as shown in the contract
    /// </summary>
    /// <returns>The localized title</returns>
    protected override string GetTitle()
    {
        return (Root as IPhotoContract)?.Goal ?? string.Empty;
    }

    /// <summary>
    /// The contract is active: look at every picture
    /// </summary>
    protected override void OnRegister()
    {
        HullCamera.PictureTaken += OnPictureTaken;
    }

    /// <summary>
    /// The contract ended or the scene changes
    /// </summary>
    protected override void OnUnregister()
    {
        HullCamera.PictureTaken -= OnPictureTaken;
    }

    /// <summary>
    /// A picture was taken with an L-Tech camera or telescope
    /// </summary>
    /// <param name="shot">The picture just taken</param>
    private void OnPictureTaken(PhotoShot shot)
    {
        if (State != ParameterState.Incomplete || Root is not IPhotoContract contract || !contract.Accepts(shot))
            return;

        Log.Debug("Photo contract completed: " + contract.Goal);
        SetComplete();
    }
}