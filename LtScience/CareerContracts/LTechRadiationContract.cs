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

using System.Linq;
using Contracts;
using KSP.Localization;
using LtScience.Modules.Radiation;
using LtScience.Modules.Skylab;
using LtScience.Utilities.Radiation;

namespace LtScience.CareerContracts;

/// <summary>
/// Radiation contract: measure the radiation in space near a planet or moon (easy), on its surface (normal) or in one of its radiation belts (hard).
/// It counts also when the place has no science left. KSP finds this class by its name.
/// </summary>
internal class LTechRadiationContract : Contract, ILTechContract
{
    // On offer at the same time
    private const int MaxOffered = 1;

    // Before KSP multiplies them for the difficulty, and the funds for the body
    private const float FundsAdvanceBase = 6000f;
    private const float FundsCompletionBase = 16000f;
    private const float ReputationCompletionBase = 6f;
    private const float ReputationFailureBase = 3f;
    private const float ScienceBase = 2f;

    private const string PlaceValue = "place";

    // The texts end with the place: ..._Title_Space, ..._Goal_Belt
    private const string TitleText = "#autoLOC_LTech_Contract_Radiation_Title_";
    private const string GoalText = "#autoLOC_LTech_Contract_Radiation_Goal_";

    private CelestialBody _body;
    private RadiationPlace _place;

    /// <summary>
    /// The planet or moon the contract is about
    /// </summary>
    public CelestialBody Body => _body;

    /// <summary>
    /// Where to measure
    /// </summary>
    public string Goal => Localizer.Format(GoalText + _place, ContractTools.BodyName(_body));

    /// <summary>
    /// A measurement at the right body and place. For a belt the vessel has to be in it at the end, like the note with the result says.
    /// </summary>
    internal bool Accepts(CelestialBody body, ExperimentSituations situation, RadiationZone zone)
    {
        if (_body == null || body != _body)
            return false;

        return _place switch
        {
            RadiationPlace.Space => ActiveExperiment.IsSpace(situation),
            RadiationPlace.Surface => situation is ExperimentSituations.SrfLanded or ExperimentSituations.SrfSplashed,
            _ => zone is RadiationZone.InnerBelt or RadiationZone.OuterBelt
        };
    }

    /// <summary>
    /// KSP refuses a contract by default. It also asks this all the time for contracts on offer, so the real checks are in Generate.
    /// </summary>
    public override bool MeetRequirements()
    {
        return true;
    }

    /// <summary>
    /// Makes a new contract; false when none is possible now
    /// </summary>
    protected override bool Generate()
    {
        if (!ContractTools.CanOffer<LTechRadiationContract>(MaxOffered) || !ContractTools.IsUnlocked<ModuleRadiationSensor>())
            return false;

        _place = prestige switch
        {
            ContractPrestige.Trivial => RadiationPlace.Space,
            ContractPrestige.Significant => RadiationPlace.Surface,
            _ => RadiationPlace.Belt
        };

        _body = ContractTools.Pick(FlightGlobals.Bodies.Where(b => !ContractTools.IsRunning<LTechRadiationContract>(b) && IsPossible(b)), MissionSeed);

        if (_body == null)
            return false;

        agent = ContractTools.LTechAgent();

        AddParameter(new LTechRadiationParameter());
        ContractTools.SetDates(SetExpiry, SetDeadlineDays);
        SetFunds(FundsAdvanceBase, FundsCompletionBase, _body);
        SetReputation(ReputationCompletionBase, ReputationFailureBase);
        SetScience(ScienceBase);

        return true;
    }

    /// <summary>
    /// Whether the player has been there, and for a belt whether the body has one. The surface of the home world is too easy.
    /// </summary>
    private bool IsPossible(CelestialBody body)
    {
        return _place switch
        {
            RadiationPlace.Space => ContractTools.HasOrbited(body),
            RadiationPlace.Surface => !body.isHomeWorld && ContractTools.HasLanded(body),
            _ => ContractTools.HasOrbited(body) && RadiationModel.HasBelt(body)
        };
    }

    /// <summary>
    /// The same place counts as the same contract
    /// </summary>
    protected override string GetHashString()
    {
        return (_body == null ? string.Empty : _body.name) + _place;
    }

    /// <summary>
    /// The title in Mission Control
    /// </summary>
    protected override string GetTitle()
    {
        return Localizer.Format(TitleText + _place, ContractTools.BodyName(_body));
    }

    /// <summary>
    /// The story in Mission Control
    /// </summary>
    protected override string GetDescription()
    {
        return Localizer.Format("#autoLOC_LTech_Contract_Radiation_Desc", ContractTools.BodyName(_body));
    }

    /// <summary>
    /// One line that says what to do
    /// </summary>
    protected override string GetSynopsys()
    {
        return Goal;
    }

    /// <summary>
    /// How to do it; for a belt also where to look for it
    /// </summary>
    protected override string GetNotes()
    {
        return Localizer.Format(_place == RadiationPlace.Belt ? "#autoLOC_LTech_Contract_Radiation_Notes_Belt" : "#autoLOC_LTech_Contract_Radiation_Notes");
    }

    /// <summary>
    /// The message when it is done
    /// </summary>
    protected override string MessageCompleted()
    {
        return Localizer.Format("#autoLOC_LTech_Contract_Radiation_Done", ContractTools.BodyName(_body));
    }

    /// <summary>
    /// Saves the contract with the game
    /// </summary>
    protected override void OnSave(ConfigNode node)
    {
        ContractTools.SaveBody(node, _body);
        node.AddValue(PlaceValue, _place.ToString());
    }

    /// <summary>
    /// Reads the contract from the saved game
    /// </summary>
    protected override void OnLoad(ConfigNode node)
    {
        _body = ContractTools.LoadBody(node);
        node.TryGetEnum(PlaceValue, ref _place, RadiationPlace.Space);
    }
}
