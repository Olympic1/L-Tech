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

using System.Collections.Generic;
using System.Linq;
using Contracts;
using KSP.Localization;
using LtScience.Modules.Skylab;

namespace LtScience.CareerContracts;

/// <summary>
/// Skylab contract: run one experiment in orbit around a planet or moon, or on its surface. It counts also when the place has no science left.
/// Easy: a short experiment in orbit. Normal: a longer one. Hard: a long one in orbit (the long stay, the plants), or an experiment on the surface. KSP finds this class by its name.
/// </summary>
internal class LTechSkylabContract : Contract, ILTechContract
{
    /// <summary>
    /// On offer at the same time
    /// </summary>
    private const int MaxOffered = 1;

    // Seconds at normal speed: up to here an experiment is short, from there it is long (10 Kerbin days)
    private const double ShortExperiment = 18000;
    private const double LongExperiment = 216000;

    // Before KSP multiplies them for the difficulty, and the funds for the body
    private const float FundsAdvanceBase = 15000f;
    private const float FundsCompletionBase = 40000f;
    private const float ReputationCompletionBase = 12f;
    private const float ReputationFailureBase = 6f;
    private const float ScienceBase = 4f;

    // Names of the saved values
    private const string ExperimentValue = "experiment";
    private const string SurfaceValue = "surface";

    // The situations that count as in space, and as on the surface
    private const uint SpaceMask = (uint)(ExperimentSituations.InSpaceLow | ExperimentSituations.InSpaceHigh);
    private const uint SurfaceMask = (uint)(ExperimentSituations.SrfLanded | ExperimentSituations.SrfSplashed);

    // What the contract asks for, saved with it
    private CelestialBody _body;
    private string _experiment = string.Empty;

    /// <summary>
    /// On the surface (landed or splashed down), otherwise in space
    /// </summary>
    private bool _surface;

    /// <summary>
    /// The planet or moon the contract is about
    /// </summary>
    public CelestialBody Body => _body;

    /// <summary>
    /// Which experiment to run and where
    /// </summary>
    public string Goal => Localizer.Format(_surface ? "#autoLOC_LTech_Contract_Skylab_Goal_Surface" : "#autoLOC_LTech_Contract_Skylab_Goal_Space", ExperimentTitle(), ContractTools.BodyName(_body));

    /// <summary>
    /// The right experiment, at the right body, in space or on the surface as asked
    /// </summary>
    /// <param name="experiment">The id of the finished experiment</param>
    /// <param name="body">Where it was started</param>
    /// <param name="situation">The situation it was started in</param>
    /// <returns>True when it completes the contract</returns>
    internal bool Accepts(string experiment, CelestialBody body, ExperimentSituations situation)
    {
        return _body != null && body == _body && experiment == _experiment && ((uint)situation & (_surface ? SurfaceMask : SpaceMask)) != 0;
    }

    /// <summary>
    /// KSP refuses a contract by default. It also asks this all the time for contracts on offer, so the real checks are in Generate.
    /// </summary>
    /// <returns>Always true</returns>
    public override bool MeetRequirements()
    {
        return true;
    }

    /// <summary>
    /// Makes a new contract; false when none is possible now
    /// </summary>
    /// <returns>True when the contract can be offered</returns>
    protected override bool Generate()
    {
        if (!ContractTools.CanOffer<LTechSkylabContract>(MaxOffered) || !ContractTools.IsUnlocked<SkylabExperiment>())
            return false;

        // On the home world the Skylab does not work (unless a setting allows it)
        CelestialBody landed = prestige == ContractPrestige.Exceptional ? ContractTools.Pick(FlightGlobals.Bodies.Where(b => !b.isHomeWorld && ContractTools.HasLanded(b)), MissionSeed) : null;

        // A hard contract: the surface or a long experiment; only a long experiment when the player has not landed anywhere yet
        _surface = landed != null && MissionSeed % 2 == 0;
        _body = _surface ? landed : ContractTools.Pick(FlightGlobals.Bodies.Where(ContractTools.HasOrbited), MissionSeed);

        if (_body == null)
            return false;

        // Another seed than for the body, so not every body always gets the same experiment
        Experiment experiment = ContractTools.Pick(Experiments().Where(e => !IsRunning(e.Name)), MissionSeed + 1);

        if (experiment == null)
            return false;

        _experiment = experiment.Name;
        agent = ContractTools.LTechAgent();

        AddParameter(new LTechSkylabParameter());
        ContractTools.SetDates(SetExpiry, SetDeadlineDays);
        SetFunds(FundsAdvanceBase, FundsCompletionBase, _body);
        SetReputation(ReputationCompletionBase, ReputationFailureBase);
        SetScience(ScienceBase);

        return true;
    }

