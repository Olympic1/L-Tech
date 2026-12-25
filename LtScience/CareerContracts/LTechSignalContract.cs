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
/// Photo contract: something on a planet or moon sends a signal; find it with the radio and take a picture of it. Every contract wants a new find:
/// the anomalies of completed contracts do not count again. Not on the home world, where the space center and the launch sites are signals too.
/// KSP finds this class by its name.
/// </summary>
internal class LTechSignalContract : Contract, IPhotoContract
{
    // Score for an easy, a normal and a hard contract
    private const int EasyScore = 25;
    private const int NormalScore = 40;
    private const int HardScore = 55;

    // Before KSP multiplies them for the difficulty, and the funds for the body
    private const float FundsAdvanceBase = 12000f;
    private const float FundsCompletionBase = 35000f;
    private const float ReputationCompletionBase = 10f;
    private const float ReputationFailureBase = 5f;
    private const float ScienceBase = 3f;

    /// <summary>
    /// Name of the saved value
    /// </summary>
    private const string FoundValue = "found";

    /// <summary>
    /// The internal name of the anomaly in the picture that completed the contract
    /// </summary>
    private string _found = string.Empty;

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
    public string Goal => Localizer.Format("#autoLOC_LTech_Contract_Signal_Goal", ContractTools.BodyName(_body), _score);

    /// <summary>
    /// An anomaly of the right body that no earlier contract found, with a high enough score
    /// </summary>
    /// <param name="shot">The picture just taken</param>
    /// <returns>True when it completes the contract</returns>
    public bool Accepts(PhotoShot shot)
    {
        if (_body == null || shot.Anomaly == null || shot.Home != _body || shot.Score < _score || IsFound(_body, shot.Anomaly))
            return false;

        _found = shot.Anomaly;

        return true;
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
        if (!ContractTools.CanOffer<IPhotoContract>(ContractTools.MaxPhotoContracts) || !ContractTools.HasSignalFinder() || ContractTools.Cameras().All(c => c.IsTelescope))
            return false;

        _body = ContractTools.Pick(FlightGlobals.Bodies.Where(b => !b.isHomeWorld && !ContractTools.IsRunning<LTechSignalContract>(b) && ContractTools.HasOrbited(b) && HasSomethingToFind(b)), MissionSeed);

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
    /// Whether the body has an anomaly that no completed contract found yet
    /// </summary>
    /// <param name="body">The planet or moon</param>
    /// <returns>True when there is one</returns>
    private static bool HasSomethingToFind(CelestialBody body)
    {
        return body.pqsSurfaceObjects != null && body.pqsSurfaceObjects.Any(a => a != null && !IsFound(body, a.SurfaceObjectName));
    }

    /// <summary>
    /// Whether a completed contract already found this anomaly
    /// </summary>
    /// <param name="body">The planet or moon</param>
    /// <param name="anomaly">The internal name of the anomaly</param>
    /// <returns>True when it was found before</returns>
    private static bool IsFound(CelestialBody body, string anomaly)
    {
        return ContractSystem.Instance.AnyCompletedContracts<LTechSignalContract>(c => c._body == body && c._found == anomaly);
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
        return Localizer.Format("#autoLOC_LTech_Contract_Signal_Title", ContractTools.BodyName(_body));
    }

    /// <summary>
    /// The story in Mission Control
    /// </summary>
    /// <returns>The localized story</returns>
    protected override string GetDescription()
    {
        return Localizer.Format("#autoLOC_LTech_Contract_Signal_Desc", ContractTools.BodyName(_body));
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
        return ContractTools.Notes(Localizer.Format("#autoLOC_LTech_Contract_Signal_Notes"));
    }

    /// <summary>
    /// The message when it is done
    /// </summary>
    /// <returns>The localized message</returns>
    protected override string MessageCompleted()
    {
        return Localizer.Format("#autoLOC_LTech_Contract_Signal_Done", ContractTools.BodyName(_body));
    }

    /// <summary>
    /// Saves the contract with the game
    /// </summary>
    /// <param name="node">The node of the contract</param>
    protected override void OnSave(ConfigNode node)
    {
        ContractTools.Save(node, _body, _score);
        node.AddValue(FoundValue, _found);
    }

    /// <summary>
    /// Reads the contract from the saved game
    /// </summary>
    /// <param name="node">The node of the contract</param>
    protected override void OnLoad(ConfigNode node)
    {
        ContractTools.Load(node, out _body, out _score);
        node.TryGetValue(FoundValue, ref _found);
    }
}