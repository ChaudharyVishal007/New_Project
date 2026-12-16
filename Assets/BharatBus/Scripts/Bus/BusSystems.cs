using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Runs <see cref="VehicleSystemsModel"/> (air, fuel, coolant) from the live bus every frame (P3-04).
    /// Session only: levels are not saved (no SaveData schema change). Warnings go to the toast once per episode.
    /// Consequence: when the tank runs dry the engine stops and will not restart until fuel is added.
    /// Brakes are NOT weakened at low air (bus physics B3 untouched); low air is a warning only.
    /// </summary>
    public class BusSystems : MonoBehaviour
    {
        public VehicleSystemsConfig config = new VehicleSystemsConfig();
        public BusController bus;
        public BusDoor door;

        /// <summary>The model; created in Awake. Tests may replace it.</summary>
        public VehicleSystemsModel Model { get; set; }

        bool doorMoved, warnedAir, warnedFuel, warnedHot, warnedEmpty;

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
                brake01 = inp ? inp.Brake : 0f, handbrake = inp && inp.Handbrake, doorMoved = doorMoved,
            }, Time.deltaTime);
            doorMoved = false;

            if (Model.Empty && bus.Engine == BusController.EngineState.Running) bus.StopEngine();
            if (Model.Empty && bus.Engine == BusController.EngineState.Starting) bus.StopEngine();

            Warn(ref warnedAir, Model.LowAir, Model.AirBar > config.lowAirWarning + 0.5f, "LOW AIR PRESSURE — wait for the compressor before driving", MsgKind.Bad);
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
