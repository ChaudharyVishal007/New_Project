using UnityEngine;

namespace BharatBus
{
    /// <summary>Where a generated thing comes from. Approximations must never be presented as real-world data.</summary>
    public enum DataClass
    {
        RealData,       // taken directly from OSM / DEM (road path, stop position, footprint, elevation)
        Derived,        // computed from real data (road mesh, terrain cut, route distance, bridge deck)
        Approximation   // made up because the source has no detail (facades, sign artwork, vegetation layout)
    }

    /// <summary>Labels a generated object (and its children) with its data provenance.</summary>
    public class DataSource : MonoBehaviour
    {
        public DataClass dataClass = DataClass.Derived;
        [TextArea] public string note;
    }
}
