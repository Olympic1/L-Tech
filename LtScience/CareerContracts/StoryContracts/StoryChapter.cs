/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2027, Arne Peirs (Olympic1)
 * Copyright © 2016-2027, Jonathan Bayer (linuxgurugamer)
 *
 * Kerbal Space Program is Copyright © 2011-2022 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 *
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2027, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System.Linq;
using Contracts;
using KSP.Localization;
using LtScience.Modules.Radiation;
using LtScience.Modules.Skylab;
using LtScience.Utilities;

namespace LtScience.CareerContracts.StoryContracts;

/// <summary>
/// One chapter of a story, read from a CHAPTER node: what to do, where, and what it pays. Its texts have fixed names:
/// #autoLOC_LTech_Story_(story)_(number)_Title, _Desc, _Notes and _Done, and _Goal when it asks for an anomaly.
/// </summary>
internal class StoryChapter
{
    // Value names of the chapters
    private const string GoalValue = "goal";
    private const string BodyValue = "body";
    private const string AnomalyValue = "anomaly";
    private const string RadiusValue = "radius";
    private const string ExperimentValue = "experiment";
    private const string ScoreValue = "score";
    private const string PrestigeValue = "prestige";
    private const string AdvanceValue = "advance";
    private const string FundsValue = "funds";
    private const string ReputationValue = "reputation";
    private const string ScienceValue = "science";

    // Parts of the names of the texts
    private const string TextPrefix = "#autoLOC_LTech_Story_";
    internal const string TitleText = "Title";
    internal const string DescriptionText = "Desc";
    internal const string NotesText = "Notes";
    internal const string DoneText = "Done";
    private const string GoalText = "Goal";

    /// <summary>
    /// The name of the story
    /// </summary>
    internal readonly string Story;

    /// <summary>
    /// The place in the story, from 1
    /// </summary>
    internal readonly int Number;

    /// <summary>
    /// What to do
    /// </summary>
    internal StoryGoal Goal;

    /// <summary>
    /// The internal name of the planet or moon; empty for a Skylab experiment, which can be done anywhere
    /// </summary>
    private string _bodyName = string.Empty;

    /// <summary>
    /// The internal name of the anomaly to take a picture of
    /// </summary>
    internal string Anomaly = string.Empty;

    /// <summary>
    /// The radius of the search area for the anomaly in km. At 50 km or less the Handy Radio Receiver hears the anomaly from everywhere in it (100 km).
    /// </summary>
    internal double AreaRadius = 50;

    /// <summary>
    /// The id of the Skylab experiment
    /// </summary>
    internal string Experiment = string.Empty;

    /// <summary>
    /// The score a picture needs
    /// </summary>
    internal int Score;

    /// <summary>
    /// The difficulty KSP shows it with
    /// </summary>
    internal Contract.ContractPrestige Prestige = Contract.ContractPrestige.Trivial;

    // What it pays, before KSP multiplies it for the difficulty, and the funds for the body
    internal float Advance;
    internal float Funds;
    internal float Reputation;
    internal float Science;

    /// <summary>
    /// The planet or moon it is about; null when it can be done anywhere, or when the body does not exist in this game
    /// </summary>
    internal CelestialBody Body => _bodyName.Length == 0 ? null : FlightGlobals.Bodies.FirstOrDefault(b => b.bodyName == _bodyName);

    /// <summary>
    /// A chapter with only its place; Load fills in the rest
    /// </summary>
    /// <param name="story">The name of the story</param>
    /// <param name="number">The place in the story, from 1</param>
    private StoryChapter(string story, int number)
    {
        Story = story;
        Number = number;
    }

