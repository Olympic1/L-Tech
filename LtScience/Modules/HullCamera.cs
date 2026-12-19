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
using UnityEngine.Experimental.Rendering;

namespace LtScience.Modules;

/// <summary>
/// External camera part: switches the flight camera to the part's view, takes a screenshot as a science experiment (more science when an anomaly is in view), and tells you when an anomaly is in view.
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

    // Each picture uses 1 CameraFilm from this part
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
    private int _cnt;
    private string _screenshotFile = string.Empty;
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

        // Where the camera looks, as set up in FixedUpdate: cameraPosition and cameraForward are local to the camera transform
        Transform mount = cameraTransformName.Length > 0 ? part.FindModelTransform(cameraTransformName) ?? part.transform : part.transform;
        Vector3d eye = mount.TransformPoint(cameraPosition);
        Vector3d look = mount.TransformDirection(cameraForward).normalized;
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
    /// Turns the picture into science: a plain "space" picture, or an anomaly picture when one is within 2.5 km and in front of the camera (worth more the closer and better aimed it is).
    /// The value comes from the picture alone, never from the camera.
    /// </summary>
    private void DoExperiment()
    {
        var expId = "Space";
        string expName = null;
        float composition = 1f;

        if (AnomalyInView(out PQSSurfaceObject anomaly, out double nearest, out double aim))
        {
            expId = $"{vessel.mainBody.name}-{anomaly.SurfaceObjectName}";

            // Close by and well aimed gives the full value, at least a tenth of it
            composition = Math.Max(0.1f, (float)((2500.0 - nearest) / 2500.0 * aim));
            expName = DisplayName(anomaly);
            Log.Debug("Anomaly in the picture: " + expId + ", " + nearest.ToString("0") + " m, aim " + aim.ToString("0.00", CultureInfo.InvariantCulture));
        }
        else if (anomaly != null && nearest < 2500)
            Log.Debug("Anomaly " + vessel.mainBody.name + "-" + anomaly.SurfaceObjectName + " is " + nearest.ToString("0") + " m away but not in view (aim " + aim.ToString("0.00", CultureInfo.InvariantCulture) + ")");

        ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(specialExperimentName + expId);

        if (exp == null)
        {
            // Without a photo-<body>-<anomaly> definition the picture still gives science, but no own result text
            Log.Warning("No photo experiment defined for anomaly " + expId + " (" + specialExperimentName + expId + "), using " + experimentID);
            exp = ResearchAndDevelopment.GetExperiment(experimentID);

            if (exp == null)
            {
                Log.Error("HullCamera: experiment " + experimentID + " is not defined.");
                return;
            }
        }

        CelestialBody body = vessel.mainBody;
        ExperimentSituations situation = ScienceUtil.GetExperimentSituation(vessel);
        string biome = exp.BiomeIsRelevantWhile(situation) ? ScienceUtil.GetExperimentBiome(body, vessel.latitude, vessel.longitude) : string.Empty;
        string displayBiome = string.IsNullOrEmpty(biome) ? string.Empty : ScienceUtil.GetBiomedisplayName(body, biome);
        ScienceSubject subject = ResearchAndDevelopment.GetExperimentSubject(exp, situation, body, biome, displayBiome);

        // The anomaly's own name instead of "Photo" at the start of the title
        if (expName != null && subject.title.StartsWith(exp.experimentTitle, StringComparison.Ordinal))
            subject.title = expName + subject.title.Substring(exp.experimentTitle.Length);

        // Data amount like a stock experiment (base value x data scale), so the subject gives base value x composition
        var data = new ScienceData(exp.baseValue * subject.dataScale * composition, xmitDataScalar, 0, subject.id, subject.title, false, part.flightID);
        _storedData.Add(data);
        UpdateEvents();

        float value = ResearchAndDevelopment.GetScienceValue(data.dataAmount, subject, 1f);
        Log.Debug("Picture: " + subject.id + ", composition " + composition.ToString("0.##", CultureInfo.InvariantCulture) + ", value " + value.ToString("0.##", CultureInfo.InvariantCulture));
        Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_004", expName ?? Localizer.Format("#autoLOC_LTech_Hullcam_012"), value.ToString("0.#", CultureInfo.InvariantCulture)));
        ShowResult(data);
    }

    /// <summary>
    /// Starts taking a picture (LateUpdate continues it), if there is film when needed
    /// </summary>
    private void BeginPic()
    {
        if (usesFilm && part.RequestResource("CameraFilm", 1f, ResourceFlowMode.NO_FLOW) < 1)
        {
            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_005"));
            return;
        }

        _takingPic = true;
        _tookPic = false;
        _timer = 0;
    }

    /// <summary>
    /// Saves a screenshot to a new numbered file, with the UI hidden if that setting is on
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

        string pngName;

        // Check if the file exists
        do
        {
            _cnt++;
            var sName = $"Screenshot_{_cnt}";
            pngName = $"{Path.GetFullPath(folder)}{sName}.png";
        } while (File.Exists(pngName));

        if (Settings.hideUiOnScreenshot)
            GameEvents.onHideUI.Fire();

        _tookPic = true;
        _screenshotFile = pngName;
        Log.Debug("Screenshot: " + pngName);
        StartCoroutine(Capture(pngName, resolution, HasLenses));
    }

    /// <summary>
    /// Captures the screen at the end of this frame, cut to a square for film (the middle of the screen), and saves it as PNG.
    /// Cutting and encoding run off the main thread: a large screenshot takes a while.
    /// </summary>
    private static IEnumerator Capture(string pngName, int resolution, bool square)
    {
        yield return new WaitForEndOfFrame();

        Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture(resolution);
        int width = tex.width;
        int height = tex.height;
        Color32[] pixels = tex.GetPixels32();
        Destroy(tex);

        int outWidth = square ? Math.Min(width, height) : width;
        int outHeight = square ? outWidth : height;
        int x0 = (width - outWidth) / 2;
        int y0 = (height - outHeight) / 2;

        Task.Run(() =>
        {
            try
            {
                // Opaque: the screen's alpha is not meant for the picture
                var rgba = new byte[outWidth * outHeight * 4];

                for (var y = 0; y < outHeight; y++)
                {
                    for (var x = 0; x < outWidth; x++)
                    {
                        Color32 c = pixels[(y0 + y) * width + x0 + x];
                        int i = (y * outWidth + x) * 4;
                        rgba[i] = c.r;
                        rgba[i + 1] = c.g;
                        rgba[i + 2] = c.b;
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

        // StoreData calls our DumpData for each picture it takes; what it refuses (a repeat) stays here
        if (evaCont != null && _storedData.Count > 0)
            evaCont.StoreData([this], false);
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
    /// Like a stock experiment: its name in blue, then film or digital, then the lenses to choose from
    /// </summary>
    public override string GetInfo()
    {
        string info = $"<color={XKCDColors.HexFormat.Cyan}>{Localizer.Format("#autoLOC_LTech_Camera_Experiment")}</color>\n" + (usesFilm ? Localizer.Format("#autoLOC_LTech_Hullcam_010") : Localizer.Format("#autoLOC_LTech_Hullcam_011"));

        if (HasLenses)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_Lenses", string.Join(", ", LensList().Where(l => string.IsNullOrEmpty(PairText(lensUpgrades, l)))));

        return info;
    }

    #endregion

    #region Lenses

    private bool HasLenses => !string.IsNullOrEmpty(lenses);

    /// <summary>
    /// Vertical view in degrees: from the lens (a square frame, so the same horizontally), or the fixed view without lenses
    /// </summary>
    private float CameraFoV => HasLenses && TryFocal(lens, out double focal) ? (float)FieldOfView(focal) : FixedFoV;

    private static double FieldOfView(double focal)
    {
        return 2.0 * Math.Atan(FrameHalfSize / focal) * 180.0 / Math.PI;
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

        var choose = (UI_ChooseOption)field.uiControlEditor;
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