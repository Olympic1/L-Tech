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
using KSP.Localization;
using LtScience.Modules.Camera;
using LtScience.Modules.Skylab;

namespace LtScience.CareerContracts.StoryContracts;

/// <summary>
/// One chapter of a story (see Resources/Stories.cfg). It never expires and has no deadline; cancelling only costs the advance,
/// and the chapter comes back later. KSP finds this class by its name.
/// </summary>
internal class LTechStoryContract : Contract, ILTechContract
{
    // Names of the saved values
    private const string StoryValue = "story";
    private const string ChapterValue = "chapter";

    /// <summary>
    /// The chapter; null for a contract from a saved game whose story is gone
    /// </summary>
    private StoryChapter _chapter;

    // Which chapter it is, saved with the contract
    private string _story = string.Empty;
    private int _number;

    /// <summary>
    /// The name of the story
    /// </summary>
    internal string Story => _story;

    /// <summary>
    /// The place in the story, from 1
    /// </summary>
    internal int Number => _number;

    /// <summary>
    /// The planet or moon the contract is about, or null when it can be done anywhere
    /// </summary>
    public CelestialBody Body => _chapter?.Body;

    /// <summary>
    /// What to do
    /// </summary>
    public string Goal => _chapter?.DescribeGoal() ?? string.Empty;

    /// <summary>
    /// Shows on the map where to search, when the chapter asks for an anomaly
    /// </summary>
    /// <returns>The area, or null when there is nothing to show</returns>
    internal SearchArea ShowSearchArea()
    {
        return _chapter == null ? null : SearchArea.Create(this, _chapter.Body, _chapter.FindAnomaly(), _chapter.AreaRadius * 1000);
    }

    /// <summary>
    /// Radio astronomy of the right body
    /// </summary>
    /// <param name="body">The body the radio listened to</param>
    /// <returns>True when it completes the contract</returns>
    internal bool AcceptsRadio(CelestialBody body)
    {
        return _chapter is { Goal: StoryGoal.Radio } && body != null && body == _chapter.Body;
    }

    /// <summary>
    /// A picture of the right body or anomaly, with a high enough score
    /// </summary>
    /// <param name="shot">The picture just taken</param>
    /// <returns>True when it completes the contract</returns>
    internal bool AcceptsPicture(PhotoShot shot)
    {
        CelestialBody body = Body;

        if (body == null || shot.Score < _chapter.Score)
            return false;

        return _chapter.Goal switch
        {
            StoryGoal.Picture => shot.Body == body,
            StoryGoal.Anomaly => shot.Home == body && shot.Anomaly == _chapter.Anomaly,
            _ => false
        };
    }

    /// <summary>
    /// A measurement of the radiation in space near the right body
    /// </summary>
    /// <param name="body">Where it was measured</param>
    /// <param name="situation">The situation it was measured in</param>
    /// <returns>True when it completes the contract</returns>
    internal bool AcceptsMeasurement(CelestialBody body, ExperimentSituations situation)
    {
        return _chapter is { Goal: StoryGoal.Radiation } && body != null && body == _chapter.Body && ActiveExperiment.IsSpace(situation);
    }

    /// <summary>
    /// The right Skylab experiment, in space around any planet or moon
    /// </summary>
    /// <param name="experiment">The id of the finished experiment</param>
    /// <param name="situation">The situation it was started in</param>
    /// <returns>True when it completes the contract</returns>
    internal bool AcceptsExperiment(string experiment, ExperimentSituations situation)
    {
        return _chapter is { Goal: StoryGoal.Skylab } && experiment == _chapter.Experiment && ActiveExperiment.IsSpace(situation);
    }

    /// <summary>
    /// KSP refuses a contract by default, and asks this all the time for contracts on offer and active ones too: a contract whose story is gone
    /// is withdrawn, so it does not hold up the other stories. The real checks for a new contract are in Generate.
    /// </summary>
    /// <returns>True for a new contract and when its story exists</returns>
    public override bool MeetRequirements()
    {
        return ContractState == State.Generated || _chapter != null;
    }

    /// <summary>
    /// KSP takes back contracts that can be cancelled when too many are on offer, so a story contract on offer says that it can't be
    /// </summary>
    /// <returns>True once the player accepted it</returns>
    public override bool CanBeCancelled()
    {
        return ContractState != State.Offered;
    }

    /// <summary>
    /// Makes the contract of the chapter that is next; false when there is none now or KSP wants another difficulty
    /// </summary>
    /// <returns>True when the contract can be offered</returns>
    protected override bool Generate()
    {
        StoryChapter next = Stories.Next(MissionSeed);

        if (next == null || next.Prestige != prestige)
            return false;

        _chapter = next;
        _story = next.Story;
        _number = next.Number;
        agent = ContractTools.LTechAgent();

        AddParameter(new LTechStoryParameter());

        expiryType = DeadlineType.None;
        deadlineType = DeadlineType.None;
        IgnoresWeight = true;

        // Without an amount for a failure KSP asks the advance back, no more
        SetFunds(next.Advance, next.Funds, next.Body);
        SetReputation(next.Reputation, 0f);
        SetScience(next.Science);

        return true;
    }

    /// <summary>
    /// Offers the next chapter
    /// </summary>
    protected override void OnCompleted()
    {
        if (ContractSystem.Instance != null)
            ContractSystem.Instance.StartCoroutine(Stories.OfferNext());
    }

    /// <summary>
    /// The same chapter counts as the same contract
    /// </summary>
    /// <returns>The text KSP compares contracts by</returns>
    protected override string GetHashString()
    {
        return _story + _number;
    }

    /// <summary>
    /// The title in Mission Control
    /// </summary>
    /// <returns>The localized title, or the name of a story that is gone</returns>
    protected override string GetTitle()
    {
        return _chapter?.Text(StoryChapter.TitleText) ?? _story;
    }

    /// <summary>
    /// The story in Mission Control. In the archives a completed chapter also shows how it ended, as the player can delete the message about it
    /// </summary>
    /// <returns>The localized story</returns>
    protected override string GetDescription()
    {
        if (_chapter == null)
            return string.Empty;

        string description = _chapter.Text(StoryChapter.DescriptionText);

        if (ContractState != State.Completed)
            return description;

        return description + "\n\n" + Localizer.Format("#autoLOC_LTech_Story_Result") + "\n\n" + _chapter.Text(StoryChapter.DoneText);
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
        return ContractTools.Notes(_chapter?.Text(StoryChapter.NotesText));
    }

    /// <summary>
    /// The message when it is done, which is how the chapter ends
    /// </summary>
    /// <returns>The localized message</returns>
    protected override string MessageCompleted()
    {
        return _chapter?.Text(StoryChapter.DoneText) ?? string.Empty;
    }

    /// <summary>
    /// Saves the contract with the game
    /// </summary>
    /// <param name="node">The node of the contract</param>
    protected override void OnSave(ConfigNode node)
    {
        node.AddValue(StoryValue, _story);
        node.AddValue(ChapterValue, _number);
    }

    /// <summary>
    /// Reads the contract from the saved game
    /// </summary>
    /// <param name="node">The node of the contract</param>
    protected override void OnLoad(ConfigNode node)
    {
        node.TryGetValue(StoryValue, ref _story);
        node.TryGetValue(ChapterValue, ref _number);
        _chapter = Stories.Find(_story, _number);
    }
}