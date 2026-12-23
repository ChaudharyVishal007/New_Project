using System;
using System.Collections.Generic;

namespace BharatBus
{
    public enum RouteDirection { Forward, Reverse }

    /// <summary>
    /// What the next drive is (P4-02): direction on the route, weather, time of day and crowd level.
    /// Set before the scene loads (shift selection); read by <see cref="RouteDirector"/> and the scene's systems.
    /// <see cref="Current"/> defaults to the original duty (Dharamshala → Kangra, day, clear), so an unset plan
    /// changes nothing.
    /// </summary>
    [Serializable]
    public class ShiftPlan
    {
        public string id = "fwd_day";
        public string title = "Dharamshala → Kangra";
        public RouteDirection direction = RouteDirection.Forward;
        /// <summary>Route variant to drive (Resources/Routes/&lt;id&gt;, P5-05); empty = the scene's own route
        /// (Dharamshala → Kangra, or its reverse with <see cref="direction"/>).</summary>
        public string routeId = "";
        public DayNightWeather.Weather weather = DayNightWeather.Weather.Clear;
        public float hour = 9f;
        public bool peakCrowds;
        /// <summary>Career level that unlocks this shift (design/gdd/career.md §3.3).</summary>
        public int requiredLevel = 1;

        /// <summary>A duty that is not about rain or mist: the weather changes by itself on the way (<see cref="AutoWeather"/>).</summary>
        public bool ChangingWeather => weather == DayNightWeather.Weather.Clear;

        public bool Night => hour < 6f || hour >= 19f;

        /// <summary>The plan for the drive being loaded. Never null.</summary>
        public static ShiftPlan Current { get; set; } = new ShiftPlan();

        /// <summary>True for a career drive (earns XP and reputation from P4-03), false for free drive.</summary>
        public static bool CareerMode { get; set; } = true;

        /// <summary>Career shifts in unlock order (design/gdd/career.md §3.3). Free drive may pick any of them.</summary>
        public static readonly List<ShiftPlan> Catalog = new List<ShiftPlan>
        {
            new ShiftPlan { id = "fwd_day",   title = "Dharamshala → Kangra",          requiredLevel = 1 },
            new ShiftPlan { id = "rev_day",   title = "Kangra → Dharamshala",          direction = RouteDirection.Reverse, requiredLevel = 2 },
            new ShiftPlan { id = "fwd_rain",  title = "Dharamshala → Kangra, rain",    weather = DayNightWeather.Weather.Rain, requiredLevel = 2 },
            new ShiftPlan { id = "fwd_eve",   title = "Dharamshala → Kangra, evening", hour = 18.5f, requiredLevel = 3 },
            new ShiftPlan { id = "rev_night", title = "Kangra → Dharamshala, night",   direction = RouteDirection.Reverse, hour = 21f, requiredLevel = 3 },
            new ShiftPlan { id = "fwd_mist",  title = "Dharamshala → Kangra, mist",    weather = DayNightWeather.Weather.Mist, hour = 7.5f, requiredLevel = 4 },
            new ShiftPlan { id = "rev_peak",  title = "Kangra → Dharamshala, peak hour", direction = RouteDirection.Reverse, hour = 8.5f, peakCrowds = true, requiredLevel = 4 },
            new ShiftPlan { id = "fwd_night_rain", title = "Dharamshala → Kangra, night rain", weather = DayNightWeather.Weather.Rain, hour = 21.5f, requiredLevel = 5 },
            new ShiftPlan { id = "rev_night_mist", title = "Kangra → Dharamshala, night mist", direction = RouteDirection.Reverse, weather = DayNightWeather.Weather.Mist, hour = 22f, requiredLevel = 5 },
        };

        /// <summary>
        /// P5-05 (design/gdd/routes.md): shifts on the extra routes from the ISBT. NOT in <see cref="Catalog"/> (not shown
        /// in the SHIFTS panel) until their routes pass the route validation and an end-to-end drive
        /// (Docs/ROUTE_VALIDATION.md); then move them into the catalog. Tests reach them through <see cref="Find"/>.
        /// </summary>
        public static readonly List<ShiftPlan> ParkedRouteShifts = new List<ShiftPlan>
        {
            new ShiftPlan { id = "fatehpur_out", title = "Dharamshala → Fatehpur",  routeId = "isbt_fatehpur", requiredLevel = 1 },
            new ShiftPlan { id = "gharoh_out",   title = "Dharamshala → Gharoh",    routeId = "isbt_gharoh",   requiredLevel = 1 },
            new ShiftPlan { id = "fatehpur_ret", title = "Fatehpur → Dharamshala",  routeId = "fatehpur_isbt", requiredLevel = 2 },
            new ShiftPlan { id = "gharoh_ret",   title = "Gharoh → Dharamshala",    routeId = "gharoh_isbt",   requiredLevel = 2 },
        };

        public static ShiftPlan Find(string id) => Catalog.Find(p => p.id == id) ?? ParkedRouteShifts.Find(p => p.id == id);
    }
}
