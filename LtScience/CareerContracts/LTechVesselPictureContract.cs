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
using LtScience.Modules.Camera;

namespace LtScience.CareerContracts;

/// <summary>
/// Photo contract: a picture of a vessel in orbit, taken from another vessel, for the brochures. KSP finds this class by its name.
/// </summary>
internal class LTechVesselPictureContract : Contract, IPhotoContract
{
    // Score for an easy, a normal and a hard contract
    private const int EasyScore = 50;
    private const int NormalScore = 65;
    private const int HardScore = 80;

    // Before KSP multiplies them for the difficulty, and the funds for the body
    private const float FundsAdvanceBase = 5000f;
    private const float FundsCompletionBase = 14000f;
    private const float ReputationCompletionBase = 8f;
    private const float ReputationFailureBase = 4f;
    private const float ScienceBase = 0f;

    // What the contract asks for, saved with it
    private CelestialBody _body;
    private int _score;

    /// <summary>
    /// The planet or moon the contract is about
    /// </summary>
    public CelestialBody Body => _body;

    /// <summary>
    /// What the picture has to show, with its score
    /// </summary>
    public string Goal => Localizer.Format("#autoLOC_LTech_Contract_Vessel_Goal", ContractTools.BodyName(_body), _score);

    /// <summary>
    /// A vessel in orbit around the right body with a high enough score, whatever is behind it
    /// </summary>
    /// <param name="shot">The picture just taken</param>
    /// <returns>True when it completes the contract</returns>
    public bool Accepts(PhotoShot shot)
    {
        return _body != null && shot.Home == _body && shot.OrbiterScore >= _score;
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
        if (!ContractTools.CanOffer<IPhotoContract>(ContractTools.MaxPhotoContracts) || ContractTools.Cameras().Count == 0)
            return false;

        _body = ContractTools.Pick(FlightGlobals.Bodies.Where(b => !b.isStar && !ContractTools.IsRunning<LTechVesselPictureContract>(b) && ContractTools.HasOrbited(b)), MissionSeed);

        if (_body == null)
            return false;

        _score = ContractTools.ScoreFor(prestige, EasyScore, NormalScore, HardScore);
        agent = ContractTools.LTechAgent();

        AddParameter(new LTechPictureParameter());
        ContractTools.SetDates(SetExpiry, SetDeadlineDays);
        SetFunds(FundsAdvanceBase, FundsCompletionBase, _body);
        SetReputation(ReputationCompletionBase, ReputationFailureBase);
        SetScience(ScienceBase);

        return true;
    }

    /// <summary>
    /// The same kind of contract for the same body and score counts as the same contract
    /// </summary>
    /// <returns>The text KSP compares contracts by</returns>
    protected override string GetHashString()
    {
        return (_body == null ? string.Empty : _body.name) + _score;
    }

    /// <summary>
    /// The title in Mission Control
    /// </summary>
    /// <returns>The localized title</returns>
    protected override string GetTitle()
    {
        return Localizer.Format("#autoLOC_LTech_Contract_Vessel_Title", ContractTools.BodyName(_body));
    }

    /// <summary>
    /// The story in Mission Control
    /// </summary>
    /// <returns>The localized story</returns>
    protected override string GetDescription()
    {
        return Localizer.Format("#autoLOC_LTech_Contract_Vessel_Desc", ContractTools.BodyName(_body));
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
    /// How to get there
    /// </summary>
    /// <returns>The localized notes</returns>
    protected override string GetNotes()
    {
        return ContractTools.Notes(Localizer.Format("#autoLOC_LTech_Contract_Vessel_Notes"));
    }

    /// <summary>
    /// The message when it is done
    /// </summary>
    /// <returns>The localized message</returns>
    protected override string MessageCompleted()
    {
        return Localizer.Format("#autoLOC_LTech_Contract_Vessel_Done", ContractTools.BodyName(_body));
    }

    /// <summary>
    /// Saves the contract with the game
    /// </summary>
    /// <param name="node">The node of the contract</param>
    protected override void OnSave(ConfigNode node)
    {
        ContractTools.Save(node, _body, _score);
    }

    /// <summary>
    /// Reads the contract from the saved game
    /// </summary>
    /// <param name="node">The node of the contract</param>
    protected override void OnLoad(ConfigNode node)
    {
        ContractTools.Load(node, out _body, out _score);
    }
}