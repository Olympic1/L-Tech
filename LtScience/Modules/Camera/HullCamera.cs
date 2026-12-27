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

    /// <summary>
    /// Where the camera is, relative to its transform (from the part cfg)
    /// </summary>
    [KSPField]
    public Vector3 cameraPosition = Vector3.zero;

    /// <summary>
    /// The direction the camera looks in
    /// </summary>
    [KSPField]
    public Vector3 cameraForward = Vector3.forward;

    /// <summary>
    /// The direction of the top of the picture
    /// </summary>
    [KSPField]
    public Vector3 cameraUp = Vector3.up;

    /// <summary>
    /// The model transform the camera is attached to; empty: the part itself
    /// </summary>
    [KSPField]
    public string cameraTransformName = string.Empty;

    /// <summary>
    /// Each picture uses 1 film (CameraFilm, or the chosen film) from this part
    /// </summary>
    [KSPField(isPersistant = false)]
    public bool usesFilm = false;

    /// <summary>
    /// Share of the science value a transmission gives: 0 for film, which only gives science when it comes home
    /// </summary>
    [KSPField]
    public float xmitDataScalar = 1f;

    /// <summary>
    /// Prefix of the experiment id; the subject (space or anomaly) is appended
    /// </summary>
    [KSPField]
    public string specialExperimentName = "photo-";

    /// <summary>
    /// Experiment for an anomaly without a photo experiment of its own (planet packs)
    /// </summary>
    [KSPField]
    public string experimentID = "hullcampicture";

    /// <summary>
    /// Lenses to choose from in the editor (film camera), focal lengths in mm on a square 55 x 55 mm frame like the Hasselblad.
    /// Empty: no choice, a fixed 60° view.
    /// </summary>
    [KSPField]
    public string lenses = string.Empty;

    /// <summary>
    /// Lenses that need a part upgrade (PARTUPGRADE), as "focal length: upgrade name" pairs
    /// </summary>
    [KSPField]
    public string lensUpgrades = string.Empty;

    /// <summary>
    /// Extra cost of a lens, as "focal length: value" pairs; a lens not listed adds nothing
    /// </summary>
    [KSPField]
    public string lensCosts = string.Empty;

    /// <summary>
    /// Extra mass of a lens in t, as "focal length: value" pairs; a lens not listed adds nothing
    /// </summary>
    [KSPField]
    public string lensMasses = string.Empty;

    /// <summary>
    /// The chosen lens in mm, fixed after launch
    /// </summary>
    [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Hullcam_Lens")]
    [UI_ChooseOption(scene = UI_Scene.Editor)]
    public string lens = DefaultLens;

    /// <summary>
    /// Films to choose from in the editor (film camera), as "resource: pictures" pairs; the camera starts with a full magazine of the chosen one
    /// </summary>
    [KSPField]
    public string films = string.Empty;

    /// <summary>
    /// Films that need a part upgrade (PARTUPGRADE), as "resource: upgrade name" pairs
    /// </summary>
    [KSPField]
    public string filmUpgrades = string.Empty;

    /// <summary>
    /// The film whose pictures are a multispectral survey (photo-survey) instead of ordinary pictures, in false colors
    /// </summary>
    [KSPField]
    public string surveyFilm = string.Empty;

    /// <summary>
    /// The film magazine part of each film, as "resource: part name" pairs: a Kerbal on EVA loads one into the camera and gets the old one back
    /// </summary>
    [KSPField]
    public string magazines = string.Empty;

    /// <summary>
    /// The chosen film (a resource); a Kerbal on EVA can load another
    /// </summary>
    [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Hullcam_Film")]
    [UI_ChooseOption(scene = UI_Scene.Editor)]
    public string film = DefaultFilm;

    /// <summary>
    /// Zoom lens (digital camera): shortest and longest focal length in mm on a 36 x 24 mm sensor, as "min, max"; empty: no zoom
    /// </summary>
    [KSPField]
    public string zoom = string.Empty;

    /// <summary>
    /// The focal length in mm, set in the editor and in flight (0: the shortest)
    /// </summary>
    [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Hullcam_Zoom", guiUnits = " mm", guiFormat = "0")]
    [UI_FloatRange(minValue = 28f, maxValue = 135f, stepIncrement = 1f, scene = UI_Scene.All)]
    public float focal;

    /// <summary>
    /// Telescope: a zoom range too long for a slider in mm. The slider goes from 0 to 100 % in equal factors instead of equal steps
    /// </summary>
    [KSPField]
    public bool longZoom = false;

    /// <summary>
    /// Telescope: the zoom slider in % of the zoom range, see longZoom
    /// </summary>
    [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Hullcam_Zoom", guiUnits = " %", guiFormat = "0")]
    [UI_FloatRange(minValue = 0f, maxValue = 100f, stepIncrement = 1f, scene = UI_Scene.All)]
    public float zoomLevel;

    /// <summary>
    /// Telescope: the line in the part menu with the focal length and the angle of view
    /// </summary>
    [KSPField(guiActive = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Telescope_Focal")]
    public string focalText = string.Empty;

    /// <summary>
    /// Telescope: keeps the targeted planet or moon in the middle of the view when it is at most this many degrees off; 0: no fine pointing
    /// </summary>
    [KSPField]
    public float finePointing = 0f;

    /// <summary>
    /// Telescope: the line in the part menu with the target it follows
    /// </summary>
    [KSPField(guiActive = true, guiName = "#autoLOC_LTech_Telescope_Pointing")]
    public string pointingText = string.Empty;

    /// <summary>
    /// Telescope: only works outside an atmosphere: in space, or on a planet or moon that has none
    /// </summary>
    [KSPField]
    public bool vacuumOnly = false;

    /// <summary>
    /// Telescope: the animation of its lens cover, which must be open; empty: no cover
    /// </summary>
    [KSPField]
    public string lidAnimation = string.Empty;

    /// <summary>
    /// Telescope: the line in the part menu with the state of the lens cover
    /// </summary>
    [KSPField(guiActive = true, guiName = "#autoLOC_LTech_Telescope_Lid")]
    public string lidText = string.Empty;

    /// <summary>
    /// Electric charge each picture takes
    /// </summary>
    [KSPField]
    public float ecPerPicture = 0f;

    /// <summary>
    /// Filters to choose from (digital camera), in the editor and in flight: color, bw, sepia; empty: no choice
    /// </summary>
    [KSPField]
    public string filters = string.Empty;

    /// <summary>
    /// The chosen filter
    /// </summary>
    [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "#autoLOC_LTech_Hullcam_Filter")]
    [UI_ChooseOption(scene = UI_Scene.All)]
    public string filter = ToneColor;

    // Tones of a picture: the filters as named in the part cfg, and infrared for a survey
    private const string ToneColor = "color";
    private const string ToneBlackWhite = "bw";
    private const string ToneSepia = "sepia";
    private const string ToneInfrared = "ir";

    // Digital camera and telescopes: the sensor and the steps of the mouse wheel
    private const double SensorHalfHeight = 12.0;   // mm, half of the 24 mm sensor height
    private const float DigitalAspect = 1.5f;       // 36 x 24 mm
    private const float ZoomStep = 1.1f;            // focal length factor per notch of the mouse wheel
    private const float ZoomLevelStep = 4f;         // the same for a telescope, in % of its zoom range

    // Film camera: the standard film and lens, and the size of a picture on the film
    private const string DefaultFilm = "CameraFilm";
    private const string BlackWhiteFilm = "CameraFilmBW";
    private const string DefaultLens = "80";
    private const double FrameHalfSize = 27.5;   // mm, half of the 55 mm film frame
    private const float FixedFoV = 60f;          // degrees, the view without lenses

    // Camera properties; static because only one camera can be looked through at a time
    private static readonly List<HullCamera> Cameras = [];
    private static HullCamera _currentCamera;
    private const float CameraClip = 0.01f;   // near clip plane in m, so the part itself does not hide the view
    private bool _ltCamActive;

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

    /// <summary>
    /// Screenshot properties
    /// </summary>
    private static string _folder;

    /// <summary>
    /// What the picture shows, worked out when the screenshot is taken; turned into science after the shutter time
    /// </summary>
    private PhotoShot _shot;

    /// <summary>
    /// Every picture taken, for the photo contracts
    /// </summary>
    internal static event Action<PhotoShot> PictureTaken;

    /// <summary>
    /// Below this a body or vessel is too small, too dark or too far out of the frame to count
    /// </summary>
    private const float MinComposition = 0.05f;

    /// <summary>
    /// The same for a planet or moon through a telescope: Eeloo seen from Kerbin stays below 0.05, even fully zoomed in
    /// </summary>
    private const float MinTelescopeComposition = 0.02f;

    /// <summary>
    /// The sun this high above a landscape lights it fully: sin 30°
    /// </summary>
    private const double FullLightSin = 0.5;

    // Film look: color saturation, black and white contrast, how much darker the corners are, grain (± of 255)
    private const float ColorSaturation = 1.25f;
    private const float BlackWhiteContrast = 1.3f;
    private const double Vignette = 0.5;
    private const double Grain = 16.0;

    // Infrared film: how bright plants are, the saturation of the false colors and how dark water is
    private const float InfraredGain = 4f;
    private const float InfraredSaturation = 1.3f;
    private const float InfraredWater = 1.5f;

    // Taking a picture: started (until the shutter time is over), and the screenshot itself is taken
    private bool _takingPic;
    private bool _tookPic;

    /// <summary>
    /// The UI was hidden for this picture: show it again when it is done
    /// </summary>
    private bool _uiHidden;

    /// <summary>
    /// Seconds since the picture was started
    /// </summary>
    private float _timer;

    // Anomaly hint while looking through the camera: checked once a second, shown once per anomaly that comes into view
    private float _nextViewCheck;
    private PQSSurfaceObject _anomalyShown;

    /// <summary>
    /// While looking through the camera its part menu is the only way to take a picture or go back: reopened when closed
    /// </summary>
    private float _nextMenuCheck;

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
        _folder = KSPUtil.ApplicationRootPath + "Screenshots/LTech/";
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

            // Just before the vessel with the camera is unloaded (at 2.5 km)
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

            // A moment later, so the viewfinder bars are gone from the screen
            if (_timer > 0.1f && !_tookPic)
                TakeScreenshot();

            if (_timer > Settings.Shuttertime)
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

        if (!_ltCamActive || _currentCamera != this)
            return;

        // The map covers the view: no viewfinder bars over it and no zoom; FixedUpdate shows the bars again afterward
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
            if (_ltCamActive)
                LeaveCamera();

            Events[nameof(ActivateCameraEvent)].guiActive = false;
            Events[nameof(TakePictureEvent)].guiActive = false;
            _ltCamActive = false;
            CleanUp();

            return;
        }

        // The stock camera keys take you out of the camera view
        if (GameSettings.CAMERA_RESET.GetKeyDown() || GameSettings.CAMERA_NEXT.GetKeyDown())
            LeaveCamera();

        Events[nameof(ActivateCameraEvent)].guiName = _ltCamActive ? Localizer.Format("#autoLOC_LTech_Hullcam_005") : Localizer.Format("#autoLOC_LTech_Hullcam_003");
        Events[nameof(TakePictureEvent)].guiActive = _ltCamActive;

        // KSP hides the buttons of a vessel without control, for example a probe without ElectricCharge: the way back to the flight view has to stay
        Events[nameof(ActivateCameraEvent)].guiActiveUncommand = _ltCamActive;

        if (!_ltCamActive)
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
        UnityEngine.Camera.main.nearClipPlane = CameraClip;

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
            if (!Cameras.Contains(this))
                Cameras.Add(this);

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
    /// <param name="node">The module node</param>
    public override void OnSave(ConfigNode node)
    {
        foreach (ScienceData data in StoredData)
            data.Save(node.AddNode(ScienceDataNode));
    }

    /// <summary>
    /// Reads the stored pictures
    /// </summary>
    /// <param name="node">The module node</param>
    public override void OnLoad(ConfigNode node)
    {
        StoredData.Clear();

        foreach (ConfigNode dataNode in node.GetNodes(ScienceDataNode))
            StoredData.Add(new ScienceData(dataNode));
    }

    /// <summary>
    /// Review data and Take data only when there are pictures
    /// </summary>
    private void UpdateEvents()
    {
        Events[nameof(ReviewDataEvent)].guiActive = StoredData.Count > 0;
        Events[nameof(EvaCollect)].active = StoredData.Count > 0;
    }

    /// <summary>
    /// Leaving the scene: back to the flight camera, the viewfinder bars hidden
    /// </summary>
    /// <param name="gameScene">The scene that loads next</param>
    private void OnGameSceneLoadRequested(GameScenes gameScene)
    {
        // The part menu canvas stays between scenes: no bars left over
        ViewfinderBars.Hide();

        if (_currentCamera != null)
        {
            Cameras.Clear();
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

        if (Cameras.Contains(this))
        {
            Cameras.Remove(this);

            if (Cameras.Count < 1 && _mainSaved && !_ltCamActive)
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

        if (_registeredVessel != null)
            _registeredVessel.OnJustAboutToBeDestroyed -= CleanUp;

        CleanUp();
    }

    /// <summary>
    /// "Camera" in the part info and before the upgrade text in R&amp;D, instead of the class name "Hull Camera"
    /// </summary>
    /// <returns>The localized name</returns>
    public override string GetModuleDisplayName()
    {
        return Localizer.Format("#autoLOC_LTech_Hullcam_Module");
    }

    /// <summary>
    /// Like a stock experiment: its name in blue, then film or digital, then the lenses and films to choose from, and what a picture requires in orange
    /// </summary>
    /// <returns>The localized text</returns>
    public override string GetInfo()
    {
        string info = $"<color={XKCDColors.HexFormat.Cyan}>{Localizer.Format("#autoLOC_LTech_Camera_Experiment")}</color>\n" + (usesFilm ? Localizer.Format("#autoLOC_LTech_Hullcam_006") : Localizer.Format("#autoLOC_LTech_Hullcam_007"));

        if (HasLenses)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_Lenses", string.Join(", ", LensList().Where(l => string.IsNullOrEmpty(PairText(lensUpgrades, l)))));

        if (HasFilms)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_Films", string.Join(", ", PairKeys(films).Where(f => string.IsNullOrEmpty(PairText(filmUpgrades, f))).Select(FilmText)));

        if (TryZoom(out float min, out float max) && longZoom)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Telescope_ZoomInfo", Meters(min), Meters(max));
        else if (HasZoom)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_ZoomInfo", min.ToString("0", CultureInfo.CurrentCulture), max.ToString("0", CultureInfo.CurrentCulture));

        if (HasFilters)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Hullcam_Filters", string.Join(", ", FilterList().Select(FilterName)));

        if (finePointing > 0f)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Telescope_PointingInfo", finePointing.ToString("0.#", CultureInfo.CurrentCulture));

        if (vacuumOnly)
            info += "\n" + Localizer.Format("#autoLOC_LTech_Telescope_VacuumInfo");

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
    /// <param name="data">The stored picture</param>
    /// <returns>False for film</returns>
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
    /// <returns>False for film</returns>
    public override bool IsRerunnable()
    {
        return xmitDataScalar > 0;
    }

    /// <summary>
    /// The part menu follows the stored pictures
    /// </summary>
    /// <param name="removed">The picture that left, or null when one was added</param>
    protected override void StoredDataChanged(ScienceData removed)
    {
        UpdateEvents();
    }

    #endregion
}