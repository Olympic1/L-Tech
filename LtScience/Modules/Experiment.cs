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

namespace LtScience.Modules;

/// <summary>
/// Definition of one Skylab experiment, read from the LTECH node inside an EXPERIMENT_DEFINITION (see Resources/Skylab_ScienceDefs.cfg): which resource it uses, how much and how fast.
/// </summary>
public class Experiment
{
    internal uint biomeMask;
    internal string label;
    internal string name;
    internal string neededResourceName;
    internal double resourceAmtRequired;
    internal double resourceUsageRate;
    internal uint situationMask;
    internal string tooltip;
    internal float xmitDataScalar;

    public Experiment(string name, string label, string tooltip, string neededResourceName, float resourceAmtRequired, float resourceUsageRate)
    {
        Init();
        this.name = name;
        this.label = label;
        this.tooltip = tooltip;
        this.neededResourceName = neededResourceName;
        this.resourceAmtRequired = resourceAmtRequired;
        this.resourceUsageRate = resourceUsageRate;
        biomeMask = 0;
        situationMask = 0;
    }

    protected internal Experiment()
    {
        Init();
    }

    internal Experiment(string id)
    {
        Init();
        name = id;
    }

    private void Init()
    {
        name = "";
        label = "";
        tooltip = "";
        neededResourceName = "";
    }

    /// <summary>
    /// Creates the experiment <paramref name="id"/> from its LTECH config node.
    /// </summary>
    /// <param name="id"></param>
    /// <param name="node"></param>
    public Experiment Load(string id, ConfigNode node)
    {
        var experiment = new Experiment(id);

        node.TryGetValue("label", ref experiment.label);
        node.TryGetValue("tooltip", ref experiment.tooltip);
        node.TryGetValue("resourceUsed", ref experiment.neededResourceName);
        node.TryGetValue("resourceAmtRequired", ref experiment.resourceAmtRequired);
        node.TryGetValue("xmitDataScalar", ref experiment.xmitDataScalar);
        node.TryGetValue("resourceUsageRate", ref experiment.resourceUsageRate);

        // The cfg holds localization keys; KSP does not translate custom nodes by itself
        experiment.label = Localizer.Format(experiment.label);
        experiment.tooltip = Localizer.Format(experiment.tooltip);

        return experiment;
    }
}