    /// <summary>
    /// Reads a chapter
    /// </summary>
    /// <param name="node">The CHAPTER node</param>
    /// <param name="story">The name of the story</param>
    /// <param name="number">The place in the story, from 1</param>
    /// <returns>The chapter, or null when it does not say what to do or where</returns>
    internal static StoryChapter Load(ConfigNode node, string story, int number)
    {
        StoryChapter chapter = new(story, number);

        bool hasGoal = node.TryGetEnum(GoalValue, ref chapter.Goal, StoryGoal.Radio);
        node.TryGetValue(BodyValue, ref chapter._bodyName);
        node.TryGetValue(AnomalyValue, ref chapter.Anomaly);
        node.TryGetValue(RadiusValue, ref chapter.AreaRadius);
        node.TryGetValue(ExperimentValue, ref chapter.Experiment);
        node.TryGetValue(ScoreValue, ref chapter.Score);
        node.TryGetEnum(PrestigeValue, ref chapter.Prestige, Contract.ContractPrestige.Trivial);
        node.TryGetValue(AdvanceValue, ref chapter.Advance);
        node.TryGetValue(FundsValue, ref chapter.Funds);
        node.TryGetValue(ReputationValue, ref chapter.Reputation);
        node.TryGetValue(ScienceValue, ref chapter.Science);

        bool hasPlace = chapter.Goal == StoryGoal.Skylab ? chapter.Experiment.Length > 0 : chapter._bodyName.Length > 0;

        if (hasGoal && hasPlace && (chapter.Goal != StoryGoal.Anomaly || chapter.Anomaly.Length > 0))
            return chapter;

        Log.Warning("Story " + story + ": chapter " + number + " is not complete, story skipped.");

        return null;
    }

    /// <summary>
    /// Whether the planet or moon, the anomaly and the experiment exist in this game
    /// </summary>
    /// <returns>True when the chapter can be done</returns>
    internal bool IsPossible()
    {
        if (Goal == StoryGoal.Skylab)
        {
            Addon.InitExperiments();
            return Addon.Experiments.ContainsKey(Experiment);
        }

        return Goal == StoryGoal.Anomaly ? FindAnomaly() != null : Body != null;
    }

    /// <summary>
    /// Whether the player knows the planet or moon it is about
    /// </summary>
    /// <returns>True when it is not hidden, or when the chapter can be done anywhere</returns>
    internal bool IsDiscovered()
    {
        CelestialBody body = Body;

        return body == null || ContractTools.IsDiscovered(body);
    }

    /// <summary>
    /// The anomaly to take a picture of
    /// </summary>
    /// <returns>The anomaly, or null when there is none in this game</returns>
    internal PQSSurfaceObject FindAnomaly()
    {
        CelestialBody body = Body;

        if (Goal != StoryGoal.Anomaly || body == null || body.pqsSurfaceObjects == null)
            return null;

        return body.pqsSurfaceObjects.FirstOrDefault(a => a != null && a.SurfaceObjectName == Anomaly);
    }

    /// <summary>
    /// Whether the player can build with the parts for it
    /// </summary>
    /// <returns>True when all of them are researched</returns>
    internal bool IsUnlocked()
    {
        return Goal switch
        {
            StoryGoal.Radio => ContractTools.HasAstronomyRadio(),
            StoryGoal.Picture => ContractTools.Cameras().Count > 0,
            StoryGoal.Radiation => ContractTools.IsUnlocked<ModuleRadiationSensor>(),
            StoryGoal.Anomaly => ContractTools.HasSignalFinder() && ContractTools.Cameras().Any(c => !c.IsTelescope),
            _ => ContractTools.IsUnlocked<SkylabExperiment>()
        };
    }

    /// <summary>
    /// One of the texts of the chapter
    /// </summary>
    /// <param name="part">Which text (TitleText, ...)</param>
    /// <returns>The localized text</returns>
    internal string Text(string part)
    {
        return Localizer.Format(TextPrefix + Story + "_" + Number + "_" + part, ContractTools.BodyName(Body), Score);
    }

    /// <summary>
    /// What to do, for the list of goals. Only an anomaly has a text of its own, the others are the same in every story.
    /// </summary>
    /// <returns>The localized text</returns>
    internal string DescribeGoal()
    {
        return Goal switch
        {
            StoryGoal.Radio => Localizer.Format("#autoLOC_LTech_Story_Goal_Radio", ContractTools.BodyName(Body)),
            StoryGoal.Picture => Localizer.Format("#autoLOC_LTech_Contract_Portrait_Goal", ContractTools.BodyName(Body), Score),
            StoryGoal.Radiation => Localizer.Format("#autoLOC_LTech_Contract_Radiation_Goal_Space", ContractTools.BodyName(Body)),
            StoryGoal.Skylab => Localizer.Format("#autoLOC_LTech_Story_Goal_Skylab", ResearchAndDevelopment.GetExperiment(Experiment)?.experimentTitle ?? Experiment),
            _ => Text(GoalText)
        };
    }
}