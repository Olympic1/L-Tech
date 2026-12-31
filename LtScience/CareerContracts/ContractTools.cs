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

using System;
using System.Collections.Generic;
using System.Linq;
using Contracts;
using Contracts.Agents;
using FinePrint.Utilities;
using LtScience.Modules.Camera;
using LtScience.Modules.Radio;
using LtScience.Utilities;

namespace LtScience.CareerContracts;

/// <summary>
/// What the L-Tech contracts share. Not a base class: KSP tries to offer every class derived from Contract, also an abstract one.
/// </summary>
internal static class ContractTools
{
    /// <summary>
    /// Photo contracts on offer at the same time
    /// </summary>
    internal const int MaxPhotoContracts = 2;

    // L-Tech's agency (Agents.cfg), and the names of the saved values
    private const string AgentName = "L-Tech Scientific Industries";
    private const string BodyValue = "body";
    private const string ScoreValue = "score";

    // Days on offer, and Kerbin days to complete it (5 years, like the stock science contracts)
    private const int MinExpireDays = 1;
    private const int MaxExpireDays = 7;
    private const float DeadlineDays = 2130f;

    /// <summary>
    /// Whether there is room for another contract of this kind on offer
    /// </summary>
    /// <typeparam name="T">The kind of contract</typeparam>
    /// <param name="max">How many may be on offer at the same time</param>
    /// <returns>True when another one may be offered</returns>
    internal static bool CanOffer<T>(int max) where T : ILTechContract
    {
        return ContractSystem.Instance != null && ContractSystem.Instance.GetCurrentContracts<Contract>(c => c is T && c.ContractState == Contract.State.Offered).Length < max;
    }

    /// <summary>
    /// Whether a contract of this kind for this body is already on offer or active
    /// </summary>
    /// <typeparam name="T">The kind of contract</typeparam>
    /// <param name="body">The planet or moon</param>
    /// <returns>True when there is one</returns>
    internal static bool IsRunning<T>(CelestialBody body) where T : Contract, ILTechContract
    {
        return ContractSystem.Instance.AnyCurrentContracts<T>(c => c.Body == body);
    }

    /// <summary>
    /// The cameras the player can build with now, as they are in the part list
    /// </summary>
    /// <returns>The camera modules of the part prefabs</returns>
    internal static List<HullCamera> Cameras()
    {
        return UnlockedModules<HullCamera>();
    }

    /// <summary>
    /// Whether the player can build with a radio that searches for signals
    /// </summary>
    /// <returns>True when there is one</returns>
    internal static bool HasSignalFinder()
    {
        return UnlockedModules<RadioExperiment>().Any(r => r.signalFinder);
    }

    /// <summary>
    /// Whether the player can build with a radio that listens to planets and moons from afar
    /// </summary>
    /// <returns>True when there is one</returns>
    internal static bool HasAstronomyRadio()
    {
        return UnlockedModules<RadioExperiment>().Any(r => !string.IsNullOrEmpty(r.astronomyExperimentID));
    }

    /// <summary>
    /// Whether the player can build with a part that has this module
    /// </summary>
    /// <typeparam name="T">The module</typeparam>
    /// <returns>True when there is one</returns>
    internal static bool IsUnlocked<T>() where T : PartModule
    {
        return UnlockedModules<T>().Count > 0;
    }

    /// <summary>
    /// The modules of this kind on every part whose technology is researched
    /// </summary>
    /// <typeparam name="T">The module</typeparam>
    /// <returns>The modules of the part prefabs</returns>
    private static List<T> UnlockedModules<T>() where T : PartModule
    {
        List<T> modules = [];

        foreach (AvailablePart info in PartLoader.LoadedPartsList)
        {
            T module = info.partPrefab == null ? null : info.partPrefab.FindModuleImplementing<T>();

            if (module != null && ResearchAndDevelopment.PartTechAvailable(info))
                modules.Add(module);
        }

        return modules;
    }

    /// <summary>
    /// Whether the player has had a vessel in orbit around the body
    /// </summary>
    /// <param name="body">The planet or moon</param>
    /// <returns>True when it has, with or without crew</returns>
    internal static bool HasOrbited(CelestialBody body)
    {
        return ProgressUtilities.GetBodyProgress(ProgressType.ORBIT, body);
    }

    /// <summary>
    /// Whether the player has had a vessel on the ground or in the water of the body
    /// </summary>
    /// <param name="body">The planet or moon</param>
    /// <returns>True when it has, with or without crew</returns>
    internal static bool HasLanded(CelestialBody body)
    {
        return ProgressUtilities.GetBodyProgress(ProgressType.LANDING, body) || ProgressUtilities.GetBodyProgress(ProgressType.SPLASHDOWN, body);
    }

    /// <summary>
    /// Whether the player knows that the body exists. Always so in the stock game; ResearchBodies hides planets and moons until they are discovered.
    /// </summary>
    /// <param name="body">The planet or moon</param>
    /// <returns>True when it is not hidden</returns>
    internal static bool IsDiscovered(CelestialBody body)
    {
        return body.DiscoveryInfo == null || body.DiscoveryInfo.Level != DiscoveryLevels.Presence;
    }

