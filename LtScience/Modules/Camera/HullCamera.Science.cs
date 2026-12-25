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
using System.Globalization;
using System.Linq;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;

namespace LtScience.Modules.Camera;

/// <remarks>
/// What is in the picture (anomalies, landscapes, bodies, surveys) and the science it gives
/// </remarks>
internal partial class HullCamera
{
    /// <summary>
    /// Start of the names of the texts with the names of the anomalies; the rest is their internal name
    /// </summary>
    private const string AnomalyNamePrefix = "#autoLOC_LTech_Anomaly_";

    /// <summary>
    /// The nearest anomaly when it is within photo range (2.5 km) and inside the camera's view; also its distance and how well it is aimed at
    /// (0 at the edge of the view, 1 dead centre)
    /// </summary>
    /// <param name="anomaly">Gets the nearest anomaly, or null</param>
    /// <param name="nearest">Gets its distance in m</param>
    /// <param name="aim">Gets how well it is aimed at</param>
    /// <returns>True when it is in view and near enough</returns>
    private bool AnomalyInView(out PQSSurfaceObject anomaly, out double nearest, out double aim)
    {
        aim = 0;
        GetClosestAnomaly(vessel.mainBody.pqsSurfaceObjects, out nearest, out anomaly);

        if (anomaly == null || nearest >= 2500)
            return false;

        View(out Vector3d eye, out Vector3d look);
        Vector3d toAnomaly = ((Vector3d)anomaly.transform.position - eye).normalized;

        // Inside the field of view: half of it to each side
        double halfView = CameraFoV / 2.0;
        double angle = Vector3d.Angle(look, toAnomaly);
        aim = 1.0 - angle / halfView;

        return angle < halfView;
    }

    /// <summary>
    /// While looking through the camera: a message when an anomaly comes into view, without saying what or where it is (finding it is the radio's job)
    /// </summary>
    private void CheckAnomalyInView()
    {
        if (Time.realtimeSinceStartup < _nextViewCheck)
            return;

        _nextViewCheck = Time.realtimeSinceStartup + 1f;

        if (!AnomalyInView(out PQSSurfaceObject anomaly, out _, out _))
        {
            _anomalyShown = null;
            return;
        }

        if (anomaly == _anomalyShown)
            return;

        _anomalyShown = anomaly;
        Log.Debug("Anomaly in view: " + vessel.mainBody.name + "-" + anomaly.SurfaceObjectName);
        Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_009"));
    }

    /// <summary>
    /// The anomaly's localized name: from the game itself (ground stations and launch sites), else ours ("Whale Skeleton"),
    /// or its internal name when neither has one (planet packs)
    /// </summary>
    /// <param name="anomaly">The anomaly</param>
    /// <returns>Its name for the player</returns>
    private static string DisplayName(PQSSurfaceObject anomaly)
    {
        string name = anomaly.DisplaySurfaceObjectName;

        if (!string.IsNullOrEmpty(name))
            return Localizer.Format(name);

        string tag = AnomalyNamePrefix + anomaly.SurfaceObjectName;

        return Localizer.TryGetStringByTag(tag, out _) ? Localizer.Format(tag) : anomaly.SurfaceObjectName;
    }

    /// <summary>
    /// The nearest anomaly of the body to the camera and its distance in m; null and infinity on a body without any
    /// </summary>
    /// <param name="anomalies">The anomalies of the body, or null</param>
    /// <param name="nearest">Gets the distance in m</param>
    /// <param name="anomaly">Gets the nearest anomaly</param>
    private void GetClosestAnomaly(PQSSurfaceObject[] anomalies, out double nearest, out PQSSurfaceObject anomaly)
    {
        nearest = double.PositiveInfinity;
        anomaly = null;

        // Bodies without a surface (Jool) have no surface objects at all
        if (anomalies == null)
            return;

        foreach (PQSSurfaceObject anom in anomalies)
        {
            double dist = Vector3d.Distance(anom.transform.position, FlightGlobals.ship_position);

            if (dist < nearest)
            {
                nearest = dist;
                anomaly = anom;
            }
        }
    }

