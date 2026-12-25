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
using Contracts;
using FinePrint;
using FinePrint.Utilities;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;

namespace LtScience.CareerContracts.StoryContracts;

/// <summary>
/// The area on the map in which the anomaly of a story contract is: a circle on the surface, with a stock waypoint in its center to navigate to.
/// The anomaly is somewhere in the circle but never in the center, so the player still has to search for it with the radio.
/// </summary>
internal class SearchArea : MonoBehaviour
{
    /// <summary>
    /// The largest radius of the area on a small moon, as a share of the radius of the moon
    /// </summary>
    private const double MaxBodyShare = 0.3;

    // How far the anomaly is from the center, as a share of the radius of the area
    private const double MinOffset = 0.3;
    private const double MaxOffset = 0.9;

    // The circle: its points, its height above the terrain as a share of the radius of the body (the planet on the map is less detailed than the
    // terrain and would cover it), and in pixels its width and the size below which it is too far away to show
    private const int Points = 72;
    private const double Lift = 0.005;
    private const float LineWidth = 2.5f;
    private const float MinPixels = 8f;

    /// <summary>
    /// The layer of the planets on the map, so the far side of a planet hides the circle
    /// </summary>
    private const int ScaledSceneryLayer = 10;

    /// <summary>
    /// The stock icon of the waypoint
    /// </summary>
    private const string Icon = "dish";

    private readonly Vector3[] _positions = new Vector3[Points];

    // Latitude, longitude and height in m of each point of the circle
    private readonly double[] _latitudes = new double[Points];
    private readonly double[] _longitudes = new double[Points];
    private readonly double[] _heights = new double[Points];

    private CelestialBody _body;
    private LineRenderer _line;
    private double _radius;

    /// <summary>
    /// The stock waypoint in the center
    /// </summary>
    private Waypoint _waypoint;

    /// <summary>
    /// Whether the waypoint is on the map already
    /// </summary>
    private bool _hasWaypoint;

    /// <summary>
    /// Shows the area for a contract, in flight (on the map) and in the tracking station
    /// </summary>
    /// <param name="contract">The contract; its seed places the area, so it stays the same after loading</param>
    /// <param name="body">The planet or moon</param>
    /// <param name="anomaly">The anomaly to hide in the area</param>
    /// <param name="radius">The radius of the area in m; smaller on a small moon</param>
    /// <returns>The area, or null in other scenes and when there is no such anomaly</returns>
    internal static SearchArea Create(Contract contract, CelestialBody body, PQSSurfaceObject anomaly, double radius)
    {
        if (body == null || anomaly == null || (!HighLogic.LoadedSceneIsFlight && HighLogic.LoadedScene != GameScenes.TRACKSTATION))
            return null;

        SearchArea area = new GameObject("LTech search area") { layer = ScaledSceneryLayer }.AddComponent<SearchArea>();
        area.Setup(contract, body, anomaly, radius);

        return area;
    }

    /// <summary>
    /// Takes the area off the map
    /// </summary>
    internal void Remove()
    {
        if (_hasWaypoint)
        {
            if (HighLogic.LoadedSceneIsFlight)
                NavWaypoint.DeactivateIfWaypoint(_waypoint);

            WaypointManager.RemoveWaypoint(_waypoint);
            _hasWaypoint = false;
        }

        Destroy(gameObject);
    }

    /// <summary>
    /// Follows the planet after KSP moved everything on the map for this frame
    /// </summary>
    internal void Awake()
    {
        TimingManager.LateUpdateAdd(TimingManager.TimingStage.BetterLateThanNever, UpdateArea);
    }

    /// <summary>
    /// Stops following the planet
    /// </summary>
    internal void OnDestroy()
    {
        TimingManager.LateUpdateRemove(TimingManager.TimingStage.BetterLateThanNever, UpdateArea);
    }

