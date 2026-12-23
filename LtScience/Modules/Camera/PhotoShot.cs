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

using UnityEngine;

namespace LtScience.Modules.Camera;

/// <summary>
/// The subject of a camera picture and how good the picture is (composition 0 to 1). Without an experiment it gives no science, only a score.
/// </summary>
internal sealed class PhotoShot
{
    public ScienceExperiment Exp;
    public ExperimentSituations Situation;
    public string Biome = string.Empty;
    public string DisplayBiome = string.Empty;
    public string AnomalyName;
    public string Name;
    public float Composition;

    // For the photo contracts: the planet or moon the picture shows, the internal name of the anomaly, where the camera is,
    // and how good the best vessel in orbit in the picture is (also when the picture itself counts as something else)
    public CelestialBody Body;
    public string Anomaly;
    public CelestialBody Home;
    public float OrbiterComposition;

    // Why the picture gives no science, shown instead of the usual message (a survey in the wrong place)
    public string Message;

    public int Score => Mathf.RoundToInt(Composition * 100f);
    public int OrbiterScore => Mathf.RoundToInt(OrbiterComposition * 100f);
}