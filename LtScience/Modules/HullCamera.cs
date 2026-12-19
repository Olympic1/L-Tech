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
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Experimental.Rendering;

namespace LtScience.Modules;

/// <summary>
/// External camera part: switches the flight camera to the part's view, takes a screenshot as a science experiment (its subject and composition give the value), and tells you when an anomaly is in view.
/// The pictures are stored in the part, like a science container: as many as you take.
/// </summary>
internal class HullCamera : PartModule, IScienceDataContainer, IPartCostModifier, IPartMassModifier
{
    #region Properties

    private const string SCIENCE_DATA = "ScienceData";

    // Camera placement relative to the part (from the part cfg)
    [KSPField]
    public Vector3 cameraPosition = Vector3.zero;

    [KSPField]
    public Vector3 cameraForward = Vector3.forward;

    [KSPField]
    public Vector3 cameraUp = Vector3.up;

    [KSPField]
    public string cameraTransformName = string.Empty;

    // Each picture uses 1 film (CameraFilm, or the chosen film) from this part
    [KSPField(isPersistant = false)]
    public bool usesFilm = false;

    // Share of the science value a transmission gives: 0 for film, which only gives science when it comes home
    [KSPField]
    public float xmitDataScalar = 1f;

    // Prefix of the experiment id; the subject (space or anomaly) is appended
    [KSPField]
    public string specialExperimentName = "photo-";

    // Experiment for an anomaly without a photo experiment of its own (planet packs)
    [KSPField]
    public string experimentID = "hullcampicture";

    private readonly List<ScienceData> _storedData = [];

    // Lenses to choose from in the editor (film camera), focal lengths in mm on a square 55 x 55 mm frame like the Hasselblad.
    // Empty: no choice, a fixed 60° view.
    [KSPField]
    public string lenses = string.Empty;

    // Lenses that need a part upgrade (PARTUPGRADE), as "focal length: upgrade name" pairs
    [KSPField]
    public string lensUpgrades = string.Empty;

    // Extra cost and mass (t) of a lens, as "focal length: value" pairs; a lens not listed adds nothing
    [KSPField]
    public string lensCosts = string.Empty;

    [KSPField]
    public string lensMasses = string.Empty;

