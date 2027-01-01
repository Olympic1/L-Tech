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

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Contracts;
using FinePrint.Utilities;
using LtScience.Utilities;

namespace LtScience.CareerContracts.StoryContracts;

/// <summary>
/// The stories and which chapter is next. The progress is not saved apart: it follows from the completed contracts.
/// </summary>
internal static class Stories
{
    /// <summary>
    /// All stories, read from the config files the first time they are needed
    /// </summary>
    private static List<Story> _stories;

    /// <summary>
    /// All stories
    /// </summary>
    private static List<Story> All
    {
        get
        {
            if (_stories == null)
            {
                _stories = [.. GameDatabase.Instance.GetConfigNodes(Story.StoryNode).Select(Story.Load).Where(s => s != null)];
                Log.Info("Stories: " + string.Join(", ", _stories.Select(s => s.Name)));
            }

            return _stories;
        }
    }

    /// <summary>
    /// A chapter by its story and place, for a contract from a saved game
    /// </summary>
    /// <param name="story">The name of the story</param>
    /// <param name="number">The place in the story, from 1</param>
    /// <returns>The chapter, or null when it is gone from the config files</returns>
    internal static StoryChapter Find(string story, int number)
    {
        return All.FirstOrDefault(s => s.Name == story)?.Chapters.FirstOrDefault(c => c.Number == number);
    }

    /// <summary>
    /// The chapter to offer now: the next one of the story that has begun, else the first one of a new story. One contract at a time.
    /// </summary>
    /// <param name="seed">The seed of the contract, chooses a new story</param>
    /// <returns>The chapter, or null when there is none now</returns>
    internal static StoryChapter Next(int seed)
    {
        // A contract that was just completed stays in this list for a moment too
        if (ContractSystem.Instance == null || ContractSystem.Instance.Contracts.OfType<LTechStoryContract>().Any())
            return null;

        List<Story> newStories = [];

        foreach (Story story in All.Where(s => s.IsPossible()))
        {
            StoryChapter next = story.Chapters.FirstOrDefault(c => !IsCompleted(c));

            if (next == null)
                continue;

            // Never two stories at once: wait until the player has the parts for the next chapter and knows where it is
            if (next.Number > 1)
                return next.IsUnlocked() && next.IsDiscovered() ? next : null;

            if (next.IsUnlocked() && story.Chapters.All(c => c.IsDiscovered()) && (!story.IsFar || HasLeftHome()))
                newStories.Add(story);
        }

        return ContractTools.Pick(newStories, seed)?.Chapters[0];
    }

    /// <summary>
    /// Whether the player completed the contract of this chapter
    /// </summary>
    /// <param name="chapter">The chapter</param>
    /// <returns>True when it is done</returns>
    private static bool IsCompleted(StoryChapter chapter)
    {
        return ContractSystem.Instance.AnyCompletedContracts<LTechStoryContract>(c => c.Story == chapter.Story && c.Number == chapter.Number);
    }

    /// <summary>
    /// Whether the player has been anywhere outside the home world and its moons, also in an orbit around the Sun
    /// </summary>
    /// <returns>True when a vessel has been there</returns>
    private static bool HasLeftHome()
    {
        CelestialBody home = ContractTools.PlanetOf(FlightGlobals.GetHomeBody());

        return FlightGlobals.Bodies.Any(b => ContractTools.PlanetOf(b) != home && ProgressUtilities.GetAnyBodyProgress(b));
    }

    /// <summary>
    /// Offers the next chapter of a story that has begun as soon as KSP is ready for it, because KSP chooses its contracts at random
    /// and could leave the player waiting. The first chapter is left to KSP, so a new story comes up between the other contracts.
    /// </summary>
    /// <returns>The coroutine</returns>
    internal static IEnumerator OfferNext()
    {
        if (HighLogic.CurrentGame == null || HighLogic.CurrentGame.Mode != Game.Modes.CAREER)
            yield break;

        while (!ContractSystem.loaded || ContractSystem.Instance == null)
            yield return null;

        // KSP moves a completed contract to the finished ones a moment later
        while (ContractSystem.Instance != null && ContractSystem.Instance.Contracts.OfType<LTechStoryContract>().Any(c => c.IsFinished()))
            yield return null;

        int seed = UnityEngine.Random.Range(0, int.MaxValue);
        StoryChapter next = Next(seed);

        if (next == null || next.Number == 1)
            yield break;

        Contract contract = ContractSystem.Instance.GenerateContract(seed, next.Prestige, typeof(LTechStoryContract));

        if (contract == null || !contract.Offer())
        {
            Log.Warning("Story " + next.Story + ": chapter " + next.Number + " could not be offered.");
            yield break;
        }

        ContractSystem.Instance.Contracts.Add(contract);
        GameEvents.Contract.onContractsListChanged.Fire();
        Log.Info("Story " + next.Story + ": chapter " + next.Number + " is on offer.");
    }
}