    /// <summary>
    /// Where the camera looks: cameraPosition and cameraForward are local to the camera transform; a telescope may follow its target instead
    /// </summary>
    /// <param name="eye">Gets the position of the camera</param>
    /// <param name="look">Gets the direction it looks in</param>
    private void View(out Vector3d eye, out Vector3d look)
    {
        Transform mount = cameraTransformName.Length > 0 ? part.FindModelTransform(cameraTransformName) : null;

        if (mount == null)
            mount = part.transform;

        eye = mount.TransformPoint(cameraPosition);
        look = mount.TransformDirection(cameraForward).normalized;

        if (TryTrack(eye, look, out Vector3d toTarget))
            look = toTarget;
    }

    /// <summary>
    /// Half the angle an object of this radius takes up in view, in degrees (90 when the eye is inside it)
    /// </summary>
    /// <param name="radius">The radius of the object in m</param>
    /// <param name="distance">The distance to its middle in m</param>
    /// <returns>The angle in degrees</returns>
    private static double AngularRadius(double radius, double distance)
    {
        return distance <= radius ? 90.0 : Math.Asin(radius / distance) * Mathf.Rad2Deg;
    }

    /// <summary>
    /// How much of an object is in the frame: 1 when all of it is (or it fills the frame), down to 0 when it leaves the frame
    /// </summary>
    /// <param name="radius">The angular radius of the object in degrees</param>
    /// <param name="offCenter">The angle between its middle and the middle of the frame in degrees</param>
    /// <param name="halfView">Half the angle of view in degrees</param>
    /// <returns>The part of it in the frame, 0 to 1</returns>
    private static double Framing(double radius, double offCenter, double halfView)
    {
        return UtilMath.Clamp01((halfView + radius - offCenter) / (2.0 * Math.Min(radius, halfView)));
    }

    /// <summary>
    /// How big an object is in the frame: 1 when it fills half the frame or more
    /// </summary>
    /// <param name="radius">The angular radius of the object in degrees</param>
    /// <param name="halfView">Half the angle of view in degrees</param>
    /// <returns>The size, 0 to 1</returns>
    private static double Size(double radius, double halfView)
    {
        return Math.Min(1.0, 2.0 * radius / halfView);
    }

    /// <summary>
    /// The film in the camera makes a multispectral survey
    /// </summary>
    private bool IsSurvey => usesFilm && surveyFilm.Length > 0 && film == surveyFilm;

    /// <summary>
    /// A multispectral survey on infrared film: from a low orbit or flying high, of the ground in the middle of the picture (its biome),
    /// as good as the sun is high there, like a landscape. Nothing else counts on this film.
    /// </summary>
    /// <param name="home">The body the vessel is at</param>
    /// <param name="situation">The situation of the vessel</param>
    /// <returns>The picture; without an experiment, its message says why</returns>
    private PhotoShot Survey(CelestialBody home, ExperimentSituations situation)
    {
        ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(specialExperimentName + "survey");
        string bodyName = home.displayName.LocalizeRemoveGender();
        PhotoShot shot = new() { Situation = situation, Name = bodyName };

        if (exp == null || !exp.IsAvailableWhile(situation, home))
        {
            shot.Message = Localizer.Format("#autoLOC_LTech_Hullcam_SurveyWhere");
            return shot;
        }

        View(out Vector3d eye, out Vector3d look);

        if (!HitsBody(home, eye, look, out Vector3d spot))
        {
            shot.Message = Localizer.Format("#autoLOC_LTech_Hullcam_SurveyAim");
            return shot;
        }

        CelestialBody sun = Planetarium.fetch.Sun;
        double sunHeight = Vector3d.Dot((spot - home.position).normalized, (sun.position - spot).normalized);
        shot.Composition = (float)UtilMath.Clamp01(sunHeight / FullLightSin);

        if (shot.Composition < MinComposition)
        {
            shot.Message = Localizer.Format("#autoLOC_LTech_Hullcam_SurveyDark");
            return shot;
        }

        shot.Exp = exp;

        if (exp.BiomeIsRelevantWhile(situation))
        {
            shot.Biome = ScienceUtil.GetExperimentBiome(home, home.GetLatitude(spot), home.GetLongitude(spot));
            shot.DisplayBiome = ScienceUtil.GetBiomedisplayName(home, shot.Biome);
            shot.Name = Localizer.Format("#autoLOC_LTech_Photo_SurfaceName", bodyName, shot.DisplayBiome);
        }

        return shot;
    }

