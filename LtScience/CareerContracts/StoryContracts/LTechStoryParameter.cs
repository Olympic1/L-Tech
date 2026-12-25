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
using LtScience.Modules.Radiation;
using LtScience.Modules.Radio;
using LtScience.Modules.Skylab;
using LtScience.Utilities;
using LtScience.Utilities.Radiation;

namespace LtScience.CareerContracts.StoryContracts;

/// <summary>
/// The goal of a story contract: complete as soon as the player does what the chapter asks for, also when it has no science left.
/// Everything it needs is saved with the contract itself. KSP finds this class by its name.
/// </summary>
internal class LTechStoryParameter : ContractParameter
{
    /// <summary>
    /// The area on the map in which to search for an anomaly, or null
    /// </summary>
    private SearchArea _searchArea;

    /// <summary>
    /// The goal as shown in the contract
    /// </summary>
    /// <returns>The localized title</returns>
    protected override string GetTitle()
    {
        return (Root as ILTechContract)?.Goal ?? string.Empty;
    }

    /// <summary>
    /// The contract is active: look at every result, the contract knows which kind it wants
    /// </summary>
    protected override void OnRegister()
    {
        RadioExperiment.AstronomyFinished += OnAstronomyFinished;
        HullCamera.PictureTaken += OnPictureTaken;
        ModuleRadiationSensor.Measured += OnMeasured;
        SkylabExperiment.ExperimentFinished += OnExperimentFinished;

        if (_searchArea == null && Root is LTechStoryContract contract)
            _searchArea = contract.ShowSearchArea();
    }

    /// <summary>
    /// The contract ended or the scene changes
    /// </summary>
    protected override void OnUnregister()
    {
        RadioExperiment.AstronomyFinished -= OnAstronomyFinished;
        HullCamera.PictureTaken -= OnPictureTaken;
        ModuleRadiationSensor.Measured -= OnMeasured;
        SkylabExperiment.ExperimentFinished -= OnExperimentFinished;

        if (_searchArea != null)
            _searchArea.Remove();

        _searchArea = null;
    }

    /// <summary>
    /// A radio finished listening to a planet or moon
    /// </summary>
    /// <param name="body">The body it listened to</param>
    private void OnAstronomyFinished(CelestialBody body)
    {
        if (Root is LTechStoryContract contract && contract.AcceptsRadio(body))
            Complete();
    }

    /// <summary>
    /// A picture was taken with an L-Tech camera or telescope
    /// </summary>
    /// <param name="shot">The picture just taken</param>
    private void OnPictureTaken(PhotoShot shot)
    {
        if (Root is LTechStoryContract contract && contract.AcceptsPicture(shot))
            Complete();
    }

    /// <summary>
    /// A radiation sensor completed a measurement
    /// </summary>
    /// <param name="body">Where it was measured</param>
    /// <param name="situation">The situation it was measured in</param>
    /// <param name="zone">The zone the vessel was in at the end</param>
    private void OnMeasured(CelestialBody body, ExperimentSituations situation, RadiationZone zone)
    {
        if (Root is LTechStoryContract contract && contract.AcceptsMeasurement(body, situation))
            Complete();
    }

    /// <summary>
    /// An experiment in a Skylab was finished
    /// </summary>
    /// <param name="experiment">The experiment id</param>
    /// <param name="body">Where it was started</param>
    /// <param name="situation">The situation it was started in</param>
    private void OnExperimentFinished(string experiment, CelestialBody body, ExperimentSituations situation)
    {
        if (Root is LTechStoryContract contract && contract.AcceptsExperiment(experiment, situation))
            Complete();
    }

    /// <summary>
    /// Completes the goal, once
    /// </summary>
    private void Complete()
    {
        if (State != ParameterState.Incomplete)
            return;

        Log.Debug("Story contract completed: " + GetTitle());
        SetComplete();
    }
}