    /// <summary>
    /// The planet a moon belongs to, or the planet itself
    /// </summary>
    /// <param name="body">A planet or moon</param>
    /// <returns>The planet</returns>
    internal static CelestialBody PlanetOf(CelestialBody body)
    {
        while (body.referenceBody != null && body.referenceBody != body && !body.referenceBody.isStar)
            body = body.referenceBody;

        return body;
    }

    /// <summary>
    /// One of the choices (a body, an experiment), always the same one for the same contract; null when there is none
    /// </summary>
    /// <typeparam name="T">The kind of choice</typeparam>
    /// <param name="choices">What to choose from</param>
    /// <param name="seed">The seed of the contract</param>
    /// <returns>The choice, or null</returns>
    internal static T Pick<T>(IEnumerable<T> choices, int seed) where T : class
    {
        T[] list = [.. choices];

        return list.Length == 0 ? null : list[new Random(seed).Next(list.Length)];
    }

    /// <summary>
    /// The score for an easy, a normal or a hard contract
    /// </summary>
    /// <param name="prestige">The difficulty of the contract</param>
    /// <param name="easy">The score for an easy one</param>
    /// <param name="normal">The score for a normal one</param>
    /// <param name="hard">The score for a hard one</param>
    /// <returns>The score the picture needs</returns>
    internal static int ScoreFor(Contract.ContractPrestige prestige, int easy, int normal, int hard)
    {
        return prestige switch
        {
            Contract.ContractPrestige.Trivial => easy,
            Contract.ContractPrestige.Significant => normal,
            _ => hard
        };
    }

    /// <summary>
    /// L-Tech itself; null when it is missing, KSP then chooses an agency
    /// </summary>
    /// <returns>The agency, or null</returns>
    internal static Agent LTechAgent()
    {
        return AgentList.Instance == null ? null : AgentList.Instance.GetAgent(AgentName);
    }

    /// <summary>
    /// The notes of a contract as the stock contracts show them: in Mission Control with an empty line between the notes and the objectives
    /// </summary>
    /// <param name="notes">The localized notes, or null when there are none</param>
    /// <returns>The notes to show</returns>
    internal static string Notes(string notes)
    {
        if (string.IsNullOrEmpty(notes))
            return string.Empty;

        // Mission Control is part of the space center; the list of contracts in the other scenes has its own spacing
        return HighLogic.LoadedScene == GameScenes.SPACECENTER ? notes + "\n" : notes;
    }

    /// <summary>
    /// The name of a body for the player
    /// </summary>
    /// <param name="body">The planet or moon, or null</param>
    /// <returns>Its localized name, empty without a body</returns>
    internal static string BodyName(CelestialBody body)
    {
        return body == null ? string.Empty : body.displayName.LocalizeRemoveGender();
    }

    /// <summary>
    /// How long the contract is on offer and how long the player has for it
    /// </summary>
    /// <param name="expiry">The contract's SetExpiry: the fewest and the most days on offer</param>
    /// <param name="deadline">The contract's SetDeadlineDays: the days to complete it, and the body they are scaled for (none)</param>
    internal static void SetDates(Action<int, int> expiry, Action<float, CelestialBody> deadline)
    {
        expiry(MinExpireDays, MaxExpireDays);
        deadline(DeadlineDays, null);
    }

    /// <summary>
    /// Saves the body and the score with the contract
    /// </summary>
    /// <param name="node">The node of the contract</param>
    /// <param name="body">The planet or moon</param>
    /// <param name="score">The score the picture needs</param>
    internal static void Save(ConfigNode node, CelestialBody body, int score)
    {
        SaveBody(node, body);
        node.AddValue(ScoreValue, score);
    }

    /// <summary>
    /// Saves the body with the contract
    /// </summary>
    /// <param name="node">The node of the contract</param>
    /// <param name="body">The planet or moon</param>
    internal static void SaveBody(ConfigNode node, CelestialBody body)
    {
        node.AddValue(BodyValue, body == null ? string.Empty : body.name);
    }

    /// <summary>
    /// Reads the body and the score back
    /// </summary>
    /// <param name="node">The node of the contract</param>
    /// <param name="body">Gets the planet or moon, or null</param>
    /// <param name="score">Gets the score the picture needs</param>
    internal static void Load(ConfigNode node, out CelestialBody body, out int score)
    {
        body = LoadBody(node);
        score = 0;
        node.TryGetValue(ScoreValue, ref score);
    }

    /// <summary>
    /// Reads the body back. It is null when it is gone, for example after removing a planet pack; nothing completes the contract then.
    /// </summary>
    /// <param name="node">The node of the contract</param>
    /// <returns>The planet or moon, or null</returns>
    internal static CelestialBody LoadBody(ConfigNode node)
    {
        string name = node.GetValue(BodyValue);
        CelestialBody body = FlightGlobals.Bodies.FirstOrDefault(b => b.name == name);

        if (body == null)
            Log.Warning("Contract: there is no planet or moon named " + name + ".");

        return body;
    }
}