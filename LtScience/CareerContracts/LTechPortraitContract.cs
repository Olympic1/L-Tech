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
using FinePrint.Utilities;
using KSP.Localization;
using LtScience.Modules.Camera;

namespace LtScience.CareerContracts;

/// <summary>
/// Photo contract: a good picture of a whole planet or moon the player has been to, or that an unlocked telescope can show big enough from home.
/// KSP finds this class by its name.
/// </summary>
internal class LTechPortraitContract : Contract, IPhotoContract
{
    // Score for an easy, a normal and a hard contract
    private const int EasyScore = 50;
    private const int NormalScore = 70;
    private const int HardScore = 85;

    // Before KSP multiplies them for the difficulty, and the funds for the body
    private const float FundsAdvanceBase = 8000f;
    private const float FundsCompletionBase = 20000f;
    private const float ReputationCompletionBase = 6f;
    private const float ReputationFailureBase = 3f;
    private const float ScienceBase = 2f;

    /// <summary>
    /// A telescope has to be able to show the body a little bigger than the score needs
    /// </summary>
    private const double SizeMargin = 1.1;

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
    public string Goal => Localizer.Format("#autoLOC_LTech_Contract_Portrait_Goal", ContractTools.BodyName(_body), _score);

    /// <summary>
    /// The right planet or moon, with a high enough score
    /// </summary>
    /// <param name="shot">The picture just taken</param>
    /// <returns>True when it completes the contract</returns>
    public bool Accepts(PhotoShot shot)
    {
        return _body != null && shot.Body == _body && shot.Score >= _score;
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
        if (!ContractTools.CanOffer<IPhotoContract>(ContractTools.MaxPhotoContracts) || !ContractTools.HasOrbited(FlightGlobals.GetHomeBody()))
            return false;

        List<HullCamera> cameras = ContractTools.Cameras();

        if (cameras.Count == 0)
            return false;

        double size = ContractTools.ScoreFor(prestige, EasyScore, NormalScore, HardScore) / 100.0 * SizeMargin;
        _body = ContractTools.Pick(FlightGlobals.Bodies.Where(b => !b.isStar && !ContractTools.IsRunning<LTechPortraitContract>(b) && (HasVisited(b) || CanSee(cameras, b, size))), MissionSeed);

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
    /// Whether the player has been there, at least in a flyby
    /// </summary>
    /// <param name="body">The planet or moon</param>
    /// <returns>True when the player has</returns>
    private static bool HasVisited(CelestialBody body)
    {
        return body.isHomeWorld || ProgressUtilities.GetAnyBodyProgress(body, MannedStatus.ANY);
    }

    /// <summary>
    /// Whether an unlocked telescope near the home world can show the body this big at the best moment, with most of its lit side in view
    /// </summary>
    /// <param name="cameras">The cameras the player can build with</param>
    /// <param name="body">The planet or moon</param>
    /// <param name="size">The size it needs in the picture, 0 to 1</param>
    /// <returns>True when one of them can</returns>
    private static bool CanSee(List<HullCamera> cameras, CelestialBody body, double size)
    {
        double distance = BestDistance(FlightGlobals.GetHomeBody(), body);

        return cameras.Any(c => c.IsTelescope && c.LargestSize(body.Radius, distance) >= size);
    }

    /// <summary>
    /// The distance to a body from home when it is best seen: a planet farther from the Sun when it is closest, a planet nearer to the Sun
    /// when it is on the far side, because close by it shows its dark side. A moon of the home world: the height of its orbit.
    /// </summary>
    /// <param name="home">The home world</param>
    /// <param name="body">The planet or moon</param>
    /// <returns>The distance in m; infinity when there is no telling</returns>
    private static double BestDistance(CelestialBody home, CelestialBody body)
    {
        CelestialBody homePlanet = PlanetOf(home);
        CelestialBody planet = PlanetOf(body);

        if (planet == homePlanet)
            return body == home || body.orbit == null ? double.PositiveInfinity : body.orbit.semiMajorAxis;

        if (planet.orbit == null || homePlanet.orbit == null)
            return double.PositiveInfinity;

        double ours = homePlanet.orbit.semiMajorAxis;
        double theirs = planet.orbit.semiMajorAxis;

        return theirs > ours ? theirs - ours : theirs + ours;
    }

    /// <summary>
    /// The planet a moon belongs to, or the planet itself
    /// </summary>
    /// <param name="body">A planet or moon</param>
    /// <returns>The planet</returns>
    private static CelestialBody PlanetOf(CelestialBody body)
    {
        while (body.referenceBody != null && body.referenceBody != body && !body.referenceBody.isStar)
            body = body.referenceBody;

        return body;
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
        return Localizer.Format("#autoLOC_LTech_Contract_Portrait_Title", ContractTools.BodyName(_body));
    }

    /// <summary>
    /// The story in Mission Control
    /// </summary>
    /// <returns>The localized story</returns>
    protected override string GetDescription()
    {
        return Localizer.Format("#autoLOC_LTech_Contract_Portrait_Desc", ContractTools.BodyName(_body));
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
        return Localizer.Format("#autoLOC_LTech_Contract_Portrait_Notes");
    }

    /// <summary>
    /// The message when it is done
    /// </summary>
    /// <returns>The localized message</returns>
    protected override string MessageCompleted()
    {
        return Localizer.Format("#autoLOC_LTech_Contract_Portrait_Done", ContractTools.BodyName(_body));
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