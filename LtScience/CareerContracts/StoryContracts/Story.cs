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
using LtScience.Utilities;

namespace LtScience.CareerContracts.StoryContracts;

/// <summary>
/// One story, read from an LTECH_STORY node (see Resources/Stories.cfg): chapters that are contracts, one after the other
/// </summary>
internal class Story
{
    // Node and value names of the stories
    internal const string StoryNode = "LTECH_STORY";
    private const string ChapterNode = "CHAPTER";
    private const string NameValue = "name";

    /// <summary>
    /// The chapters, in order
    /// </summary>
    internal readonly List<StoryChapter> Chapters = [];

    /// <summary>
    /// The name of the story, saved with its contracts and part of the names of its texts
    /// </summary>
    internal string Name = string.Empty;

    /// <summary>
    /// Whether a chapter goes to another planet than the home world and its moons
    /// </summary>
    internal bool IsFar
    {
        get
        {
            CelestialBody home = ContractTools.PlanetOf(FlightGlobals.GetHomeBody());

            return Chapters.Any(c => c.Body != null && ContractTools.PlanetOf(c.Body) != home);
        }
    }

    /// <summary>
    /// Reads a story
    /// </summary>
    /// <param name="node">The LTECH_STORY node</param>
    /// <returns>The story, or null when something in it is wrong</returns>
    internal static Story Load(ConfigNode node)
    {
        Story story = new();

        if (!node.TryGetValue(NameValue, ref story.Name) || story.Name.Length == 0)
        {
            Log.Warning("Story without a name, skipped.");
            return null;
        }

        foreach (ConfigNode chapterNode in node.GetNodes(ChapterNode))
        {
            StoryChapter chapter = StoryChapter.Load(chapterNode, story.Name, story.Chapters.Count + 1);

            if (chapter == null)
                return null;

            story.Chapters.Add(chapter);
        }

        return story;
    }

    /// <summary>
    /// Whether everything the story needs exists in this game. A planet pack can take away its planets, moons and anomalies.
    /// </summary>
    /// <returns>True when all chapters can be done</returns>
    internal bool IsPossible()
    {
        return Chapters.Count > 0 && Chapters.All(c => c.IsPossible());
    }
}