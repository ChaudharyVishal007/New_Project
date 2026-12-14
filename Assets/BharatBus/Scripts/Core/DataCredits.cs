using System.Text;

namespace BharatBus
{
    /// <summary>
    /// Third-party data and assets used in the game, with the attribution each licence asks for.
    /// <see cref="MapAttribution"/> is shown on screen whenever the map is visible (ODbL);
    /// <see cref="FullText"/> is for a Credits / Data Sources screen (main menu, pause menu).
    /// Keep Docs/CREDITS.md in sync when adding a source.
    /// </summary>
    public static class DataCredits
    {
        public struct Entry
        {
            public string what, source, licence, attribution, url;
            public Entry(string what, string source, string licence, string attribution, string url)
            { this.what = what; this.source = source; this.licence = licence; this.attribution = attribution; this.url = url; }
        }

        /// <summary>Short line for the HUD while driving.</summary>
        public const string MapAttribution = "Map © OpenStreetMap contributors · Buildings © Microsoft (ODbL) · Elevation © DLR/Airbus, Copernicus";

        public static readonly Entry[] All =
        {
            new Entry("Roads, bus stations, bus stops, building outlines, place names",
                      "OpenStreetMap", "Open Database License (ODbL) 1.0",
                      "© OpenStreetMap contributors", "https://www.openstreetmap.org/copyright"),
            new Entry("Building footprints where OpenStreetMap has none",
                      "Microsoft Global ML Building Footprints", "Open Database License (ODbL) 1.0",
                      "Building footprints © Microsoft", "https://github.com/microsoft/GlobalMLBuildingFootprints"),
            new Entry("Terrain elevation (Copernicus DEM GLO-30)",
                      "Copernicus DEM, European Union / ESA", "Copernicus DEM licence (free use with attribution)",
                      "© DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved",
                      "https://spacedata.copernicus.eu/collections/copernicus-digital-elevation-model"),
            new Entry("Ground, rock, asphalt, plaster, metal, stone-wall and tree textures; sky HDRI",
                      "Poly Haven", "CC0 1.0 (public domain, attribution not required)",
                      "Textures and HDRI from Poly Haven (polyhaven.com)", "https://polyhaven.com/license"),
            new Entry("Fonts used to draw sign, milestone and station-board textures",
                      "Noto Sans, Noto Sans Devanagari (Google)", "SIL Open Font License 1.1",
                      "Noto fonts © Google, SIL OFL 1.1", "https://openfontlicense.org"),
        };

        public static string FullText()
        {
            var sb = new StringBuilder("DATA SOURCES & CREDITS\n\n");
            foreach (var e in All)
                sb.Append(e.what).Append('\n').Append("  ").Append(e.attribution).Append('\n')
                  .Append("  ").Append(e.source).Append(" — ").Append(e.licence).Append('\n').Append("  ").Append(e.url).Append("\n\n");
            sb.Append("Bus model, buildings, signs and road furniture are original procedural content made for Bharat Bus Simulator.\n");
            sb.Append("Station and town appearance is an approximation based on map data and satellite imagery; it is not an official reproduction.");
            return sb.ToString();
        }
    }
}
