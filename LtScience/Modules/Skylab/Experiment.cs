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

using System;
using KSP.Localization;

namespace LtScience.Modules.Skylab;

/// <summary>
/// Definition of one Skylab experiment, read from the LTECH node inside an EXPERIMENT_DEFINITION (see Resources/ScienceDefs.cfg):
/// which resource it uses, how much and how fast, and optionally how much ElectricCharge it uses next to it.
/// </summary>
public class Experiment
{
    // Node and value names of the experiment definitions (Resources/ScienceDefs.cfg)
    internal const string DefinitionNode = "EXPERIMENT_DEFINITION";
    internal const string LTechNode = "LTECH";
    private const string IdValue = "id";
    private const string BiomeMaskValue = "biomeMask";
    private const string SituationMaskValue = "situationMask";
    private const string GroupValue = "group";
    private const string LabelValue = "label";
    private const string TooltipValue = "tooltip";
    private const string ResourceUsedValue = "resourceUsed";
    private const string ResourceAmtRequiredValue = "resourceAmtRequired";
    private const string XmitDataScalarValue = "xmitDataScalar";
    private const string ResourceUsageRateValue = "resourceUsageRate";
    private const string EcRequiredValue = "ecRequired";
    private const string RadiationDoseValue = "radiationDose";
    private const string ParallelValue = "parallel";
    private const string HomeDaysValue = "homeDays";

    // Seconds in a day of Kerbin, the day the usage rates are made for, and how much longer than that a day of the home world may count
    private const double KerbinDay = 21600;
    private const double MaxDayFactor = 4;

    /// <summary>
    /// The situations in which each biome has its own result (a mask of ExperimentSituations)
    /// </summary>
    internal uint BiomeMask;

    /// <summary>
    /// ElectricCharge used next to the resource over the whole experiment, in step with the progress (0: none)
    /// </summary>
    internal double EcRequired;

    /// <summary>
    /// The experiment adds up the radiation dose at the vessel while it runs (microbe cultures); the total sets the result text
    /// </summary>
    internal bool RadiationDose;

    /// <summary>
    /// Theme the Skylab window lists it under (a localized heading; empty: at the end)
    /// </summary>
    internal string Group = "";

    /// <summary>
    /// Runs next to another experiment (the long stay, the plants): it takes days, and the lab stays free
    /// </summary>
    internal bool Parallel;

    /// <summary>
    /// Takes a number of days of the home world: longer where the days are longer, such as the 24 hours of Earth in RSS
    /// </summary>
    private bool _homeDays;

    /// <summary>
    /// The localized name on its button
    /// </summary>
    internal string Label = "";

    /// <summary>
    /// The experiment id
    /// </summary>
    internal readonly string Name;

    /// <summary>
    /// The resource it uses
    /// </summary>
    internal string NeededResourceName = "";

    /// <summary>
    /// The amount of the resource the whole experiment uses
    /// </summary>
    internal double ResourceAmtRequired;

    /// <summary>
    /// The amount used per physics frame of 0.02 s at normal speed, as in the definition: with the 6-hour days of Kerbin
    /// </summary>
    private double _usageRate;

    /// <summary>
    /// The amount used per physics frame of 0.02 s at normal speed; less with longer days, when the experiment takes a number of days
    /// </summary>
    internal double ResourceUsageRate => _homeDays ? _usageRate / DayFactor() : _usageRate;

    /// <summary>
    /// The situations it can run in (a mask of ExperimentSituations)
    /// </summary>
    internal uint SituationMask;

    /// <summary>
    /// The localized tooltip of its button
    /// </summary>
    internal string Tooltip = "";

    /// <summary>
    /// Share of the science value a transmission gives, 0 to 1 (0: the stock default)
    /// </summary>
    internal float XmitDataScalar;

    /// <summary>
    /// Seconds the experiment takes at normal speed; the usage rate is per physics frame of 0.02 s
    /// </summary>
    internal double Duration => ResourceUsageRate > 0 ? ResourceAmtRequired / ResourceUsageRate * 0.02 : 0;

    /// <summary>
    /// An experiment with only its id; Load fills in the rest
    /// </summary>
    /// <param name="id">The experiment id</param>
    private Experiment(string id)
    {
        Name = id;
    }

    /// <summary>
    /// Creates the experiment from its EXPERIMENT_DEFINITION: the id and masks from the definition, the rest from its LTECH node.
    /// </summary>
    /// <param name="definition">The EXPERIMENT_DEFINITION node, with an LTECH node</param>
    /// <returns>The experiment</returns>
    internal static Experiment Load(ConfigNode definition)
    {
        string id = "";
        definition.TryGetValue(IdValue, ref id);

        Experiment experiment = new(id);
        definition.TryGetValue(BiomeMaskValue, ref experiment.BiomeMask);
        definition.TryGetValue(SituationMaskValue, ref experiment.SituationMask);

        ConfigNode node = definition.GetNode(LTechNode);

        node.TryGetValue(GroupValue, ref experiment.Group);
        node.TryGetValue(LabelValue, ref experiment.Label);
        node.TryGetValue(TooltipValue, ref experiment.Tooltip);
        node.TryGetValue(ResourceUsedValue, ref experiment.NeededResourceName);
        node.TryGetValue(ResourceAmtRequiredValue, ref experiment.ResourceAmtRequired);
        node.TryGetValue(XmitDataScalarValue, ref experiment.XmitDataScalar);
        node.TryGetValue(ResourceUsageRateValue, ref experiment._usageRate);
        node.TryGetValue(EcRequiredValue, ref experiment.EcRequired);
        node.TryGetValue(RadiationDoseValue, ref experiment.RadiationDose);
        node.TryGetValue(ParallelValue, ref experiment.Parallel);
        node.TryGetValue(HomeDaysValue, ref experiment._homeDays);

        // The cfg holds localization keys; KSP does not translate custom nodes by itself
        experiment.Group = Localizer.Format(experiment.Group);
        experiment.Label = Localizer.Format(experiment.Label);
        experiment.Tooltip = Localizer.Format(experiment.Tooltip);

        return experiment;
    }

    /// <summary>
    /// How long a day of the home world is, compared with Kerbin's 6 hours. Asked each time: the definitions load before the planets do.
    /// </summary>
    /// <returns>1 for days of 6 hours or less, at most 4: days of 24 hours or more</returns>
    private static double DayFactor()
    {
        CelestialBody home = FlightGlobals.fetch == null ? null : FlightGlobals.GetHomeBody();

        // A planet that turns the other way has a negative day
        return home == null ? 1 : Math.Max(1, Math.Min(MaxDayFactor, Math.Abs(home.solarDayLength) / KerbinDay));
    }
}