    /// <summary>
    /// What the picture shows, in this order: an anomaly in view, a landscape (the frame all on the body the vessel is at), the body in view with the best composition, a vessel in view (only a score).
    /// The value comes from the picture alone, never from the camera.
    /// </summary>
    /// <returns>The picture and its score</returns>
    private PhotoShot Compose()
    {
        CelestialBody home = vessel.mainBody;
        ExperimentSituations situation = ScienceUtil.GetExperimentSituation(vessel);

        if (IsSurvey)
            return Survey(home, situation);

        if (AnomalyInView(out PQSSurfaceObject anomaly, out double nearest, out double aim))
        {
            string expId = specialExperimentName + home.name + "-" + anomaly.SurfaceObjectName;
            ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(expId);

            if (exp == null)
            {
                // Without a photo-<body>-<anomaly> definition the picture still gives science, but no own result text
                Log.Warning("No photo experiment defined for anomaly " + expId + ", using " + experimentID);
                exp = ResearchAndDevelopment.GetExperiment(experimentID);
            }

            string anomalyName = DisplayName(anomaly);
            Log.Debug("Anomaly in the picture: " + expId + ", " + nearest.ToString("0", CultureInfo.InvariantCulture) + " m, aim " + aim.ToString("0.00", CultureInfo.InvariantCulture));

            // Close by and well aimed gives the full value, at least a tenth of it
            return new PhotoShot { Exp = exp, Situation = situation, AnomalyName = anomalyName, Anomaly = anomaly.SurfaceObjectName, Name = anomalyName, Composition = Math.Max(0.1f, (float)((2500.0 - nearest) / 2500.0 * aim)) };
        }

        View(out Vector3d eye, out Vector3d look);
        double halfView = CameraFoV / 2.0;
        CelestialBody sun = Planetarium.fetch.Sun;

        // A landscape: the frame falls all on the body below, lit by the sun above the spot in the middle
        if (2.0 * AngularRadius(home.Radius, (home.position - eye).magnitude) >= CameraFoV && HitsBody(home, eye, look, out Vector3d spot))
        {
            ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(specialExperimentName + "surface");
            PhotoShot shot = new() { Exp = exp, Situation = situation, Name = home.displayName.LocalizeRemoveGender() };

            if (exp != null && exp.BiomeIsRelevantWhile(situation))
            {
                shot.Biome = ScienceUtil.GetExperimentBiome(home, home.GetLatitude(spot), home.GetLongitude(spot));
                shot.DisplayBiome = ScienceUtil.GetBiomedisplayName(home, shot.Biome);
                shot.Name = Localizer.Format("#autoLOC_LTech_Photo_SurfaceName", shot.Name, shot.DisplayBiome);
            }

            double sunHeight = Vector3d.Dot((spot - home.position).normalized, (sun.position - spot).normalized);
            shot.Composition = (float)UtilMath.Clamp01(sunHeight / FullLightSin);

            return shot;
        }

        PhotoShot best = null;
        float minBody = IsTelescope ? MinTelescopeComposition : MinComposition;

        // A celestial body: size x framing x the lit part seen from here (full 1, half 0.5, new 0)
        foreach (CelestialBody target in FlightGlobals.Bodies)
        {
            Vector3d to = target.position - eye;
            double distance = to.magnitude;

            if (target.isStar || distance <= target.Radius)
                continue;

            double radius = AngularRadius(target.Radius, distance);
            double offCenter = Vector3d.Angle(look, to);

            if (offCenter - radius >= halfView || Hidden(target, eye, to, distance))
                continue;

            double phase = Vector3d.Angle(sun.position - target.position, eye - target.position) * Mathf.Deg2Rad;
            float composition = (float)(Size(radius, halfView) * Framing(radius, offCenter, halfView) * (1.0 + Math.Cos(phase)) / 2.0);

            if (composition < minBody || (best != null && composition <= best.Composition))
                continue;

            string bodyName = target.displayName.LocalizeRemoveGender();

            if (target != home)
                bodyName = Localizer.Format("#autoLOC_LTech_Photo_BodyName", bodyName, home.displayName.LocalizeRemoveGender());

            best = new PhotoShot { Exp = PhotoExperiments.ForBody(target), Body = target, Situation = situation, Name = bodyName, Composition = composition };
        }

        if (best != null)
            return best;

        // A vessel: only a score. Size x framing, in the dark nothing.
        foreach (Vessel other in FlightGlobals.VesselsLoaded)
        {
            float composition = VesselComposition(other, eye, look, halfView);

            if (composition >= MinComposition && (best == null || composition > best.Composition))
                best = new PhotoShot { Situation = situation, Name = other.GetDisplayName(), Composition = composition };
        }

        return best ?? new PhotoShot { Situation = situation, Name = Localizer.Format("#autoLOC_LTech_Hullcam_008") };
    }