    // The chosen lens in mm, fixed after launch
    [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Hullcam_Lens")]
    [UI_ChooseOption(scene = UI_Scene.Editor)]
    public string lens = DefaultLens;

    // Films to choose from in the editor (film camera), as "resource: pictures" pairs; the camera starts with a full magazine of the chosen one
    [KSPField]
    public string films = string.Empty;

    // Films that need a part upgrade (PARTUPGRADE), as "resource: upgrade name" pairs
    [KSPField]
    public string filmUpgrades = string.Empty;

    // The film whose pictures are a multispectral survey (photo-survey) instead of ordinary pictures, in false colors
    [KSPField]
    public string surveyFilm = string.Empty;

    // The film magazine part of each film, as "resource: part name" pairs: a Kerbal on EVA loads one into the camera and gets the old one back
    [KSPField]
    public string magazines = string.Empty;

    // The chosen film (a resource); a Kerbal on EVA can load another
    [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Hullcam_Film")]
    [UI_ChooseOption(scene = UI_Scene.Editor)]
    public string film = DefaultFilm;

    // Zoom lens (digital camera): shortest and longest focal length in mm on a 36 x 24 mm sensor, as "min, max"; empty: no zoom
    [KSPField]
    public string zoom = string.Empty;

    // The focal length in mm, set in the editor and in flight (0: the shortest)
    [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Hullcam_Zoom", guiUnits = " mm", guiFormat = "0")]
    [UI_FloatRange(minValue = 28f, maxValue = 135f, stepIncrement = 1f, scene = UI_Scene.All)]
    public float focal = 0f;

    // Electric charge each picture takes
    [KSPField]
    public float ecPerPicture = 0f;

    // Filters to choose from (digital camera), in the editor and in flight: color, bw, sepia; empty: no choice
    [KSPField]
    public string filters = string.Empty;

    [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Hullcam_Filter")]
    [UI_ChooseOption(scene = UI_Scene.All)]
    public string filter = ToneColor;

    private const string ToneColor = "color";
    private const string ToneBlackWhite = "bw";
    private const string ToneSepia = "sepia";
    private const string ToneInfrared = "ir";
    private const double SensorHalfHeight = 12.0;   // mm, half of the 24 mm sensor height
    private const float DigitalAspect = 1.5f;       // 36 x 24 mm
    private const float ZoomStep = 1.1f;            // focal length factor per notch of the mouse wheel

    private const string DefaultFilm = "CameraFilm";
    private const string BlackWhiteFilm = "CameraFilmBW";
    private const string DefaultLens = "80";
    private const double FrameHalfSize = 27.5;   // mm, half of the 55 mm film frame
    private const float FixedFoV = 60f;

    // Camera properties; static because only one camera can be looked through at a time
    private static readonly List<HullCamera> _cameras = [];
    private static HullCamera _currentCamera;
    private readonly float cameraClip = 0.01f;
    private bool ltCamActive;

    // FlightCamera properties, saved to restore the normal view afterward (only valid while _mainSaved)
    private static FlightCamera _cam;
    private static bool _mainSaved;
    private static Transform _origParent;
    private static Quaternion _origRotation = Quaternion.identity;
    private static Vector3 _origPosition = Vector3.zero;
    private static float _origFoV;
    private static float _origClip;
    private static float _origDistance;
    private static float _origPitch;
    private static float _origHeading;

    // Screenshot properties
    private static string folder;
    private string _screenshotFile = string.Empty;

    // What the picture shows, worked out when the screenshot is taken; turned into science after the shutter time
    private PhotoShot _shot;

    // Below this a body or vessel is too small, too dark or too far out of the frame to count
    private const float MinComposition = 0.05f;

    // The sun this high above a landscape lights it fully: sin 30°
    private const double FullLightSin = 0.5;

    // Film look: color saturation, black and white contrast, how much darker the corners are, grain (± of 255)
    private const float ColorSaturation = 1.25f;
    private const float BlackWhiteContrast = 1.3f;
    private const double Vignette = 0.5;
    private const double Grain = 16.0;
    private const float InfraredGain = 4f;
    private const float InfraredSaturation = 1.3f;
    private const float InfraredWater = 1.5f;

    private bool _takingPic;
    private bool _tookPic;
    private float _timer;

    // Anomaly hint while looking through the camera: checked once a second, shown once per anomaly that comes into view
    private float _nextViewCheck;

    // While looking through the camera its part menu is the only way to take a picture or go back: reopened when closed
    private float _nextMenuCheck;
    private PQSSurfaceObject _anomalyShown;

    /// <summary>
    /// The vessel whose destroy event we listen to (a part can change vessel by docking or decoupling)
    /// </summary>
    private Vessel _registeredVessel;

    #endregion

    #region Methods

    /// <summary>
    /// Screenshots go to &lt;KSP&gt;/Screenshots/LTech/
    /// </summary>
    private void Start()
    {
        folder = KSPUtil.ApplicationRootPath + "Screenshots/LTech/";
    }

    private static void SaveMainCamera()
    {
        _origParent = _cam.transform.parent;
        _origClip = Camera.main.nearClipPlane;
        _origFoV = Camera.main.fieldOfView;
        _origPosition = _cam.transform.localPosition;
        _origRotation = _cam.transform.localRotation;

        // Zoom and angle around the vessel: SetTarget would otherwise reset them (zoomed far out)
        _origDistance = _cam.Distance;
        _origPitch = _cam.camPitch;
        _origHeading = _cam.camHdg;
        _mainSaved = true;
    }

    /// <summary>
    /// Puts the flight camera back as it was and follows the active vessel again.
    /// Only when it was taken over: a picture by action group, without looking through the camera, changes nothing.
    /// </summary>
    private static void ToMainCamera()
    {
        if (_cam != null && _mainSaved)
        {
            _cam.transform.parent = _origParent;
            _cam.transform.localPosition = _origPosition;
            _cam.transform.localRotation = _origRotation;
            _cam.SetFoV(_origFoV);
            _cam.ActivateUpdate();

            if (FlightGlobals.ActiveVessel != null && HighLogic.LoadedSceneIsFlight)
                _cam.SetTarget(FlightGlobals.ActiveVessel.transform, FlightCamera.TargetMode.Vessel);

            _cam.SetDistanceImmediate(_origDistance);
            _cam.camPitch = _origPitch;
            _cam.camHdg = _origHeading;

            Camera.main?.nearClipPlane = _origClip;

            _origParent = null;
            _mainSaved = false;
        }

        ViewfinderBars.Hide();

        _currentCamera?.ltCamActive = false;
        _currentCamera = null;
    }

    private static void LeaveCamera()
    {
        if (_currentCamera == null)
            return;

        ToMainCamera();
    }

    /// <summary>
    /// Toggles looking through this camera; FixedUpdate does the actual camera move
    /// </summary>
    private void ActivateCamera()
    {
        if (part.State == PartStates.DEAD)
            return;

        if (ltCamActive)
        {
            ToMainCamera();
            return;
        }

        // Switching straight from another camera: that one stops, or both would move the flight camera
        if (_currentCamera != null && _currentCamera != this)
            _currentCamera.ltCamActive = false;

        _currentCamera = this;
        ltCamActive = true;
        _anomalyShown = null;
    }

    /// <summary>
    /// The nearest anomaly when it is within photo range (2.5 km) and inside the camera's view; also its distance and how well it is aimed at
    /// (0 at the edge of the view, 1 dead centre)
    /// </summary>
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
        Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_013"));
    }

    /// <summary>
    /// Reopens this camera's part menu when it was closed while looking through the camera (checked twice a second):
    /// without it there is no button to take a picture or to go back to the flight view
    /// </summary>
    private void KeepMenuOpen()
    {
        if (Time.realtimeSinceStartup < _nextMenuCheck)
            return;

        _nextMenuCheck = Time.realtimeSinceStartup + 0.5f;
        UIPartActionController paw = UIPartActionController.Instance;

        if (paw != null && paw.GetItem(part, false) == null)
            paw.SpawnPartActionWindow(part);
    }

    /// <summary>
    /// The anomaly's localized name ("Island Airfield"), or its internal name when it has none
    /// </summary>
    /// <param name="anomaly"></param>
    /// <returns></returns>
    private static string DisplayName(PQSSurfaceObject anomaly)
    {
        string name = anomaly.DisplaySurfaceObjectName;
        
        return string.IsNullOrEmpty(name) ? anomaly.SurfaceObjectName : Localizer.Format(name);
    }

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
    /// Where the camera looks, as set up in FixedUpdate: cameraPosition and cameraForward are local to the camera transform
    /// </summary>
    private void View(out Vector3d eye, out Vector3d look)
    {
        Transform mount = cameraTransformName.Length > 0 ? part.FindModelTransform(cameraTransformName) ?? part.transform : part.transform;
        eye = mount.TransformPoint(cameraPosition);
        look = mount.TransformDirection(cameraForward).normalized;
    }

    /// <summary>
    /// Half the angle an object of this radius takes up in view, in degrees (90 when the eye is inside it)
    /// </summary>
    private static double AngularRadius(double radius, double distance)
    {
        return distance <= radius ? 90.0 : Math.Asin(radius / distance) * Mathf.Rad2Deg;
    }

    /// <summary>
    /// How much of an object is in the frame: 1 when all of it is (or it fills the frame), down to 0 when it leaves the frame
    /// </summary>
    private static double Framing(double radius, double offCenter, double halfView)
    {
        return Clamp01((halfView + radius - offCenter) / (2.0 * Math.Min(radius, halfView)));
    }

    /// <summary>
    /// How big an object is in the frame: 1 when it fills half the frame or more
    /// </summary>
    private static double Size(double radius, double halfView)
    {
        return Math.Min(1.0, 2.0 * radius / halfView);
    }

    private static double Clamp01(double value)
    {
        return value < 0 ? 0 : value > 1 ? 1 : value;
    }

    /// <summary>
    /// The film in the camera makes a multispectral survey
    /// </summary>
    private bool IsSurvey => usesFilm && surveyFilm.Length > 0 && film == surveyFilm;

    /// <summary>
    /// A multispectral survey on infrared film: from a low orbit or flying high, of the ground in the middle of the picture (its biome),
    /// as good as the sun is high there, like a landscape. Nothing else counts on this film.
    /// </summary>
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
        shot.Composition = (float)Clamp01(sunHeight / FullLightSin);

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

            string name = DisplayName(anomaly);
            Log.Debug("Anomaly in the picture: " + expId + ", " + nearest.ToString("0") + " m, aim " + aim.ToString("0.00", CultureInfo.InvariantCulture));

            // Close by and well aimed gives the full value, at least a tenth of it
            return new PhotoShot { Exp = exp, Situation = situation, AnomalyName = name, Name = name, Composition = Math.Max(0.1f, (float)((2500.0 - nearest) / 2500.0 * aim)) };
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
            shot.Composition = (float)Clamp01(sunHeight / FullLightSin);

            return shot;
        }

        PhotoShot best = null;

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

            if (composition < MinComposition || (best != null && composition <= best.Composition))
                continue;

            string bodyName = target.displayName.LocalizeRemoveGender();

            if (target != home)
                bodyName = Localizer.Format("#autoLOC_LTech_Photo_BodyName", bodyName, home.displayName.LocalizeRemoveGender());

            best = new PhotoShot { Exp = PhotoExperiments.ForBody(target), Situation = situation, Name = bodyName, Composition = composition };
        }

        if (best != null)
            return best;

        // A vessel: only a score. Size x framing, in the dark nothing.
        foreach (Vessel other in FlightGlobals.VesselsLoaded)
        {
            if (other == vessel || !other.directSunlight)
                continue;

            Vector3d to = other.CoMD - eye;
            double distance = to.magnitude;
            double radius = Math.Atan(Math.Max(other.vesselSize.x, Math.Max(other.vesselSize.y, other.vesselSize.z)) / 2.0 / Math.Max(distance, 0.1)) * Mathf.Rad2Deg;
            double offCenter = Vector3d.Angle(look, to);

            if (offCenter - radius >= halfView)
                continue;

            float composition = (float)(Size(radius, halfView) * Framing(radius, offCenter, halfView));

            if (composition >= MinComposition && (best == null || composition > best.Composition))
                best = new PhotoShot { Situation = situation, Name = other.GetDisplayName(), Composition = composition };
        }

        return best ?? new PhotoShot { Situation = situation, Name = Localizer.Format("#autoLOC_LTech_Hullcam_012") };
    }

