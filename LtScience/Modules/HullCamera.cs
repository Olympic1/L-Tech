/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2018, Arne Peirs (Olympic1)
 * Copyright © 2016-2018, Jonathan Bayer (linuxgurugamer)
 * 
 * Kerbal Space Program is Copyright © 2011-2018 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 * 
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2018, Arne Peirs (Olympic1)
 * 
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System;
using System.Collections.Generic;
using System.IO;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;

using static LtScience.Addon;

namespace LtScience.Modules
{
    /// <summary>
    /// External camera part: switches the flight camera to the part's view, takes a screenshot
    /// as a science experiment (more science when an anomaly is in view), and can detect anomalies.
    /// </summary>
    internal class HullCamera : ModuleScienceExperiment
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

        // Each picture uses 1 CameraFilm from this part
        [KSPField(isPersistant = false)]
        public bool usesFilm = false;

        // Multipliers for the science value and data size of a picture
        [KSPField]
        public float picScienceVal = 1f;

        [KSPField]
        public float picDataVal = 1f;

        // Prefix of the experiment id; the subject (space or anomaly) is appended
        [KSPField]
        public string specialExperimentName = "photo-";


        // Camera properties; static because only one camera can be looked through at a time
        private static readonly List<HullCamera> _cameras = new List<HullCamera>();
        private static HullCamera _currentCamera;
        private readonly float cameraClip = 0.01f;
        private readonly float cameraFoV = 60f;
        private bool ltCamActive;

        // FlightCamera properties, saved to restore the normal view afterwards (only valid while _mainSaved)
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
        private static  string folder;
        private int _cnt;
        private string _screenshotFile = string.Empty;
        private bool _takingPic;
        private bool _tookPic;
        private float _timer;

        // The vessel whose destroy event we listen to (a part can change vessel by docking or decoupling)
        private Vessel _registeredVessel;
        #endregion

        #region Methods

        // Screenshots go to <KSP>/Screenshots/LTech/
        void Start()
        {
            folder = KSPUtil.ApplicationRootPath + "Screenshots/LTech/";
            Log.Info("folder: " + folder);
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

        // Puts the flight camera back as it was and follows the active vessel again. Only when it was
        // taken over: a picture by action group, without looking through the camera, changes nothing.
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

                if (Camera.main != null)
                    Camera.main.nearClipPlane = _origClip;

                _origParent = null;
                _mainSaved = false;
            }

            if (_currentCamera != null)
                _currentCamera.ltCamActive = false;

