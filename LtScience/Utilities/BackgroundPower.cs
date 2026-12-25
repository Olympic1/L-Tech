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

namespace LtScience.Utilities;

/// <summary>
/// ElectricCharge for the experiments on one unloaded vessel, during one background update. KSP makes no power there, so this estimates what the
/// solar panels and generators (RTGs) made since the last update; what they cannot deliver comes from the batteries. A surplus does not charge the batteries.
/// </summary>
/// <param name="vessel">The unloaded vessel</param>
internal class BackgroundPower(Vessel vessel)
{
    /// <summary>
    /// The average sunlight on a panel that does not turn to the sun, as for a stock spherical panel
    /// </summary>
    private const double FixedPanel = 0.25;

    /// <summary>
    /// ElectricCharge per second the vessel makes
    /// </summary>
    private readonly double _rate = ProductionRate(vessel);

    /// <summary>
    /// The experiments of a vessel share what it makes
    /// </summary>
    private double _used;

    /// <summary>
    /// The charge an experiment can use for a time span
    /// </summary>
    /// <param name="lab">The Skylab: it also uses its own battery when the flow is off</param>
    /// <param name="deltaTime">The time span in seconds</param>
    /// <returns>The amount of ElectricCharge; infinity with the Infinite Electricity cheat</returns>
    internal double Available(ProtoPartSnapshot lab, double deltaTime)
    {
        if (Utils.IsFreeResource(Utils.EC))
            return double.PositiveInfinity;

        double available = Produced(deltaTime);

        foreach (ProtoPartSnapshot pps in vessel.protoVessel.protoPartSnapshots)
        {
            foreach (ProtoPartResourceSnapshot resource in pps.resources)
            {
                if (resource.resourceName == Utils.EC && (resource.flowState || pps == lab))
                    available += resource.amount;
            }
        }

        return available;
    }

    /// <summary>
    /// Uses charge: first what was made, then the batteries, the one of the Skylab first
    /// </summary>
    /// <param name="lab">The Skylab that uses it</param>
    /// <param name="deltaTime">The time span in seconds</param>
    /// <param name="amount">The amount to use</param>
    internal void Take(ProtoPartSnapshot lab, double deltaTime, double amount)
    {
        if (Utils.IsFreeResource(Utils.EC))
            return;

        double produced = Math.Min(amount, Produced(deltaTime));
        _used += produced;
        Addon.DrainVessel(vessel, lab, Utils.EC, amount - produced);
    }

    /// <summary>
    /// What the vessel made in a time span and no experiment has used yet
    /// </summary>
    /// <param name="deltaTime">The time span in seconds</param>
    /// <returns>The amount of ElectricCharge</returns>
    private double Produced(double deltaTime)
    {
        return Math.Max(0, _rate * deltaTime - _used);
    }

    /// <summary>
    /// The average ElectricCharge per second from the solar panels that are out and the running generators, according to the saved vessel.
    /// Only what makes nothing but charge and uses nothing: fuel cells and the like do not run in the background.
    /// </summary>
    /// <param name="vessel">The vessel; when it is loaded, as it was saved last</param>
    /// <returns>The ElectricCharge per second</returns>
    internal static double ProductionRate(Vessel vessel)
    {
        if (vessel.protoVessel == null)
            return 0;

        double solar = 0;
        double generators = 0;

        foreach (ProtoPartSnapshot pps in vessel.protoVessel.protoPartSnapshots)
        {
            Part prefab = pps.partInfo?.partPrefab;

            if (prefab == null)
                continue;

            // The saved modules are in the order of the part's own modules
            for (int i = 0; i < pps.modules.Count && i < prefab.Modules.Count; i++)
            {
                PartModule module = prefab.Modules[i];
                ConfigNode saved = pps.modules[i].moduleValues;

                if (pps.modules[i].moduleName != module.moduleName)
                    continue;

                if (module is ModuleDeployableSolarPanel panel)
                {
                    if (panel.resourceName == Utils.EC && saved.GetValue("deployState") == nameof(ModuleDeployablePart.DeployState.EXTENDED))
                        solar += panel.chargeRate * (panel.isTracking ? 1 : FixedPanel);
                }
                else if (module is ModuleGenerator generator)
                {
                    bool active = generator.isAlwaysActive || (bool.TryParse(saved.GetValue("generatorIsActive"), out bool on) && on);

                    if (active && generator.resHandler.inputResources.Count == 0 && generator.resHandler.outputResources.Count == 1 && generator.resHandler.outputResources[0].name == Utils.EC)
                        generators += generator.resHandler.outputResources[0].rate;
                }
            }
        }

        return generators + (solar > 0 ? solar * Sunlight(vessel) : 0);
    }

    /// <summary>
    /// The average sunlight compared with the home world: weaker farther from the sun, and none in the shadow of the planet or moon
    /// </summary>
    /// <param name="vessel">The vessel</param>
    /// <returns>The strength, 1 for full sunlight at the home world</returns>
    private static double Sunlight(Vessel vessel)
    {
        CelestialBody sun = Planetarium.fetch.Sun;
        CelestialBody body = vessel.mainBody;
        double distance = body == sun ? vessel.orbit.radius : (body.position - sun.position).magnitude;

        // The home world, or the planet it is a moon of
        CelestialBody home = Planetarium.fetch.Home;

        while (home.referenceBody != null && home.referenceBody != home && home.referenceBody != sun)
            home = home.referenceBody;

        if (distance <= 0 || home.orbit == null)
            return 0;

        double strength = home.orbit.semiMajorAxis / distance;
        strength *= strength;

        if (body == sun)
            return strength;

        // Day and night
        if (vessel.LandedOrSplashed)
            return strength * 0.5;

        // The part of a circular orbit behind the body; an escaping vessel (negative axis) is mostly in the sun
        double axis = vessel.orbit.semiMajorAxis;

        return axis > body.Radius ? strength * (1 - Math.Asin(body.Radius / axis) / Math.PI) : axis > 0 ? strength * 0.5 : strength;
    }
}