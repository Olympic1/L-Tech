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
using LtScience.Modules.Skylab;
using LtScience.Utilities;

namespace LtScience.CareerContracts;

/// <summary>
/// The goal of a Skylab contract: complete as soon as the experiment the contract asks for is finished, before its result is recovered.
/// Everything it needs is saved with the contract itself. KSP finds this class by its name.
/// </summary>
internal class LTechSkylabParameter : ContractParameter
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
        SkylabExperiment.ExperimentFinished += OnFinished;
    }

    /// <summary>
    /// The contract ended or the scene changes
    /// </summary>
    protected override void OnUnregister()
    {
        SkylabExperiment.ExperimentFinished -= OnFinished;
    }

    /// <summary>
    /// An experiment in a Skylab was finished
    /// </summary>
    /// <param name="experiment">The experiment id</param>
    /// <param name="body">Where it was started</param>
    /// <param name="situation">The situation it was started in</param>
    private void OnFinished(string experiment, CelestialBody body, ExperimentSituations situation)
    {
        if (State != ParameterState.Incomplete || Root is not LTechSkylabContract contract || !contract.Accepts(experiment, body, situation))
            return;

        Log.Debug("Contract completed: " + contract.Goal);
        SetComplete();
    }
}