    /// <summary>
    /// How good a vessel is in the picture: size x framing, 0 when it is this vessel, in the dark or out of view
    /// </summary>
    /// <param name="other">The vessel in the picture</param>
    /// <param name="eye">The position of the camera</param>
    /// <param name="look">The direction it looks in</param>
    /// <param name="halfView">Half the angle of view in degrees</param>
    /// <returns>The score, 0 to 1</returns>
    private float VesselComposition(Vessel other, Vector3d eye, Vector3d look, double halfView)
    {
        if (other == vessel || !other.directSunlight)
            return 0f;

        Vector3d to = other.CoMD - eye;
        double distance = to.magnitude;
        double radius = Math.Atan(Math.Max(other.vesselSize.x, Math.Max(other.vesselSize.y, other.vesselSize.z)) / 2.0 / Math.Max(distance, 0.1)) * Mathf.Rad2Deg;
        double offCenter = Vector3d.Angle(look, to);

        return offCenter - radius >= halfView ? 0f : (float)(Size(radius, halfView) * Framing(radius, offCenter, halfView));
    }

    /// <summary>
    /// What only the photo contracts look at: where the camera is, and the best vessel in orbit in the picture, whatever is behind it.
    /// Only real vessels count (no debris, asteroids, flags or Kerbals). A survey on infrared film is no picture for a contract.
    /// </summary>
    /// <param name="shot">The picture just taken</param>
    private void AddContractSubjects(PhotoShot shot)
    {
        shot.Home = vessel.mainBody;

        if (IsSurvey)
            return;

        View(out Vector3d eye, out Vector3d look);

        foreach (Vessel other in FlightGlobals.VesselsLoaded)
        {
            if (other.situation == Vessel.Situations.ORBITING && other.vesselType is VesselType.Probe or VesselType.Relay or VesselType.Rover or VesselType.Lander or VesselType.Ship or VesselType.Plane or VesselType.Station or VesselType.Base)
                shot.OrbiterComposition = Math.Max(shot.OrbiterComposition, VesselComposition(other, eye, look, CameraFoV / 2.0));
        }
    }

    /// <summary>
    /// Where the line of sight hits the body (as a sphere at sea level), if it does
    /// </summary>
    /// <param name="body">The planet or moon</param>
    /// <param name="eye">The position of the camera</param>
    /// <param name="look">The direction it looks in</param>
    /// <param name="spot">Gets the point it hits</param>
    /// <returns>True when it hits the body</returns>
    private static bool HitsBody(CelestialBody body, Vector3d eye, Vector3d look, out Vector3d spot)
    {
        spot = Vector3d.zero;
        // The distance t along the line where it crosses the sphere: t² + 2bt + c = 0
        Vector3d fromCenter = eye - body.position;
        double b = Vector3d.Dot(fromCenter, look);
        double c = fromCenter.sqrMagnitude - body.Radius * body.Radius;
        double disc = b * b - c;

        if (disc < 0)
            return false;

        // Outside the sphere the near side, inside it (below sea level) the far side
        double t = c > 0 ? -b - Math.Sqrt(disc) : -b + Math.Sqrt(disc);

        if (t < 0)
            return false;

        spot = eye + look * t;

        return true;
    }