    /// <summary>
    /// Where the line of sight hits the body (as a sphere at sea level), if it does
    /// </summary>
    private static bool HitsBody(CelestialBody body, Vector3d eye, Vector3d look, out Vector3d spot)
    {
        spot = Vector3d.zero;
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

        if (shot.Message != null)
        {
            Utils.DisplayScreenMsg(shot.Message);
            return;
        }

        if (shot.Exp == null)
        {
            Utils.DisplayScreenMsg(shot.Composition > 0 ? Localizer.Format("#autoLOC_LTech_Hullcam_016", shot.Name, shot.Score) : Localizer.Format("#autoLOC_LTech_Hullcam_017"));
            return;
        }

        CelestialBody body = vessel.mainBody;
        ScienceSubject subject = ResearchAndDevelopment.GetExperimentSubject(shot.Exp, shot.Situation, body, shot.Biome, shot.DisplayBiome);

        // The anomaly's own name instead of "Photo" at the start of the title
        if (shot.AnomalyName != null && subject.title.StartsWith(shot.Exp.experimentTitle, StringComparison.Ordinal))
            subject.title = shot.AnomalyName + subject.title.Substring(shot.Exp.experimentTitle.Length);

        // Science the subject reaches with this picture, and what it already has (earned, or waiting in this camera)
        float reach = shot.Composition * subject.scienceCap;
        ScienceData kept = _storedData.FirstOrDefault(d => d.subjectID == subject.id);
        float have = subject.science + (kept == null ? 0f : ResearchAndDevelopment.GetScienceValue(kept.dataAmount, subject, 1f));

        // Data that stock values at exactly reach - earned: data x reference value x scientific value, below the cap
        float perData = ResearchAndDevelopment.GetReferenceDataValue(1f, subject) * subject.scientificValue;
        Log.Debug("Picture: " + subject.id + ", composition " + shot.Composition.ToString("0.##", CultureInfo.InvariantCulture) + ", reach " + reach.ToString("0.##", CultureInfo.InvariantCulture) + ", have " + have.ToString("0.##", CultureInfo.InvariantCulture));

        if (reach <= have || perData <= 0)
        {
            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_015", shot.Name, shot.Score));
            return;
        }

        if (kept != null)
            _storedData.Remove(kept);

        ScienceData data = new((reach - subject.science) / perData, xmitDataScalar, 0, subject.id, subject.title, false, part.flightID);
        _storedData.Add(data);
        UpdateEvents();

        float value = ResearchAndDevelopment.GetScienceValue(data.dataAmount, subject, 1f);
        Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_004", shot.Name, shot.Score, value.ToString("0.#", CultureInfo.InvariantCulture)));
        ShowResult(data);
    }

    /// <summary>
    /// Starts taking a picture (LateUpdate continues it), if there is film when needed
    /// </summary>
    private void BeginPic()
    {
        if (usesFilm && part.RequestResource(HasFilms ? film : DefaultFilm, 1f, ResourceFlowMode.NO_FLOW) < 1)
        {
            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_005"));
            return;
        }

        if (ecPerPicture > 0f)
        {
            double charge = part.RequestResource(PartResourceLibrary.ElectricityHashcode, (double)ecPerPicture);

            if (charge < ecPerPicture * 0.999)
            {
                part.RequestResource(PartResourceLibrary.ElectricityHashcode, -charge);
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_NoCharge", ecPerPicture.ToString("0.##", CultureInfo.InvariantCulture)));
                return;
            }
        }

        // No viewfinder bars on the screenshot
        ViewfinderBars.Hide();
        _takingPic = true;
        _tookPic = false;
        _timer = 0;
    }

    /// <summary>
    /// Saves a screenshot named after its date and subject, with the UI hidden if that setting is on
    /// </summary>
    private void TakeScreenshot()
    {
        // Whole multiple of the screen size, at least 1x
        int resolution = Math.Max(1, Mathf.RoundToInt(Settings.resolution));

        // Check if the folder exists
        if (!Directory.Exists(folder))
        {
            try
            {
                Directory.CreateDirectory(folder);
            }
            catch (Exception ex)
            {
                Log.Error($"HullCamera.TakeScreenshot. Error: {ex}");
                return;
            }
        }

        // What is in the picture, now that it is taken
        _shot = Compose();

        // Date and time first, so sorted by name the pictures stand in the order they were taken; then the subject
        string sName = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture);

        if (_shot.Composition > 0)
            sName += $" {_shot.Name}";

        sName = string.Concat(sName.Split(Path.GetInvalidFileNameChars()));
        string pngName = $"{Path.GetFullPath(folder)}{sName}.png";

        for (int n = 2; File.Exists(pngName); n++)
            pngName = $"{Path.GetFullPath(folder)}{sName} ({n}).png";

        if (Settings.hideUiOnScreenshot)
            GameEvents.onHideUI.Fire();

