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

using KSP.Localization;

namespace LtScience.Modules.Skylab;

/// <summary>
/// Definition of one Skylab experiment, read from the LTECH node inside an EXPERIMENT_DEFINITION (see Resources/ScienceDefs.cfg):
/// which resource it uses, how much and how fast, and optionally how much ElectricCharge it uses next to it.
/// </summary>
public class Experiment
{
    // Node and value names of the experiment definitions (Resources/ScienceDefs.cfg)
    internal const string EXPERIMENT_DEFINITION = "EXPERIMENT_DEFINITION";
    internal const string LTECH = "LTECH";
    private const string ID = "id";
    private const string BIOME_MASK = "biomeMask";
    private const string SITUATION_MASK = "situationMask";
    private const string GROUP = "group";
    private const string LABEL = "label";
    private const string TOOLTIP = "tooltip";
    private const string RESOURCE_USED = "resourceUsed";
    private const string RESOURCE_AMT_REQUIRED = "resourceAmtRequired";
    private const string XMIT_DATA_SCALAR = "xmitDataScalar";
    private const string RESOURCE_USAGE_RATE = "resourceUsageRate";
    private const string EC_REQUIRED = "ecRequired";
    private const string RADIATION_DOSE = "radiationDose";
    private const string PARALLEL = "parallel";

    /// <summary>
    /// The situations in which each biome has its own result (a mask of ExperimentSituations)
    /// </summary>
    internal uint biomeMask;

    /// <summary>
    /// ElectricCharge used next to the resource over the whole experiment, in step with the progress (0: none)
    /// </summary>
    internal double ecRequired;

    /// <summary>
    /// The experiment adds up the radiation dose at the vessel while it runs (microbe cultures); the total sets the result text
    /// </summary>
    internal bool radiationDose;

    /// <summary>
    /// Theme the Skylab window lists it under (a localized heading; empty: at the end)
    /// </summary>
    internal string group = "";

    /// <summary>
    /// Runs next to another experiment (the long stay): it follows the crew, the lab stays free
    /// </summary>
    internal bool parallel;

    /// <summary>
    /// The localized name on its button
    /// </summary>
    internal string label = "";

    /// <summary>
    /// The experiment id
    /// </summary>
    internal string name;

    /// <summary>
    /// The resource it uses
    /// </summary>
    internal string neededResourceName = "";

    /// <summary>
    /// The amount of the resource the whole experiment uses
    /// </summary>
    internal double resourceAmtRequired;

    /// <summary>
    /// The amount used per physics frame of 0.02 s at normal speed
    /// </summary>
    internal double resourceUsageRate;

    /// <summary>
    /// The situations it can run in (a mask of ExperimentSituations)
    /// </summary>
    internal uint situationMask;

    /// <summary>
    /// The localized tooltip of its button
    /// </summary>
    internal string tooltip = "";

    /// <summary>
    /// Share of the science value a transmission gives, 0 to 1 (0: the stock default)
    /// </summary>
    internal float xmitDataScalar;

    /// <summary>
    /// Seconds the experiment takes at normal speed; the usage rate is per physics frame of 0.02 s
    /// </summary>
    internal double Duration => resourceUsageRate > 0 ? resourceAmtRequired / resourceUsageRate * 0.02 : 0;

    /// <summary>
    /// An experiment with only its id; Load fills in the rest
    /// </summary>
    /// <param name="id">The experiment id</param>
    private Experiment(string id)
    {
        name = id;
    }

    /// <summary>
    /// Creates the experiment from its EXPERIMENT_DEFINITION: the id and masks from the definition, the rest from its LTECH node.
    /// </summary>
    /// <param name="definition">The EXPERIMENT_DEFINITION node, with an LTECH node</param>
    /// <returns>The experiment</returns>
    internal static Experiment Load(ConfigNode definition)
    {
        string id = "";
        definition.TryGetValue(ID, ref id);

        Experiment experiment = new(id);
        definition.TryGetValue(BIOME_MASK, ref experiment.biomeMask);
        definition.TryGetValue(SITUATION_MASK, ref experiment.situationMask);

        ConfigNode node = definition.GetNode(LTECH);

        node.TryGetValue(GROUP, ref experiment.group);
        node.TryGetValue(LABEL, ref experiment.label);
        node.TryGetValue(TOOLTIP, ref experiment.tooltip);
        node.TryGetValue(RESOURCE_USED, ref experiment.neededResourceName);
        node.TryGetValue(RESOURCE_AMT_REQUIRED, ref experiment.resourceAmtRequired);
        node.TryGetValue(XMIT_DATA_SCALAR, ref experiment.xmitDataScalar);
        node.TryGetValue(RESOURCE_USAGE_RATE, ref experiment.resourceUsageRate);
        node.TryGetValue(EC_REQUIRED, ref experiment.ecRequired);
        node.TryGetValue(RADIATION_DOSE, ref experiment.radiationDose);
        node.TryGetValue(PARALLEL, ref experiment.parallel);

        // The cfg holds localization keys; KSP does not translate custom nodes by itself
        experiment.group = Localizer.Format(experiment.group);
        experiment.label = Localizer.Format(experiment.label);
        experiment.tooltip = Localizer.Format(experiment.tooltip);

        return experiment;
    }
}