    /// <summary>
    /// Whether a nearer body covers the middle of the target
    /// </summary>
    /// <param name="target">The planet or moon to look at</param>
    /// <param name="eye">The position of the camera</param>
    /// <param name="to">The vector from the camera to the middle of the target</param>
    /// <param name="distance">The distance to the middle of the target in m</param>
    /// <returns>True when it is hidden</returns>
    private static bool Hidden(CelestialBody target, Vector3d eye, Vector3d to, double distance)
    {
        foreach (CelestialBody other in FlightGlobals.Bodies)
        {
            if (other == target)
                continue;

            Vector3d toOther = other.position - eye;
            double otherDistance = toOther.magnitude;

            if (otherDistance < distance && Vector3d.Angle(to, toOther) < AngularRadius(other.Radius, otherDistance))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Turns the picture into science.
    /// The best picture of a subject pays the difference: a picture gives only what it adds to the science already earned on the subject and to a better picture of it still in this camera; a better one replaces that picture.
    /// </summary>
    private void DoExperiment()
    {
        PhotoShot shot = _shot;
        _shot = null;

        if (shot == null)
            return;

        // The photo contracts judge every picture, also one that gives no science anymore
        PictureTaken?.Invoke(shot);

        if (shot.Message != null)
        {
            Utils.DisplayScreenMsg(shot.Message);
            return;
        }

        if (shot.Exp == null)
        {
            Utils.DisplayScreenMsg(shot.Composition > 0 ? Localizer.Format("#autoLOC_LTech_Hullcam_012", shot.Name, shot.Score) : Localizer.Format("#autoLOC_LTech_Hullcam_013"));
            return;
        }

        CelestialBody body = vessel.mainBody;
        ScienceSubject subject = ResearchAndDevelopment.GetExperimentSubject(shot.Exp, shot.Situation, body, shot.Biome, shot.DisplayBiome);

        // The anomaly's own name instead of "Photo" at the start of the title
        if (shot.AnomalyName != null && subject.title.StartsWith(shot.Exp.experimentTitle, StringComparison.Ordinal))
            subject.title = shot.AnomalyName + subject.title.Substring(shot.Exp.experimentTitle.Length);

        // Science the subject reaches with this picture, and what it already has (earned, or waiting in this camera)
        float reach = shot.Composition * subject.scienceCap;
        ScienceData kept = StoredData.FirstOrDefault(d => d.subjectID == subject.id);
        float have = subject.science + (kept == null ? 0f : ResearchAndDevelopment.GetScienceValue(kept.dataAmount, subject));

        // Data that stock values at exactly reach - earned: data x reference value x scientific value, below the cap
        float perData = ResearchAndDevelopment.GetReferenceDataValue(1f, subject) * subject.scientificValue;
        Log.Debug("Picture: " + subject.id + ", composition " + shot.Composition.ToString("0.##", CultureInfo.InvariantCulture) + ", reach " + reach.ToString("0.##", CultureInfo.InvariantCulture) + ", have " + have.ToString("0.##", CultureInfo.InvariantCulture));

        if (reach <= have || perData <= 0)
        {
            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_011", shot.Name, shot.Score));
            return;
        }

        if (kept != null)
            StoredData.Remove(kept);

        ScienceData data = new((reach - subject.science) / perData, xmitDataScalar, 0, subject.id, subject.title, false, part.flightID);
        StoredData.Add(data);
        UpdateEvents();

        float value = ResearchAndDevelopment.GetScienceValue(data.dataAmount, subject);
        Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_001", shot.Name, shot.Score, value.ToString("0.#", CultureInfo.CurrentCulture)));
        ShowResult(data);
    }
}