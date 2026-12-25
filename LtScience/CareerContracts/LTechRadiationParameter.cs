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
using LtScience.Modules.Radiation;
using LtScience.Utilities;

namespace LtScience.CareerContracts;

/// <summary>
/// The goal of a radiation contract: complete as soon as a measurement is done where the contract asks for it, before its result is recovered.
/// Everything it needs is saved with the contract itself. KSP finds this class by its name.
/// </summary>
internal class LTechRadiationParameter : ContractParameter
{
    /// <summary>
    /// The goal as shown in the contract
    /// </summary>
    /// <returns>The localized title</returns>
    protected override string GetTitle()
    {
        return (Root as ILTechContract)?.Goal ?? string.Empty;
    }

    /// <summary>
    /// The contract is active: look at every result
    /// </summary>
    protected override void OnRegister()
    {
        ModuleRadiationSensor.Measured += OnFinished;
    }

    /// <summary>
    /// The contract ended or the scene changes
    /// </summary>
    protected override void OnUnregister()
    {
        ModuleRadiationSensor.Measured -= OnFinished;
    }

    /// <summary>
    /// A radiation sensor completed a measurement
    /// </summary>
    /// <param name="body">Where it was measured</param>
    /// <param name="situation">The situation it was measured in</param>
    /// <param name="zone">The zone the vessel was in at the end</param>
    private void OnFinished(CelestialBody body, ExperimentSituations situation, RadiationZone zone)
    {
        if (State != ParameterState.Incomplete || Root is not LTechRadiationContract contract || !contract.Accepts(body, situation, zone))
            return;

        Log.Debug("Contract completed: " + contract.Goal);
        SetComplete();
    }
}