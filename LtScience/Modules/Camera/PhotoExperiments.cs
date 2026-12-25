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
using System.Reflection;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;

namespace LtScience.Modules.Camera;

/// <summary>
/// One photo experiment per celestial body ("photo-body-Mun", titled "Photo of Mun"), copied from the photo-body definition once the bodies exist.
/// Per body because KSP rebuilds a subject's title from its id when a game loads: so it reads "Photo of Mun while in space near Kerbin", also for the bodies of planet packs.
/// A body with a definition of its own in a config keeps that one.
/// </summary>
[KSPAddon(KSPAddon.Startup.MainMenu, true)]
internal class PhotoExperiments : MonoBehaviour
{
    // Start of the experiment ids, and the definition they are copied from
    private const string BodyPrefix = "photo-body-";
    private const string Template = "photo-body";

    // Node and value names of an experiment definition
    private const string DefinitionNode = "EXPERIMENT_DEFINITION";
    private const string IdValue = "id";
    private const string TitleValue = "title";

    /// <summary>
    /// The experiments are made only once per game session
    /// </summary>
    private static bool _registered;

    /// <summary>
    /// Registers the photo experiments once the game is loaded
    /// </summary>
    private void Start()
    {
        Register();
    }

    /// <summary>
    /// The photo experiment of a body ("Photo of ...")
    /// </summary>
    /// <param name="body">The planet or moon</param>
    /// <returns>The experiment, or null when it is not defined</returns>
    internal static ScienceExperiment ForBody(CelestialBody body)
    {
        Register();

        return ResearchAndDevelopment.GetExperiment(BodyPrefix + body.name);
    }

    /// <summary>
    /// Makes a photo experiment for every body from the template, once
    /// </summary>
    private static void Register()
    {
        if (_registered || FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0)
            return;

        _registered = true;
        ConfigNode template = GameDatabase.Instance.GetConfigNodes(DefinitionNode).FirstOrDefault(n => n.GetValue(IdValue) == Template);

        if (template == null)
        {
            Log.Error("PhotoExperiments: experiment " + Template + " is not defined.");
            return;
        }

        // Makes KSP read the definitions first, then adds ours to its list
        ResearchAndDevelopment.GetExperiment(Template);

        if (typeof(ResearchAndDevelopment).GetField("experiments", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is not Dictionary<string, ScienceExperiment> experiments)
        {
            Log.Error("PhotoExperiments: the list of experiments was not found.");
            return;
        }

        foreach (CelestialBody body in FlightGlobals.Bodies)
        {
            string id = BodyPrefix + body.name;

            if (body.isStar || experiments.ContainsKey(id))
                continue;

            ConfigNode node = template.CreateCopy();
            node.SetValue(IdValue, id);
            node.SetValue(TitleValue, Localizer.Format("#autoLOC_LTech_Photo_Body_Title", body.displayName.LocalizeRemoveGender()));

            ScienceExperiment exp = new();
            exp.Load(node);
            experiments.Add(id, exp);
        }
    }
}