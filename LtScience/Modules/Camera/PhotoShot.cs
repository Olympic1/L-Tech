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
    /// <summary>
    /// The experiment the picture gives science for, or null
    /// </summary>
    public ScienceExperiment Exp;

    /// <summary>
    /// The situation of the vessel with the camera
    /// </summary>
    public ExperimentSituations Situation;

    /// <summary>
    /// The biome in the picture, empty when it does not matter
    /// </summary>
    public string Biome = string.Empty;

    /// <summary>
    /// The localized name of the biome
    /// </summary>
    public string DisplayBiome = string.Empty;

    /// <summary>
    /// The localized name of the anomaly the science is for, or null
    /// </summary>
    public string AnomalyName;

    /// <summary>
    /// What the picture shows, for the player and the file name
    /// </summary>
    public string Name;

    /// <summary>
    /// How good the picture is, 0 to 1
    /// </summary>
    public float Composition;

    /// <summary>
    /// For the photo contracts: the planet or moon the picture shows, or null
    /// </summary>
    public CelestialBody Body;

    /// <summary>
    /// For the photo contracts: the internal name of the anomaly, or null
    /// </summary>
    public string Anomaly;

    /// <summary>
    /// For the photo contracts: the body the camera is at
    /// </summary>
    public CelestialBody Home;

    /// <summary>
    /// For the photo contracts: how good the best vessel in orbit in the picture is, 0 to 1 (also when the picture itself counts as something else)
    /// </summary>
    public float OrbiterComposition;

    /// <summary>
    /// Why the picture gives no science, shown instead of the usual message (a survey in the wrong place); else null
    /// </summary>
    public string Message;

    /// <summary>
    /// The composition as the player sees it, 0 to 100
    /// </summary>
    public int Score => Mathf.RoundToInt(Composition * 100f);

    /// <summary>
    /// The composition of the best vessel in orbit, 0 to 100
    /// </summary>
    public int OrbiterScore => Mathf.RoundToInt(OrbiterComposition * 100f);
}