using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Runs <see cref="VehicleSystemsModel"/> (air, fuel, coolant) from the live bus every frame (P3-04).
    /// Session only: levels are not saved (no SaveData schema change). Warnings go to the toast once per episode.
    /// Consequence: when the tank runs dry the engine stops and will not restart until fuel is added.
    /// Brief 4 (2026-12-21): two air circuits; each axle's service brakes weaken as its circuit empties, and the spring
    /// brakes apply as air is lost (and stay on after a stop until the compressor refills). Only brake torque changes
    /// (BusController.frontServiceAir / rearServiceAir / springBrake01); steering and handling (B3) are untouched.
    /// </summary>
    public class BusSystems : MonoBehaviour
    {
        public VehicleSystemsConfig config = new VehicleSystemsConfig();
        public BusController bus;
        public BusDoor door;

        /// <summary>The model; created in Awake. Tests may replace it.</summary>
        public VehicleSystemsModel Model { get; set; }

        bool doorMoved, warnedAir, warnedFuel, warnedHot, warnedEmpty, warnedSpring;

        void Awake()
        {
            if (!bus) bus = GetComponent<BusController>();
            if (!door) door = GetComponent<BusDoor>();
            Model = new VehicleSystemsModel(config);
        }

        void OnEnable() { if (door) door.OnDoorChanged += DoorChanged; }
        void OnDisable() { if (door) door.OnDoorChanged -= DoorChanged; }
        void DoorChanged(bool open) => doorMoved = true;

        void Update()
        {
            if (!bus || Model == null) return;
            var inp = BusInput.I;
            Model.Step(new VehicleSystemsModel.Inputs
            {
                engineRunning = bus.Engine == BusController.EngineState.Running,
                rpm = bus.Rpm, load01 = bus.EngineLoad, speedMs = Mathf.Abs(bus.ForwardSpeed),
                brake01 = inp ? inp.Brake : 0f, handbrake = inp && inp.Handbrake, doorMoved = doorMoved, stationary = bus.SpeedKmh < 1f,
            }, Time.deltaTime);
            doorMoved = false;
            // brief 4: the air brakes act on the bus (B3 handling untouched: only brake torque)
            bus.frontServiceAir = Model.FrontService01; bus.rearServiceAir = Model.RearService01; bus.springBrake01 = Model.Spring01;

            if (Model.Empty && bus.Engine == BusController.EngineState.Running) bus.StopEngine();
            if (Model.Empty && bus.Engine == BusController.EngineState.Starting) bus.StopEngine();

            Warn(ref warnedAir, Model.LowAir, Model.AirBar > config.lowAirWarning + 0.5f, "LOW AIR PRESSURE — wait for the compressor before driving", MsgKind.Bad);
            Warn(ref warnedSpring, Model.SpringApplied, !Model.SpringApplied, "SPRING BRAKES ON — not enough air. Wait for the compressor", MsgKind.Bad);
            Warn(ref warnedFuel, Model.LowFuel, Model.Fuel01 > config.lowFuel01 + 0.02f, "Low fuel", MsgKind.Warn);
            Warn(ref warnedHot, Model.Overheat, Model.CoolantC < config.overheatWarning - 5f, "ENGINE OVERHEATING — ease off", MsgKind.Bad);
            Warn(ref warnedEmpty, Model.Empty, !Model.Empty, "Out of fuel — engine stopped", MsgKind.Bad);
        }

        static void Warn(ref bool latched, bool on, bool clear, string msg, MsgKind kind)
        {
            if (on && !latched) { latched = true; GameManager.I?.Message(msg, kind); }
            else if (latched && clear) latched = false;
        }
    }
}
