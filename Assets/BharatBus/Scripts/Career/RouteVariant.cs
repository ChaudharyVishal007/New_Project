using System;
using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// One more drivable route in the Kangra world (P5-05, design/gdd/routes.md), built in the Editor by
    /// "Bharat Bus/Routes/Build Route Variants" from the same OSM extract and road meshes as the main route.
    /// When a shift names it (<see cref="ShiftPlan.routeId"/>), <see cref="RouteDirector"/> swaps the scene's route,
    /// stops, arrival zone and navigation junctions for this data at play time; the scene asset is not modified.
    ///   points / pointRoad / roads: path over real OSM ways (REAL_DATA), every OSM node kept, curve and heights from the
    ///                               built road surface (DERIVED), in the RoutePath's local space
    ///   stops:                      real OSM highway=bus_stop nodes within 30 m of the path (REAL_DATA position, name, id;
    ///                               distance and side DERIVED)
    ///   junctions / branches:       OSM nodes of the route where another drivable road meets it (REAL_DATA topology)
    /// </summary>
    [CreateAssetMenu(menuName = "Bharat Bus/Route Variant")]
    public class RouteVariant : ScriptableObject
    {
        [Serializable]
        public class Stop
        {
            public string name, hindiName;
            public long osmId, wayId;
            public bool named;
            public double latitude, longitude;
            /// <summary>Distance along this route (m) and side of the OSM node (negative = left of travel).</summary>
            public float s, lateral;
        }

        public string id = "";
        public string routeName = "";
        public string origin = "", destination = "";
        [Tooltip("True when the route starts inside Dharamshala ISBT (its station stop is kept as stop 1).")]
        public bool startsAtIsbt;
        [Tooltip("True when the route ends inside Dharamshala ISBT (its station stop is the last stop).")]
        public bool endsAtIsbt;
        public float lengthM;
        public List<Vector3> points = new List<Vector3>();
        public List<int> pointRoad = new List<int>();
        public List<RoutePath.RoadInfo> roads = new List<RoutePath.RoadInfo>();
        public List<Stop> stops = new List<Stop>();
        public NavMapData.Junction[] junctions = new NavMapData.Junction[0];
        public NavMapData.Branch[] branches = new NavMapData.Branch[0];
        [TextArea] public string source = "";
    }
}