    /// <summary>
    /// Places the area and prepares the circle and the waypoint
    /// </summary>
    /// <param name="contract">The contract</param>
    /// <param name="body">The planet or moon</param>
    /// <param name="anomaly">The anomaly to hide in the area</param>
    /// <param name="radius">The radius of the area in m; smaller on a small moon</param>
    private void Setup(Contract contract, CelestialBody body, PQSSurfaceObject anomaly, double radius)
    {
        System.Random random = new(contract.MissionSeed);

        _body = body;
        _radius = Math.Min(radius, body.Radius * MaxBodyShare);

        // The position on the planet itself, so it is right however far away the planet is
        Vector3d direction = anomaly.PlanetRelativePosition.normalized;
        double distance = _radius * (MinOffset + (MaxOffset - MinOffset) * random.NextDouble());
        Vector3d center = Move(direction, random.NextDouble() * 2 * Math.PI, distance / body.Radius);

        for (int i = 0; i < Points; i++)
        {
            ToLatLon(Move(center, 2 * Math.PI * i / Points, _radius / body.Radius), out _latitudes[i], out _longitudes[i]);
            _heights[i] = CelestialUtilities.TerrainAltitude(body, _latitudes[i], _longitudes[i]) + body.Radius * Lift;
        }

        ToLatLon(center, out double latitude, out double longitude);

        _waypoint = new Waypoint
        {
            id = Icon,
            seed = contract.MissionSeed,
            name = Localizer.Format("#autoLOC_LTech_Story_SearchArea"),
            nodeCaption2 = contract.Title,
            celestialName = body.GetName(),
            latitude = latitude,
            longitude = longitude,
            isOnSurface = true,
            isNavigatable = true,
            contractReference = contract
        };
        _waypoint.SetFadeRange();

        // The circle has the color KSP gives the waypoint
        _line = gameObject.AddComponent<LineRenderer>();
        _line.sharedMaterial = WaypointManager.WaypointMaterial;
        _line.startColor = _line.endColor = SystemUtilities.RandomColor(contract.MissionSeed, 1f, 1f, 1f);
        _line.positionCount = Points;
        _line.loop = true;
        _line.useWorldSpace = true;
        _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _line.receiveShadows = false;
        _line.enabled = false;

        Log.Debug(string.Format(CultureInfo.InvariantCulture, "Search area on {0}: center {1:0.##}, {2:0.##}, radius {3:0} km, anomaly {4:0} km from the center", body.bodyName, latitude, longitude, _radius / 1000, distance / 1000));
    }

    /// <summary>
    /// Every frame: draws the circle while the map is open
    /// </summary>
    private void UpdateArea()
    {
        if (_line == null || _body == null)
            return;

        // The contracts can load before the map
        if (!_hasWaypoint && MapView.MapCamera != null)
        {
            WaypointManager.AddWaypoint(_waypoint);
            _hasWaypoint = true;
        }

        Camera mapCamera = PlanetariumCamera.Camera;
        bool isMapOpen = HighLogic.LoadedScene == GameScenes.TRACKSTATION || MapView.MapIsEnabled;

        if (!isMapOpen || mapCamera == null)
        {
            _line.enabled = false;
            return;
        }

        for (int i = 0; i < Points; i++)
            _positions[i] = ScaledSpace.LocalToScaledSpace(_body.GetWorldSurfacePosition(_latitudes[i], _longitudes[i], _heights[i]));

        // The size of one pixel at the circle (opposite points are half the points apart), to keep the line as wide on the screen at every zoom
        Vector3 center = (_positions[0] + _positions[Points / 2]) / 2f;
        float pixel = 2f * Vector3.Distance(mapCamera.transform.position, center) * Mathf.Tan(mapCamera.fieldOfView * Mathf.Deg2Rad / 2f) / Screen.height;

        _line.enabled = _radius * ScaledSpace.InverseScaleFactor >= pixel * MinPixels;
        _line.widthMultiplier = pixel * LineWidth;
        _line.SetPositions(_positions);
    }

    /// <summary>
    /// The place on a sphere some way from another one
    /// </summary>
    /// <param name="from">Where to start, seen from the middle of the sphere</param>
    /// <param name="bearing">The direction to go in, in radians from the north, through the west</param>
    /// <param name="angle">How far to go, in radians seen from the middle of the sphere</param>
    /// <returns>The place, seen from the middle of the sphere</returns>
    private static Vector3d Move(Vector3d from, double bearing, double angle)
    {
        Vector3d west = Vector3d.Cross(Vector3d.up, from);

        // On the pole itself every direction is as good
        west = west.magnitude < 1e-6 ? Vector3d.right : west.normalized;
        Vector3d north = Vector3d.Cross(from, west);

        return from * Math.Cos(angle) + (north * Math.Cos(bearing) + west * Math.Sin(bearing)) * Math.Sin(angle);
    }

    /// <summary>
    /// The latitude and longitude of a place
    /// </summary>
    /// <param name="direction">The place, seen from the middle of the planet; y points to the north pole and x to longitude 0</param>
    /// <param name="latitude">The latitude in degrees</param>
    /// <param name="longitude">The longitude in degrees</param>
    private static void ToLatLon(Vector3d direction, out double latitude, out double longitude)
    {
        latitude = Math.Asin(Math.Max(-1, Math.Min(1, direction.y))) * UtilMath.Rad2Deg;
        longitude = Math.Atan2(direction.z, direction.x) * UtilMath.Rad2Deg;
    }
}