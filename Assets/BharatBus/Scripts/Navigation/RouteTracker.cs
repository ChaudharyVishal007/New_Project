using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Where the player's bus is on the main route (P2-02): distance along it, lateral offset, distance from it. Traffic
    /// uses it to keep its window around the player and to see the bus ahead. Split out of PassengerManager (P3), which
    /// is not in the scene yet; PassengerManager keeps its own copy for passengers.
    /// Usage: put on the bus root; read <c>RouteTracker.Player.RouteS</c>.
    /// </summary>
    public class RouteTracker : MonoBehaviour
    {
        public static RouteTracker Player { get; private set; }
        public float RouteS { get; private set; }
        public float RouteLateral { get; private set; }
        public float DistanceFromRoute { get; private set; }
        int hint = -1;

        void Awake() { Player = this; }
        void OnDestroy() { if (Player == this) Player = null; }

        void Update() => Refresh();

        /// <summary>Re-project now (tests call it after teleporting the bus).</summary>
        public void Refresh()
        {
            var r = RoutePath.Main; if (!r) return;
            RouteS = r.Project(transform.position, ref hint, out float lat, out float dist);
            RouteLateral = lat; DistanceFromRoute = dist;
        }
    }
}
