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

namespace LtScience.CareerContracts.StoryContracts;

/// <summary>
/// What a chapter of a story asks for
/// </summary>
internal enum StoryGoal
{
    /// <summary>
    /// Listen to a planet or moon from afar
    /// </summary>
    Radio,

    /// <summary>
    /// Take a picture of a planet or moon
    /// </summary>
    Picture,

    /// <summary>
    /// Measure the radiation in space near a planet or moon
    /// </summary>
    Radiation,

    /// <summary>
    /// Take a picture of one given anomaly
    /// </summary>
    Anomaly,

    /// <summary>
    /// Finish an experiment in a Skylab in space, around any planet or moon
    /// </summary>
    Skylab
}