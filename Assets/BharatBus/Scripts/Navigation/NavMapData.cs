using System;
using UnityEngine;

namespace BharatBus
{
    public enum NavRoadClass : byte { Major = 0, Primary = 1, Secondary = 2, Tertiary = 3, Minor = 4, Service = 5, Water = 6 }

    /// <summary>
    /// Offline navigation map, packaged with the game (no network, no third-party map tiles).
    /// Built by Editor "Bharat Bus/Navigation/Build Navigation Data" from the same OpenStreetMap extract
    /// (MapData/kangra.osm) and Copernicus DEM terrain the world was generated from, using the importer's
    /// exact projection, so map and world coincide.
    ///   lines / points: OSM road and river centre-lines in world XZ metres (REAL_DATA geometry,
    ///                   Douglas–Peucker simplified to 1.5 m).
    ///   junctions:      OSM nodes on the bus route where another drivable road meets it, with the
    ///                   direction of every other branch (REAL_DATA topology).
    ///   places:         OSM place=* nodes (names as tagged).
    ///   relief:         hillshade + elevation tint rendered from the game terrain (DERIVED).
    /// </summary>
    [CreateAssetMenu(menuName = "Bharat Bus/Navigation Map Data")]
    public class NavMapData : ScriptableObject
    {
        [Serializable] public struct Line { public long osmId; public NavRoadClass cls; public string name, refTag; public int start, count; }
        [Serializable] public struct Branch { public Vector2 dir; public NavRoadClass cls; public string name; }
        [Serializable] public struct Junction { public long nodeId; public Vector2 pos; public int branchStart, branchCount; }
        [Serializable] public struct Place { public string name, kind; public Vector2 pos; }

        [TextArea] public string source = "";
        [Tooltip("Elevation above sea level at world y = 0 (m). World heights come from the Copernicus GLO-30 DEM.")]
        public float elevationDatum;
        public Rect bounds;                       // world XZ covered by the data

        public Line[] lines = new Line[0];
        public Vector2[] points = new Vector2[0];
        public Junction[] junctions = new Junction[0];
        public Branch[] branches = new Branch[0];
        public Place[] places = new Place[0];

        [Header("Relief (DERIVED from the game terrain)")]
        public Texture2D relief;
        public Rect reliefRect;                   // world XZ the texture covers
        public float reliefMinElevation, reliefMaxElevation;

        [Header("Build check")]
        public long[] routeWayIds = new long[0];
        [Tooltip("Mean / max distance between projected OSM route nodes and the in-game RoutePath (m).")]
        public float projectionCheckMeanM, projectionCheckMaxM;
    }
}