    /// <summary>
    /// The experiments that fit the place and the difficulty
    /// </summary>
    /// <returns>The experiments to choose from</returns>
    private IEnumerable<Experiment> Experiments()
    {
        Addon.InitExperiments();

        if (_surface)
            return Addon.Experiments.Values.Where(e => (e.SituationMask & SurfaceMask) != 0);

        IEnumerable<Experiment> inSpace = Addon.Experiments.Values.Where(e => (e.SituationMask & SpaceMask) != 0);

        return prestige switch
        {
            ContractPrestige.Trivial => inSpace.Where(e => e.Duration < ShortExperiment),
            ContractPrestige.Significant => inSpace.Where(e => e.Duration is >= ShortExperiment and < LongExperiment),
            _ => inSpace.Where(e => e.Duration >= LongExperiment)
        };
    }

    /// <summary>
    /// Whether another contract on offer or active asks for the same experiment at the same place
    /// </summary>
    /// <param name="experiment">The experiment id</param>
    /// <returns>True when there is one</returns>
    private bool IsRunning(string experiment)
    {
        return ContractSystem.Instance.AnyCurrentContracts<LTechSkylabContract>(c => c != this && c._body == _body && c._surface == _surface && c._experiment == experiment);
    }

    /// <summary>
    /// The name of the experiment for the player
    /// </summary>
    /// <returns>The title, or the id when the experiment is gone</returns>
    private string ExperimentTitle()
    {
        return ResearchAndDevelopment.GetExperiment(_experiment)?.experimentTitle ?? _experiment;
    }

    /// <summary>
    /// The same experiment at the same place counts as the same contract
    /// </summary>
    /// <returns>The text KSP compares contracts by</returns>
    protected override string GetHashString()
    {
        return (_body == null ? string.Empty : _body.name) + _experiment + _surface;
    }

    /// <summary>
    /// The title in Mission Control
    /// </summary>
    /// <returns>The localized title</returns>
    protected override string GetTitle()
    {
        return Localizer.Format(_surface ? "#autoLOC_LTech_Contract_Skylab_Title_Surface" : "#autoLOC_LTech_Contract_Skylab_Title_Space", ExperimentTitle(), ContractTools.BodyName(_body));
    }

    /// <summary>
    /// The story in Mission Control
    /// </summary>
    /// <returns>The localized story</returns>
    protected override string GetDescription()
    {
        return Localizer.Format("#autoLOC_LTech_Contract_Skylab_Desc", ExperimentTitle(), ContractTools.BodyName(_body));
    }

    /// <summary>
    /// One line that says what to do
    /// </summary>
    /// <returns>The localized line</returns>
    protected override string GetSynopsys()
    {
        return Goal;
    }

    /// <summary>
    /// How to do it
    /// </summary>
    /// <returns>The localized notes</returns>
    protected override string GetNotes()
    {
        return ContractTools.Notes(Localizer.Format("#autoLOC_LTech_Contract_Skylab_Notes"));
    }

    /// <summary>
    /// The message when it is done
    /// </summary>
    /// <returns>The localized message</returns>
    protected override string MessageCompleted()
    {
        return Localizer.Format("#autoLOC_LTech_Contract_Skylab_Done", ExperimentTitle(), ContractTools.BodyName(_body));
    }

    /// <summary>
    /// Saves the contract with the game
    /// </summary>
    /// <param name="node">The node of the contract</param>
    protected override void OnSave(ConfigNode node)
    {
        ContractTools.SaveBody(node, _body);
        node.AddValue(ExperimentValue, _experiment);
        node.AddValue(SurfaceValue, _surface);
    }

    /// <summary>
    /// Reads the contract from the saved game
    /// </summary>
    /// <param name="node">The node of the contract</param>
    protected override void OnLoad(ConfigNode node)
    {
        _body = ContractTools.LoadBody(node);
        node.TryGetValue(ExperimentValue, ref _experiment);
        node.TryGetValue(SurfaceValue, ref _surface);
    }
}