            _currentCamera = null;
        }

        private static void LeaveCamera()
        {
            if (_currentCamera == null)
                return;

            ToMainCamera();
        }

        // Toggles looking through this camera; FixedUpdate does the actual camera move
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
        }

        // Shows the nearest anomaly on the current body and its distance
        private void DetectAnomalies()
        {
            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_001"));
            PQSSurfaceObject[] anomalies = vessel.mainBody.pqsSurfaceObjects;

            if (anomalies != null)
            {
                GetClosestAnomaly(anomalies, out double nearest, out PQSSurfaceObject anomaly);

                if (anomaly != null)
                {
                    // The internal name is logged: photo experiments are defined as photo-<body>-<internal name>
                    Log.Info("Nearest anomaly: " + vessel.mainBody.name + "-" + anomaly.SurfaceObjectName);
                    Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_002", DisplayName(anomaly), nearest.ToString("N0")));
                }
            }
            else
            {
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_003"));
            }
        }

        // The anomaly's localized name ("Island Airfield"), or its internal name when it has none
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

        // Turns the picture into science: a plain "space" picture, or an anomaly picture when one is
        // within 2.5 km and in front of the camera (worth more the closer and better aimed it is)
        private void DoExperiment()
        {
            string expId = "Space";
            string expName = Localizer.Format("#autoLOC_LTech_Hullcam_012");
            float expValue = picScienceVal;
            float expData = picDataVal;

            PQSSurfaceObject[] anomalies = vessel.mainBody.pqsSurfaceObjects;
            GetClosestAnomaly(anomalies, out double nearest, out PQSSurfaceObject anomaly);

            if (anomaly != null && nearest < 2500)
            {
                // Where the camera looks, as set up in FixedUpdate: cameraPosition and cameraForward are local to the camera transform.
                // (Adding the world part.transform.up to the local cameraForward only found an anomaly by chance.)
                Transform mount = cameraTransformName.Length > 0 ? part.FindModelTransform(cameraTransformName) ?? part.transform : part.transform;
                Vector3d eye = mount.TransformPoint(cameraPosition);
                Vector3d look = mount.TransformDirection(cameraForward).normalized;
                Vector3d toAnomaly = ((Vector3d)anomaly.transform.position - eye).normalized;

                // Inside the field of view (half of it to each side, at least 15 degrees)
                double halfView = Math.Max(15.0, cameraFoV / 2.0);
                double angle = Vector3d.Angle(look, toAnomaly);
                double aim = 1.0 - angle / halfView;

                if (angle < halfView)
                {
                    expId = $"{vessel.mainBody.name}-{anomaly.SurfaceObjectName}";
                    // Up to 10 times a plain picture: close by and well aimed (at least a plain picture's worth)
                    expValue = Math.Max(1f, (float)((2500.0 - nearest) / 2500.0 * aim * 10.0)) * picScienceVal;
                    expName = DisplayName(anomaly);

                    // Without a photo-<body>-<anomaly> definition the picture still gives science, but no own result text
                    if (ResearchAndDevelopment.GetExperiment(specialExperimentName + expId) == null)
                        Log.Warning("No photo experiment defined for anomaly " + expId + " (" + specialExperimentName + expId + ")");
                    expData = 20f * picDataVal;
                    Log.Info("Anomaly in the picture: " + expId + ", " + nearest.ToString("0") + " m, aim " + aim.ToString("0.00"));
                }
                else
                    Log.Info("Anomaly " + vessel.mainBody.name + "-" + anomaly.SurfaceObjectName + " is " + nearest.ToString("0") + " m away but not in view");
            }

            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_004", expName, expValue.ToString("0.##")));

            // Reuse the stock experiment flow with a subject made for this picture
            experiment.id = specialExperimentName + expId;
            experiment.experimentTitle = expName;
            experiment.baseValue = expValue;
            experiment.dataScale = expData;
            base.DeployExperiment();
        }

        // Starts taking a picture (LateUpdate continues it), if there is film when needed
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

        // Saves a screenshot to a new numbered file, with the UI hidden if that setting is on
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
                string sName = $"Screenshot_{_cnt}";
                pngName = $"{Path.GetFullPath(folder)}{sName}.png";
            } while (File.Exists(pngName));

            if (Settings.hideUiOnScreenshot)
                GameEvents.onHideUI.Fire();

            _tookPic = true;
            _screenshotFile = pngName;
            ScreenCapture.CaptureScreenshot(pngName, resolution);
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



        [KSPEvent(guiActive = true, guiName = "#autoLOC_LTech_Hullcam_008")]
        public void DetectAnomaliesEvent()
        {
            DetectAnomalies();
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

        [KSPAction("#autoLOC_LTech_Hullcam_008")]
        public void DetectAnomaliesAction(KSPActionParam param)
        {
            DetectAnomalies();
        }

        #endregion

        #region Event Handlers

        // Leaves the camera when the viewed vessel gets too far away, and runs the picture sequence:
        // screenshot after 0.1 s, back to the normal camera and science after the shutter time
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

            // Picture done: show the UI again, once (firing it every frame made F2 useless afterwards)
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

        // Updates the part menu and, while this camera is active, keeps the flight camera attached to the part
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
                Events["DetectAnomaliesEvent"].guiActive = false;
                ltCamActive = false;
                CleanUp();
                return;
            }

            // The stock camera keys take you out of the camera view
            if (GameSettings.CAMERA_RESET.GetKeyDown() || GameSettings.CAMERA_NEXT.GetKeyDown())
                LeaveCamera();


            Events["ActivateCameraEvent"].guiName = ltCamActive ? Localizer.Format("#autoLOC_LTech_Hullcam_009") : Localizer.Format("#autoLOC_LTech_Hullcam_006");
            Events["TakePictureEvent"].guiActive = ltCamActive;
            HideStockDeploy();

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
            _cam.SetFoV(cameraFoV);
            Camera.main.nearClipPlane = cameraClip;

            OnFixedUpdate();
        }

        // Registers the camera and makes sure the view is restored when the part or vessel goes away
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

            if (part.State == PartStates.DEAD)
            {
                Events["ActivateCameraEvent"].guiActive = false;
                Events["TakePictureEvent"].guiActive = false;
                Events["DetectAnomaliesEvent"].guiActive = false;
            }

            base.OnStart(state);

            // The stock deploy button and action would skip the film check and the screenshot: pictures go through BeginPic
            HideStockDeploy();
        }

        private void HideStockDeploy()
        {
            BaseEvent deploy = Events["DeployExperiment"];
            if (deploy != null)
            {
                deploy.guiActive = false;
                deploy.guiActiveUnfocused = false;
                deploy.guiActiveEditor = false;
            }

            BaseAction deployAction = Actions["DeployAction"];
            if (deployAction != null)
                deployAction.active = false;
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

        // Unregisters the camera and returns to the normal view if it was being looked through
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


        public new void OnDestroy()
        {
            // Without this, destroyed cameras stay registered and are called again on later scene changes
            GameEvents.onGameSceneLoadRequested.Remove(OnGameSceneLoadRequested);
            if (_registeredVessel != null)
                _registeredVessel.OnJustAboutToBeDestroyed -= CleanUp;
            if (part != null)
            {
                part.OnJustAboutToBeDestroyed -= CleanUp;
                part.OnEditorDestroy -= CleanUp;
            }
            CleanUp();

            // Hidden with "new", so Unity only calls this one: let the stock experiment clean up too
            base.OnDestroy();
        }

        public override string GetInfo()
        {
            return usesFilm ? Localizer.Format("#autoLOC_LTech_Hullcam_010") : Localizer.Format("#autoLOC_LTech_Hullcam_011");
        }

        #endregion
    }
}