        _tookPic = true;
        _screenshotFile = pngName;
        Log.Debug("Screenshot: " + pngName);
        StartCoroutine(Capture(pngName, resolution, PictureAspect, usesFilm, PictureTone));
    }

    /// <summary>
    /// Color, black and white or sepia: from the film, or the filter of the digital camera
    /// </summary>
    private string PictureTone => usesFilm ? (IsSurvey ? ToneInfrared : HasFilms && film == BlackWhiteFilm ? ToneBlackWhite : ToneColor) : HasFilters ? filter : ToneColor;

    /// <summary>
    /// Width / height of the picture: square film, 3:2 for the digital camera, 0 for the whole screen
    /// </summary>
    private float PictureAspect => HasLenses ? 1f : HasZoom ? DigitalAspect : 0f;

    /// <summary>
    /// Captures the screen at the end of this frame, cut to the aspect ratio (the middle of the screen), and saves it as PNG.
    /// Black and white or sepia from the tone.
    /// Film gets its look: color a little more saturated or black and white with a little more contrast, both with a vignette and grain.
    /// Cutting, the tone and encoding run off the main thread: a large screenshot takes a while.
    /// </summary>
    private static IEnumerator Capture(string pngName, int resolution, float aspect, bool filmLook, string tone)
    {
        yield return new WaitForEndOfFrame();

        Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture(resolution);
        int width = tex.width;
        int height = tex.height;
        Color32[] pixels = tex.GetPixels32();
        Destroy(tex);

        int outWidth = aspect > 0f ? Math.Min(width, Mathf.RoundToInt(height * aspect)) : width;
        int outHeight = aspect > 0f ? Math.Min(height, Mathf.RoundToInt(width / aspect)) : height;
        int x0 = (width - outWidth) / 2;
        int y0 = (height - outHeight) / 2;

        Task.Run(() =>
        {
            try
            {
                // Opaque: the screen's alpha is not meant for the picture
                byte[] rgba = new byte[outWidth * outHeight * 4];
                System.Random random = new();
                double cx = (outWidth - 1) / 2.0;
                double cy = (outHeight - 1) / 2.0;
                double corner = cx * cx + cy * cy;

                for (int y = 0; y < outHeight; y++)
                {
                    for (int x = 0; x < outWidth; x++)
                    {
                        Color32 c = pixels[(y0 + y) * width + x0 + x];
                        float r = c.r;
                        float g = c.g;
                        float b = c.b;

                        float luma = 0.2126f * r + 0.7152f * g + 0.0722f * b;

                        if (tone == ToneBlackWhite)
                        {
                            r = g = b = filmLook ? (luma - 128f) * BlackWhiteContrast + 128f : luma;
                        }
                        else if (tone == ToneSepia)
                        {
                            float sr = 0.393f * r + 0.769f * g + 0.189f * b;
                            float sg = 0.349f * r + 0.686f * g + 0.168f * b;
                            float sb = 0.272f * r + 0.534f * g + 0.131f * b;

                            r = sr;
                            g = sg;
                            b = sb;
                        }
                        else if (tone == ToneInfrared)
                        {
                            // False colors like color infrared film: infrared to red, red to green, blue stays (haze and water).
                            // Plants reflect infrared strongly: how much greener a pixel is than red and blue stands in for it,
                            // so grass turns bright red while concrete turns blue-grey and the sky stays blue.
                            float infrared = 0.7f * luma + InfraredGain * Math.Max(0f, g - (r + b) / 2f);

                            // Water reflects no infrared: where blue is above green, it turns nearly black
                            b -= InfraredWater * Math.Max(0f, b - g);
                            g = 0.75f * r;
                            r = infrared;

                            float irLuma = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                            r = irLuma + (r - irLuma) * InfraredSaturation;
                            g = irLuma + (g - irLuma) * InfraredSaturation;
                            b = irLuma + (b - irLuma) * InfraredSaturation;
                        }
                        else if (filmLook)
                        {
                            r = luma + (r - luma) * ColorSaturation;
                            g = luma + (g - luma) * ColorSaturation;
                            b = luma + (b - luma) * ColorSaturation;
                        }

                        if (filmLook)
                        {
                            // Darker toward the corners, and the same grain on all three colors
                            double dx = x - cx;
                            double dy = y - cy;
                            float light = (float)(1.0 - Vignette * (dx * dx + dy * dy) / corner);
                            float grain = (float)((random.NextDouble() * 2.0 - 1.0) * Grain);

                            r = r * light + grain;
                            g = g * light + grain;
                            b = b * light + grain;
                        }

                        int i = (y * outWidth + x) * 4;

                        rgba[i] = ToByte(r);
                        rgba[i + 1] = ToByte(g);
                        rgba[i + 2] = ToByte(b);
                        rgba[i + 3] = 255;
                    }
                }

                File.WriteAllBytes(pngName, ImageConversion.EncodeArrayToPNG(rgba, GraphicsFormat.R8G8B8A8_UNorm, (uint)outWidth, (uint)outHeight, (uint)(outWidth * 4)));
            }
            catch (Exception ex)
            {
                Log.Error($"HullCamera.Capture. Error: {ex}");
            }
        });
    }

    private static byte ToByte(float value)
    {
        return value <= 0f ? (byte)0 : value >= 255f ? (byte)255 : (byte)(value + 0.5f);
    }

    #endregion

    #region KSP Events

    [KSPEvent(guiActive = true, guiName = "#autoLOC_LTech_Hullcam_006")]
    public void ActivateCameraEvent()
    {
        ActivateCamera();
    }

    // Own name: reusing the stock DeployExperiment / DeployAction names registers both versions (log: "already defined")
    [KSPEvent(guiActive = false, guiName = "#autoLOC_LTech_Hullcam_007")]
    public void TakePictureEvent()
    {
        BeginPic();
    }

    [KSPEvent(active = true, guiActive = false, guiName = "#autoLOC_502204")]
    public void ReviewDataEvent()
    {
        ReviewData();
    }

    /// <summary>
    /// A Kerbal on EVA takes all pictures into its own science container
    /// </summary>
    [KSPEvent(active = false, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, guiName = "#autoLOC_6004057", unfocusedRange = 2f)]
    public void EvaCollect()
    {
        ModuleScienceContainer evaCont = FlightGlobals.ActiveVessel.FindPartModulesImplementing<ModuleScienceContainer>().FirstOrDefault();

        GiveToKerbal(evaCont);
    }

    /// <summary>
    /// Gives the pictures to a Kerbal on EVA, who keeps only the best picture of each subject:
    /// a second one would pay part of the science again, and a command pod takes only one anyway
    /// </summary>
    private void GiveToKerbal(ModuleScienceContainer kerbal)
    {
        if (kerbal == null || _storedData.Count == 0)
            return;

        foreach (ScienceData data in _storedData.ToList())
        {
            ScienceData held = kerbal.GetData().FirstOrDefault(d => d.subjectID == data.subjectID);

            if (held == null)
                continue;

            // The amount says what a picture pays: the bigger one is the better picture
            if (held.dataAmount >= data.dataAmount)
            {
                DumpData(data);
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_KerbalHasBetter", data.title));
            }
            else
            {
                kerbal.DumpData(held);
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_KerbalReplaced", data.title));
            }
        }

        // StoreData calls our DumpData for each picture it takes; what it refuses stays here
        if (_storedData.Count > 0)
            kerbal.StoreData([this], false);
    }

    /// <summary>
    /// A Kerbal on EVA loads a film magazine from its inventory: one magazine loads right away, more give a choice
    /// </summary>
    [KSPEvent(active = false, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, guiName = "#autoLOC_LTech_Hullcam_ChangeFilm", unfocusedRange = 2f)]
    public void ChangeFilmEvent()
    {
        ModuleInventoryPart inventory = KerbalInventory();
        List<int> slots = MagazineSlots(inventory);

        if (slots.Count == 0)
        {
            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_NoMagazine"));
            return;
        }

        if (slots.Count == 1)
        {
            ChangeFilm(inventory, slots[0]);
            return;
        }

        List<DialogGUIBase> options = [];

        foreach (int slot in slots)
        {
            int chosen = slot;
            options.Add(new DialogGUIButton(MagazineText(inventory, slot), () => ChangeFilm(inventory, chosen), true));
        }

        options.Add(new DialogGUIButton(Localizer.Format("#autoLOC_LTech_Hullcam_Cancel"), () => { }, true));
        
        MultiOptionDialog dialog = new("LTechChangeFilm", Localizer.Format("#autoLOC_LTech_Hullcam_ChooseMagazine"), Localizer.Format("#autoLOC_LTech_Hullcam_ChangeFilm"), HighLogic.UISkin, [.. options]);
        PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dialog, false, HighLogic.UISkin);
    }

    #endregion

    #region KSP Actions

    [KSPAction("#autoLOC_LTech_Hullcam_006")]
    public void ActivateCameraAction(KSPActionParam param)
    {
        ActivateCamera();
    }

    [KSPAction("#autoLOC_LTech_Hullcam_007")]
    public void TakePictureAction(KSPActionParam param)
    {
        BeginPic();
    }

    #endregion

    #region Event Handlers

    /// <summary>
    /// Leaves the camera when the viewed vessel gets too far away, and runs the picture sequence: screenshot after 0.1 s, back to the normal camera and science after the shutter time
    /// </summary>
    public void LateUpdate()
    {
        if (vessel == null)
            return;

        Vessel active = FlightGlobals.ActiveVessel;

        if (_currentCamera != null && active != null && _currentCamera.vessel != null && _currentCamera.vessel != active)
        {
            Vector3d vesselPos = active.orbit.getRelativePositionAtUT(Planetarium.GetUniversalTime()) + active.orbit.referenceBody.position;
            Vector3d targetPos = _currentCamera.vessel.orbit.getRelativePositionAtUT(Planetarium.GetUniversalTime()) + _currentCamera.vessel.orbit.referenceBody.position;

            if (Vector3d.Distance(vesselPos, targetPos) >= 2480.0)
                LeaveCamera();
        }

        // Picture done: show the UI again, once
        if (!_takingPic && _tookPic)
        {
            _tookPic = false;

            if (Settings.hideUiOnScreenshot)
                GameEvents.onShowUI.Fire();
        }

        if (_takingPic)
        {
            _timer += Time.deltaTime;

            if (_timer > 0.1f && !_tookPic)
                TakeScreenshot();

            if (_timer > Settings.shuttertime)
            {
                // Back to the normal view, unless another camera is being looked through (picture by action group)
                if (_currentCamera == null || _currentCamera == this)
                    ToMainCamera();

                DoExperiment();
                _takingPic = false;
            }
        }
    }

    /// <summary>
    /// Zoom with the mouse wheel while looking through the camera (not over a part menu, where the wheel scrolls)
    /// </summary>
    public void Update()
    {
        if (!ltCamActive || _takingPic || _currentCamera != this || !TryZoom(out float min, out float max))
            return;

        float wheel = Input.GetAxis("Mouse ScrollWheel");

        if (wheel == 0f || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            return;

        // Up zooms in: a longer focal length; about 0.1 per notch
        focal = Mathf.Clamp(Mathf.Round(focal * Mathf.Pow(ZoomStep, wheel * 10f)), min, max);
    }

    /// <summary>
    /// Updates the part menu and, while this camera is active, keeps the flight camera attached to the part
    /// </summary>
    public void FixedUpdate()
    {
        if (vessel == null || MapView.MapIsEnabled)
            return;

        if (part.State == PartStates.DEAD)
        {
            if (ltCamActive)
                LeaveCamera();

            Events["ActivateCameraEvent"].guiActive = false;
            Events["TakePictureEvent"].guiActive = false;
            ltCamActive = false;
            CleanUp();

            return;
        }

        // The stock camera keys take you out of the camera view
        if (GameSettings.CAMERA_RESET.GetKeyDown() || GameSettings.CAMERA_NEXT.GetKeyDown())
            LeaveCamera();

        Events["ActivateCameraEvent"].guiName = ltCamActive ? Localizer.Format("#autoLOC_LTech_Hullcam_009") : Localizer.Format("#autoLOC_LTech_Hullcam_006");
        Events["TakePictureEvent"].guiActive = ltCamActive;

        if (!ltCamActive)
            return;

        if (_cam == null)
        {
            _cam = FlightCamera.fetch;

            // Just a safety check
            if (_cam == null)
                return;
        }

        if (!_mainSaved)
            SaveMainCamera();

        _cam.SetTargetNone();
        _cam.transform.parent = cameraTransformName.Length > 0 ? part.FindModelTransform(cameraTransformName) : part.transform;
        _cam.DeactivateUpdate();
        _cam.transform.localPosition = cameraPosition;
        _cam.transform.localRotation = Quaternion.LookRotation(cameraForward, cameraUp);
        _cam.SetFoV(CameraFoV);
        Camera.main.nearClipPlane = cameraClip;

        // Black bars beside the picture (square film, 3:2 digital), like a real viewfinder (not while a picture is taken)
        if (PictureAspect > 0f && !_takingPic)
            ViewfinderBars.Show(PictureAspect);

        CheckAnomalyInView();

        // Not while a picture is taken: the UI may be hidden for the screenshot
        if (!_takingPic)
            KeepMenuOpen();
    }

    /// <summary>
    /// Registers the camera and makes sure the view is restored when the part or vessel goes away
    /// </summary>
    /// <param name="state"></param>
    public override void OnStart(StartState state)
    {
        GameEvents.onGameSceneLoadRequested.Add(OnGameSceneLoadRequested);

        if (state != StartState.None && state != StartState.Editor)
        {
            if (!_cameras.Contains(this))
                _cameras.Add(this);

            _registeredVessel = vessel;
            _registeredVessel.OnJustAboutToBeDestroyed += CleanUp;
        }

        part.OnJustAboutToBeDestroyed += CleanUp;
        part.OnEditorDestroy += CleanUp;
        SetupLenses(state);
        SetupFilms(state);
        SetupZoom();
        SetupFilters();

        if (part.State == PartStates.DEAD)
        {
            Events["ActivateCameraEvent"].guiActive = false;
            Events["TakePictureEvent"].guiActive = false;
        }

        UpdateEvents();
    }

    /// <summary>
    /// The pictures, saved like stock experiment data (also what older versions saved)
    /// </summary>
    public override void OnSave(ConfigNode node)
    {
        foreach (ScienceData data in _storedData)
            data.Save(node.AddNode(SCIENCE_DATA));
    }

    public override void OnLoad(ConfigNode node)
    {
        _storedData.Clear();

        foreach (ConfigNode dataNode in node.GetNodes(SCIENCE_DATA))
            _storedData.Add(new ScienceData(dataNode));
    }

    /// <summary>
    /// Review data and Take data only when there are pictures
    /// </summary>
    private void UpdateEvents()
    {
        Events[nameof(ReviewDataEvent)].guiActive = _storedData.Count > 0;
        Events[nameof(EvaCollect)].active = _storedData.Count > 0;
    }

    private void OnGameSceneLoadRequested(GameScenes gameScene)
    {
        // The part menu canvas stays between scenes: no bars left over
        ViewfinderBars.Hide();

        if (_currentCamera != null)
        {
            _cameras.Clear();
            _currentCamera = null;
        }

        // The flight camera goes away with the scene; nothing to restore next time
        _mainSaved = false;
    }

    /// <summary>
    /// Unregisters the camera and returns to the normal view if it was being looked through
    /// </summary>
    private void CleanUp()
    {
        if (_currentCamera == this)
            LeaveCamera();

        if (_cameras.Contains(this))
        {
            _cameras.Remove(this);

            if (_cameras.Count < 1 && _mainSaved && !ltCamActive)
            {
                _currentCamera = null;
                ToMainCamera();
            }
        }
    }

    private void OnDestroy()
    {
        GameEvents.onGameSceneLoadRequested.Remove(OnGameSceneLoadRequested);
        _registeredVessel?.OnJustAboutToBeDestroyed -= CleanUp;
        CleanUp();
    }

    /// <summary>
    /// "Camera" in the part info and before the upgrade text in R&amp;D, instead of the class name "Hull Camera"
    /// </summary>
    public override string GetModuleDisplayName()
    {
        return Localizer.Format("#autoLOC_LTech_Hullcam_Module");
    }

    /// <summary>
    /// Like a stock experiment: its name in blue, then film or digital, then the lenses and films to choose from, and what a picture requires in orange
    /// </summary>
    public override string GetInfo()
    {
        string info = $"<color={XKCDColors.HexFormat.Cyan}>{Localizer.Format("#autoLOC_LTech_Camera_Experiment")}</color>\n" + (usesFilm ? Localizer.Format("#autoLOC_LTech_Hullcam_010") : Localizer.Format("#autoLOC_LTech_Hullcam_011"));

        if (HasLenses)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_Lenses", string.Join(", ", LensList().Where(l => string.IsNullOrEmpty(PairText(lensUpgrades, l)))));

        if (HasFilms)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_Films", string.Join(", ", PairKeys(films).Where(f => string.IsNullOrEmpty(PairText(filmUpgrades, f))).Select(FilmText)));

        if (TryZoom(out float min, out float max))
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_ZoomInfo", min.ToString("0", CultureInfo.InvariantCulture), max.ToString("0", CultureInfo.InvariantCulture));

        if (HasFilters)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_Filters", string.Join(", ", FilterList().Select(FilterName)));

        List<string> requires = [];

        if (usesFilm)
            requires.Add(Utils.PerPicture(Localizer.Format("#autoLOC_LTech_Hullcam_Film"), 1));

        if (ecPerPicture > 0f)
            requires.Add(Utils.PerPicture(Utils.ResourceDisplayName("ElectricCharge"), ecPerPicture));

        if (requires.Count > 0)
            info += "\n" + Utils.Requires([.. requires]);

        return info;
    }

    #endregion

    #region Zoom and filters

    private bool HasZoom => TryZoom(out _, out _);

    /// <summary>
    /// The shortest and longest focal length of the zoom lens, from "min, max"
    /// </summary>
    private bool TryZoom(out float min, out float max)
    {
        string[] range = zoom.Split(',');
        min = max = 0f;

        return range.Length == 2
            && float.TryParse(range[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out min)
            && float.TryParse(range[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out max)
            && min > 0f && max >= min;
    }

    /// <summary>
    /// The zoom slider covers the lens; a camera saved without a focal length starts at the shortest
    /// </summary>
    private void SetupZoom()
    {
        BaseField field = Fields[nameof(focal)];

        if (!TryZoom(out float min, out float max))
        {
            field.guiActive = false;
            field.guiActiveEditor = false;
            return;
        }

        focal = focal <= 0f ? min : Mathf.Clamp(focal, min, max);

        foreach (UI_Control control in new[] { field.uiControlEditor, field.uiControlFlight })
        {
            if (control is UI_FloatRange range)
            {
                range.minValue = min;
                range.maxValue = max;
            }
        }
    }

    private bool HasFilters => !string.IsNullOrEmpty(filters);

    private List<string> FilterList()
    {
        return [.. filters.Split(',').Select(f => f.Trim()).Where(f => f.Length > 0)];
    }

    private static string FilterName(string tone)
    {
        return Localizer.Format("#autoLOC_LTech_Hullcam_Filter_" + tone);
    }

    /// <summary>
    /// Fills the filter choice, in the editor and in flight
    /// </summary>
    private void SetupFilters()
    {
        BaseField field = Fields[nameof(filter)];

        if (!HasFilters)
        {
            field.guiActive = false;
            field.guiActiveEditor = false;
            return;
        }

        List<string> list = FilterList();

        if (!list.Contains(filter))
            filter = list[0];

        foreach (UI_Control control in new[] { field.uiControlEditor, field.uiControlFlight })
        {
            if (control is UI_ChooseOption choose)
            {
                choose.options = [.. list];
                choose.display = [.. list.Select(FilterName)];
            }
        }
    }

    #endregion

    #region Lenses

    private bool HasLenses => !string.IsNullOrEmpty(lenses);

    /// <summary>
    /// Vertical view in degrees: from the lens (a square frame, so the same horizontally), or the fixed view without lenses
    /// </summary>
    private float CameraFoV => HasZoom ? (float)ViewAngle(SensorHalfHeight, focal) : HasLenses && TryFocal(lens, out double lensFocal) ? (float)FieldOfView(lensFocal) : FixedFoV;

    private static double FieldOfView(double focal)
    {
        return ViewAngle(FrameHalfSize, focal);
    }

    /// <summary>
    /// Angle of view in degrees across a frame of this half size, both in mm
    /// </summary>
    private static double ViewAngle(double halfSize, double focal)
    {
        return 2.0 * Math.Atan(halfSize / focal) * 180.0 / Math.PI;
    }

    private static bool TryFocal(string text, out double focal)
    {
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out focal) && focal > 0;
    }

    private List<string> LensList()
    {
        return [.. lenses.Split(',').Select(l => l.Trim()).Where(l => l.Length > 0)];
    }

    /// <summary>
    /// The lenses this game may use: those without an upgrade, and those whose upgrade is unlocked (in R&amp;D, or always where the game has no upgrades)
    /// </summary>
    private List<string> AvailableLenses()
    {
        return [.. LensList().Where(l =>
        {
            string upgrade = PairText(lensUpgrades, l);

            return string.IsNullOrEmpty(upgrade) || PartUpgradeManager.Handler == null || PartUpgradeManager.Handler.IsUnlocked(upgrade);
        })];
    }

    /// <summary>
    /// The text for a lens from "focal length: text" pairs, empty when it is not listed
    /// </summary>
    private static string PairText(string pairs, string key)
    {
        foreach (string pair in pairs.Split(','))
        {
            string[] kv = pair.Split(':');

            if (kv.Length == 2 && kv[0].Trim() == key)
                return kv[1].Trim();
        }

        return string.Empty;
    }

    /// <summary>
    /// The value for the chosen lens from "focal length: value" pairs, 0 when it is not listed
    /// </summary>
    private float LensValue(string pairs)
    {
        return float.TryParse(PairText(pairs, lens), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : 0f;
    }

    /// <summary>
    /// Fills the lens choice in the editor ("80 mm (37.9°)"). A craft with a lens that is not available (yet) gets the standard lens.
    /// </summary>
    private void SetupLenses(StartState state)
    {
        BaseField field = Fields[nameof(lens)];

        if (!HasLenses)
        {
            field.guiActiveEditor = false;
            return;
        }

        List<string> list = AvailableLenses();

        if (state == StartState.Editor && !list.Contains(lens))
            lens = list.Contains(DefaultLens) ? DefaultLens : list[0];

        UI_ChooseOption choose = (UI_ChooseOption)field.uiControlEditor;
        choose.options = [.. list];
        choose.display = [.. list.Select(l => TryFocal(l, out double focal) ? Localizer.Format("#autoLOC_LTech_Hullcam_LensOption", l, FieldOfView(focal).ToString("0.#", CultureInfo.InvariantCulture)) : l)];
        choose.onFieldChanged = OnLensChanged;
    }

    /// <summary>
    /// Cost and mass follow the lens: let the editor recalculate them
    /// </summary>
    private void OnLensChanged(BaseField field, object oldValue)
    {
        if (HighLogic.LoadedSceneIsEditor && EditorLogic.fetch != null)
            GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
    }

    public float GetModuleCost(float defaultCost, ModifierStagingSituation sit)
    {
        return HasLenses ? LensValue(lensCosts) : 0f;
    }

    public ModifierChangeWhen GetModuleCostChangeWhen()
    {
        return ModifierChangeWhen.FIXED;
    }

    public float GetModuleMass(float defaultMass, ModifierStagingSituation sit)
    {
        return HasLenses ? LensValue(lensMasses) : 0f;
    }

    public ModifierChangeWhen GetModuleMassChangeWhen()
    {
        return ModifierChangeWhen.FIXED;
    }

    #endregion

    #region Films

    private bool HasFilms => !string.IsNullOrEmpty(films);

    private static List<string> PairKeys(string pairs)
    {
        return [.. pairs.Split(',').Select(p => p.Split(':')[0].Trim()).Where(k => k.Length > 0)];
    }

    /// <summary>
    /// The films this game may use: those without an upgrade, and those whose upgrade is unlocked (in R&amp;D, or always where the game has no upgrades)
    /// </summary>
    private List<string> AvailableFilms()
    {
        return [.. PairKeys(films).Where(f =>
        {
            string upgrade = PairText(filmUpgrades, f);

            return string.IsNullOrEmpty(upgrade) || PartUpgradeManager.Handler == null || PartUpgradeManager.Handler.IsUnlocked(upgrade);
        })];
    }

    /// <summary>
    /// Pictures in a full magazine of this film
    /// </summary>
    private double FilmShots(string resource)
    {
        return double.TryParse(PairText(films, resource), NumberStyles.Float, CultureInfo.InvariantCulture, out double shots) ? shots : 0;
    }

    /// <summary>
    /// "Color Film (24)": the film's name and its pictures
    /// </summary>
    private string FilmText(string resource)
    {
        PartResourceDefinition definition = PartResourceLibrary.Instance?.GetDefinition(resource);

        return Localizer.Format("#autoLOC_LTech_Hullcam_FilmOption", definition?.displayName ?? resource, FilmShots(resource).ToString("0", CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Fills the film choice in the editor and loads a full magazine of the chosen film
    /// </summary>
    private void SetupFilms(StartState state)
    {
        BaseField field = Fields[nameof(film)];

        if (!HasFilms)
        {
            field.guiActiveEditor = false;
            return;
        }

        // In the editor only the films this game may use; after launch whatever a Kerbal loaded
        List<string> list = state == StartState.Editor ? AvailableFilms() : PairKeys(films);

        if (!list.Contains(film))
            film = list.Contains(DefaultFilm) ? DefaultFilm : list[0];

        UI_ChooseOption choose = (UI_ChooseOption)field.uiControlEditor;
        choose.options = [.. list];
        choose.display = [.. list.Select(FilmText)];
        choose.onFieldChanged = OnFilmChanged;

        if (state == StartState.Editor)
            LoadFilm();
        else
            RemoveOtherFilms();

        // A film is always loaded full: no slider in the editor (also for crafts saved before this)
        if (part.Resources[film] is PartResource loaded)
            loaded.isTweakable = false;

        Events[nameof(ChangeFilmEvent)].active = usesFilm && !string.IsNullOrEmpty(magazines);
    }

    /// <summary>
    /// The inventory of the Kerbal on EVA (the active vessel)
    /// </summary>
    private static ModuleInventoryPart KerbalInventory()
    {
        Vessel kerbal = FlightGlobals.ActiveVessel;

        return kerbal != null && kerbal.isEVA ? kerbal.FindPartModuleImplementing<ModuleInventoryPart>() : null;
    }

    /// <summary>
    /// The film in a magazine part, empty when the part is no film magazine
    /// </summary>
    private string MagazineFilm(string partName)
    {
        foreach (string pair in magazines.Split(','))
        {
            string[] kv = pair.Split(':');

            if (kv.Length == 2 && PartName(kv[1]) == partName)
                return kv[0].Trim();
        }

        return string.Empty;
    }

    /// <summary>
    /// A part name as KSP knows it after loading: it turns "_" into "." (LT_FilmMagazineBW is LT.FilmMagazineBW)
    /// </summary>
    private static string PartName(string configName)
    {
        return configName.Trim().Replace('_', '.');
    }

    /// <summary>
    /// The inventory slots with a film magazine
    /// </summary>
    private List<int> MagazineSlots(ModuleInventoryPart inventory)
    {
        List<int> slots = [];

        if (inventory == null)
            return slots;

        for (var slot = 0; slot < inventory.InventorySlots; slot++)
        {
            if (inventory.storedParts.TryGetValue(slot, out StoredPart stored) && stored?.snapshot != null && MagazineFilm(stored.partName).Length > 0)
                slots.Add(slot);
        }

        return slots;
    }

    /// <summary>
    /// The film left in a stored magazine
    /// </summary>
    private static ProtoPartResourceSnapshot MagazineResource(StoredPart stored, string resource)
    {
        return stored.snapshot.resources.FirstOrDefault(r => r.resourceName == resource);
    }

    /// <summary>
    /// "B/W Film: 12 of 30 pictures"
    /// </summary>
    private string MagazineText(ModuleInventoryPart inventory, int slot)
    {
        StoredPart stored = inventory.storedParts[slot];
        string resource = MagazineFilm(stored.partName);
        ProtoPartResourceSnapshot left = MagazineResource(stored, resource);
        PartResourceDefinition definition = PartResourceLibrary.Instance.GetDefinition(resource);

        return Localizer.Format("#autoLOC_LTech_Hullcam_MagazineOption", definition?.displayName ?? resource, (left?.amount ?? 0).ToString("0", CultureInfo.InvariantCulture), (left?.maxAmount ?? 0).ToString("0", CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Loads the magazine from this inventory slot, like on Apollo: the pictures on the old film go with the Kerbal (like "Take data"),
    /// and the old magazine with its unused film takes the place of the new one in the inventory, so there is always room for it.
    /// </summary>
    private void ChangeFilm(ModuleInventoryPart inventory, int slot)
    {
        if (inventory == null || !inventory.storedParts.TryGetValue(slot, out StoredPart stored) || stored?.snapshot == null)
            return;

        string newFilm = MagazineFilm(stored.partName);
        ProtoPartResourceSnapshot newLeft = MagazineResource(stored, newFilm);

        if (newLeft == null || _takingPic)
            return;

        // The pictures first: if the Kerbal can't take them all, the old film stays in the camera
        if (_storedData.Count > 0)
        {
            GiveToKerbal(inventory.vessel.FindPartModuleImplementing<ModuleScienceContainer>());

            if (_storedData.Count > 0)
            {
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_PicturesStay"));
                return;
            }
        }

        string oldFilm = film;
        PartResource oldResource = part.Resources[oldFilm];
        double oldLeft = oldResource?.amount ?? 0;
        double oldMax = oldResource?.maxAmount ?? FilmShots(oldFilm);
        double newAmount = newLeft.amount;
        double newMax = newLeft.maxAmount;

        // The old magazine goes where the new one was
        inventory.ClearPartAtSlot(slot);
        string oldMagazine = PartName(PairText(magazines, oldFilm));

        if (oldMagazine.Length > 0 && inventory.StoreCargoPartAtSlot(oldMagazine, slot) && inventory.storedParts.TryGetValue(slot, out StoredPart returned))
        {
            ProtoPartResourceSnapshot returnedLeft = MagazineResource(returned, oldFilm);

            if (returnedLeft != null)
            {
                returnedLeft.maxAmount = oldMax;
                returnedLeft.amount = oldLeft;
            }
        }

        // The camera now holds the new film
        film = newFilm;
        RemoveOtherFilms();
        PartResource resource = part.Resources[film];

        if (resource == null)
            part.Resources.Add(film, newAmount, newMax, true, false, false, true, PartResource.FlowMode.Both);
        else
        {
            resource.maxAmount = newMax;
            resource.amount = newAmount;
        }

        MonoUtilities.RefreshPartContextWindow(part);
        Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_FilmChanged", FilmName(film), newAmount.ToString("0", CultureInfo.InvariantCulture), FilmName(oldFilm), oldLeft.ToString("0", CultureInfo.InvariantCulture)));
    }

    private static string FilmName(string resource)
    {
        return PartResourceLibrary.Instance.GetDefinition(resource)?.displayName ?? resource;
    }

    /// <summary>
    /// Only the chosen film stays in the camera.
    /// In flight the part starts as the part from its config (with color film), and KSP then loads the saved resources without removing that one: so a camera with B/W film would hold both.
    /// </summary>
    private void RemoveOtherFilms()
    {
        foreach (string other in PairKeys(films))
        {
            if (other != film && part.Resources.Contains(other))
                part.Resources.Remove(other);
        }
    }

    /// <summary>
    /// The camera holds only the chosen film, a full magazine of it.
    /// A magazine of the right size stays as it is (the player may have set less).
    /// </summary>
    private void LoadFilm()
    {
        RemoveOtherFilms();
        double shots = FilmShots(film);
        PartResource resource = part.Resources[film];

        if (resource == null)
            part.Resources.Add(film, shots, shots, true, false, false, true, PartResource.FlowMode.Both);
        else if (resource.maxAmount != shots)
        {
            resource.maxAmount = shots;
            resource.amount = shots;
        }
    }

    /// <summary>
    /// Another film: also in the symmetry counterparts (the choice itself is copied to them), then the editor recalculates cost and mass
    /// </summary>
    private void OnFilmChanged(BaseField field, object oldValue)
    {
        LoadFilm();

        foreach (Part counterpart in part.symmetryCounterparts)
        {
            HullCamera camera = counterpart.FindModuleImplementing<HullCamera>();

            if (camera == null)
                continue;

            camera.film = film;
            camera.LoadFilm();
            MonoUtilities.RefreshPartContextWindow(counterpart);
        }

        MonoUtilities.RefreshPartContextWindow(part);

        if (HighLogic.LoadedSceneIsEditor && EditorLogic.fetch != null)
            GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
    }

    #endregion

    #region Results

    private void ShowResult(ScienceData data)
    {
        ScienceResults.Show(part, data, OnDiscardData, OnKeepData, OnTransmitData, OnSendToLab);
    }

    public void ReviewData()
    {
        foreach (ScienceData data in _storedData.ToArray())
            ShowResult(data);
    }

    public void ReviewDataItem(ScienceData data)
    {
        ShowResult(data);
    }

    private void OnDiscardData(ScienceData data)
    {
        DumpData(data);
    }

    private void OnKeepData(ScienceData data)
    {
    }

    /// <summary>
    /// Film can't be transmitted: it stays in the camera until it comes home or a Kerbal takes it inside
    /// </summary>
    private void OnTransmitData(ScienceData data)
    {
        if (xmitDataScalar <= 0)
        {
            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_014"));
            return;
        }

        if (ScienceResults.Transmit(vessel, data))
            DumpData(data);
    }

    private void OnSendToLab(ScienceData data)
    {
        if (ScienceResults.SendToLab(this, vessel, data))
            DumpData(data);
    }

    #endregion

    #region IScienceDataContainer

    public ScienceData[] GetData()
    {
        return [.. _storedData];
    }

    public int GetScienceCount()
    {
        return _storedData.Count;
    }

    /// <summary>
    /// Film counts as not rerunnable, so an antenna's "Transmit data" warns first and can leave it out ("Transmit Re-usable Ones Only"): stock would send it for nothing
    /// </summary>
    public bool IsRerunnable()
    {
        return xmitDataScalar > 0;
    }

    public void ReturnData(ScienceData data)
    {
        if (data == null)
            return;

        _storedData.Add(data);
        UpdateEvents();
    }

    public void DumpData(ScienceData data)
    {
        _storedData.Remove(data);
        UpdateEvents();
    }

    #endregion
}