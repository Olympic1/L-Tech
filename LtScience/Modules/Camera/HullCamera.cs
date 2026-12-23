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
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LtScience.Modules.Camera;

/// <summary>
/// External camera part: switches the flight camera to the part's view, takes a screenshot as a science experiment (its subject and composition give the value), and tells you when an anomaly is in view.
/// The pictures are stored in the part, like a science container: as many as you take.
/// </summary>
internal partial class HullCamera : ScienceDataModule, IPartCostModifier, IPartMassModifier
{
    #region Properties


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

    // Telescope: a zoom range too long for a slider in mm. The slider goes from 0 to 100 % in equal factors instead of equal steps
    [KSPField]
    public bool longZoom = false;

    [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Hullcam_Zoom", guiUnits = " %", guiFormat = "0")]
    [UI_FloatRange(minValue = 0f, maxValue = 100f, stepIncrement = 1f, scene = UI_Scene.All)]
    public float zoomLevel = 0f;

    [KSPField(guiActive = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Telescope_Focal")]
    public string focalText = string.Empty;

    // Telescope: keeps the targeted planet or moon in the middle of the view when it is at most this many degrees off; 0: no fine pointing
    [KSPField]
    public float finePointing = 0f;

    [KSPField(guiActive = true, guiName = "#autoLOC_LTech_Telescope_Pointing")]
    public string pointingText = string.Empty;

    // Telescope: only works in space, outside every atmosphere
    [KSPField]
    public bool spaceOnly = false;

    // Telescope: the animation of its lens cover, which must be open; empty: no cover
    [KSPField]
    public string lidAnimation = string.Empty;

    [KSPField(guiActive = true, guiName = "#autoLOC_LTech_Telescope_Lid")]
    public string lidText = string.Empty;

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
    private const float ZoomLevelStep = 4f;         // the same for a telescope, in % of its zoom range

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
    private static FlightCamera.Modes _origMode;

    // Screenshot properties
    private static string folder;

    // What the picture shows, worked out when the screenshot is taken; turned into science after the shutter time
    private PhotoShot _shot;

    // Every picture taken, for the photo contracts
    internal static event Action<PhotoShot> PictureTaken;

    // Below this a body or vessel is too small, too dark or too far out of the frame to count
    private const float MinComposition = 0.05f;

    // The same for a planet or moon through a telescope: Eeloo seen from Kerbin stays below 0.05, even fully zoomed in
    private const float MinTelescopeComposition = 0.02f;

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

    // The UI was hidden for this picture: show it again when it is done
    private bool _uiHidden;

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

    /// <summary>
    /// Screenshots go to &lt;KSP&gt;/Screenshots/LTech/
    /// </summary>
    private void Start()
    {
        folder = KSPUtil.ApplicationRootPath + "Screenshots/LTech/";
    }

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

            if (_uiHidden)
            {
                _uiHidden = false;
                GameEvents.onShowUI.Fire();
            }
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
    /// Follows the target with a telescope, and zooms with the mouse wheel while looking through the camera (not over a part menu, where the wheel scrolls)
    /// </summary>
    public void Update()
    {
        UpdatePointingText();
        UpdateLidText();
        SyncHullcamView();
        UpdateHullcamBars();
        AimHullcam();

        if (!ltCamActive || _currentCamera != this)
            return;

        // The map covers the view: no viewfinder bars over it and no zoom; FixedUpdate shows the bars again afterwards
        if (MapView.MapIsEnabled)
        {
            ViewfinderBars.Hide();
            return;
        }

        // Every frame, not only in FixedUpdate: in a telescope the smallest turn of the vessel moves the view a lot
        if (finePointing > 0f && _mainSaved && _cam != null)
            AimCamera();

        if (_takingPic || !TryZoom(out float min, out float max))
            return;

        float wheel = Input.GetAxis("Mouse ScrollWheel");

        if (wheel == 0f || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            return;

        // Up zooms in: a longer focal length; about 0.1 per notch
        if (longZoom)
        {
            zoomLevel = Mathf.Clamp(Mathf.Round(zoomLevel + wheel * 10f * ZoomLevelStep), 0f, 100f);
            ApplyZoomLevel();
            return;
        }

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

            Events[nameof(ActivateCameraEvent)].guiActive = false;
            Events[nameof(TakePictureEvent)].guiActive = false;
            ltCamActive = false;
            CleanUp();

            return;
        }

        // The stock camera keys take you out of the camera view
        if (GameSettings.CAMERA_RESET.GetKeyDown() || GameSettings.CAMERA_NEXT.GetKeyDown())
            LeaveCamera();

        Events[nameof(ActivateCameraEvent)].guiName = ltCamActive ? Localizer.Format("#autoLOC_LTech_Hullcam_005") : Localizer.Format("#autoLOC_LTech_Hullcam_003");
        Events[nameof(TakePictureEvent)].guiActive = ltCamActive;

        if (!ltCamActive)
            return;

        // The lens cover closed or the vessel came down into an atmosphere
        if (!_takingPic && !CanObserve(out string reason))
        {
            Utils.DisplayScreenMsg(reason);
            LeaveCamera();
            return;
        }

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
        AimCamera();
        _cam.SetFoV(CameraFoV);
        UnityEngine.Camera.main.nearClipPlane = cameraClip;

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
    /// <param name="state">Where the part starts (editor, flight, ...)</param>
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
        SetupTelescope();

        if (state != StartState.None && state != StartState.Editor)
            SetupHullcam();

        if (part.State == PartStates.DEAD)
        {
            Events[nameof(ActivateCameraEvent)].guiActive = false;
            Events[nameof(TakePictureEvent)].guiActive = false;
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

    /// <summary>
    /// Reads the stored pictures
    /// </summary>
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

    /// <summary>
    /// Leaving the scene: back to the flight camera, the viewfinder bars hidden
    /// </summary>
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

    /// <summary>
    /// Unregisters the events and leaves the camera if it was in use
    /// </summary>
    private void OnDestroy()
    {
        GameEvents.onGameSceneLoadRequested.Remove(OnGameSceneLoadRequested);
        RemoveHullcam();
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
        string info = $"<color={XKCDColors.HexFormat.Cyan}>{Localizer.Format("#autoLOC_LTech_Camera_Experiment")}</color>\n" + (usesFilm ? Localizer.Format("#autoLOC_LTech_Hullcam_006") : Localizer.Format("#autoLOC_LTech_Hullcam_007"));

        if (HasLenses)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_Lenses", string.Join(", ", LensList().Where(l => string.IsNullOrEmpty(PairText(lensUpgrades, l)))));

        if (HasFilms)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_Films", string.Join(", ", PairKeys(films).Where(f => string.IsNullOrEmpty(PairText(filmUpgrades, f))).Select(FilmText)));

        if (TryZoom(out float min, out float max) && longZoom)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Telescope_ZoomInfo", Metres(min), Metres(max));
        else if (HasZoom)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_ZoomInfo", min.ToString("0", CultureInfo.CurrentCulture), max.ToString("0", CultureInfo.CurrentCulture));

        if (HasFilters)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_Filters", string.Join(", ", FilterList().Select(FilterName)));

        if (finePointing > 0f)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Telescope_PointingInfo", finePointing.ToString("0.#", CultureInfo.CurrentCulture));

        if (spaceOnly)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Telescope_SpaceInfo");

        List<string> requires = [];

        if (usesFilm)
            requires.Add(Utils.FilmPerPicture(Localizer.Format("#autoLOC_LTech_Hullcam_Film"), 1));

        if (ecPerPicture > 0f)
            requires.Add(Utils.FilmPerPicture(Utils.ResourceDisplayName(Utils.EC), ecPerPicture));

        if (requires.Count > 0)
            info += "\n" + Utils.Requires([.. requires]);

        return info;
    }

    #endregion

    #region Results

    /// <summary>
    /// Film can't be transmitted: it stays in the camera until it comes home or a Kerbal takes it inside
    /// </summary>
    protected override bool CanTransmit(ScienceData data)
    {
        if (xmitDataScalar > 0)
            return true;

        Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_010"));
        return false;
    }

    /// <summary>
    /// Film counts as not rerunnable, so an antenna's "Transmit data" warns first and can leave it out ("Transmit Re-usable Ones Only"): stock would send it for nothing
    /// </summary>
    public override bool IsRerunnable()
    {
        return xmitDataScalar > 0;
    }

    /// <summary>
    /// The part menu follows the stored pictures
    /// </summary>
    protected override void StoredDataChanged(ScienceData removed)
    {
        UpdateEvents();
    }

    #endregion
}