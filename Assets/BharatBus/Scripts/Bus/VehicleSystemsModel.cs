using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>Tuning for <see cref="VehicleSystemsModel"/>. All values are APPROXIMATIONS of a 12 m diesel coach
    /// (no manufacturer data); they aim for plausible behaviour, not an exact vehicle.</summary>
    [Serializable]
    public class VehicleSystemsConfig
    {
        [Header("Air brakes (bar)")]
        public float airStart = 8.0f;
        public float compressorCutOut = 8.1f, compressorCutIn = 7.2f;
        [Tooltip("compressor fill rate at idle (bar/s); scales with rpm/idleRpm up to maxRpmFactor")]
        public float compressorIdleRate = 0.05f, maxRpmFactor = 3f, idleRpm = 600f;
        [Tooltip("bar used by a full (0 → 1) service brake application; releasing uses none")]
        public float brakeFullApplication = 0.35f;
        public float doorCycle = 0.08f, parkingRelease = 0.25f, leakPerSec = 0.002f;
        public float lowAirWarning = 5.5f;

        [Header("Fuel (litres)")]
        public float tankLitres = 250f, fuelStart01 = 0.7f;
        [Tooltip("L/h = idle + full * load * rpm/ratedRpm while the engine runs")]
        public float fuelIdleLph = 2.0f, fuelFullLph = 55f, ratedRpm = 2200f;
        public float lowFuel01 = 0.10f;

        [Header("Coolant (°C)")]
        public float coolantStart = 60f, ambient = 25f;
        [Tooltip("heating (°C/s) at idle and at full load × full rpm")]
        public float heatIdle = 0.12f, heatFull = 0.9f;
        [Tooltip("thermostat opens between these temperatures")]
        public float thermostatOpen = 82f, thermostatFull = 92f;
        [Tooltip("loss per °C above ambient (1/s): always, through the radiator when open, extra per m/s of road speed")]
        public float lossBase = 0.0004f, lossRadiator = 0.0105f, lossPerSpeed = 0.00012f;   // full load climb settles ~92 °C, idle ~84 °C
        public float overheatWarning = 105f;
    }

    /// <summary>
    /// Air pressure, fuel and coolant temperature for the bus (P3-04). A plain class (no Unity objects) so it can be
    /// stepped with fixed inputs in tests; <see cref="BusSystems"/> feeds it from the live bus each frame.
    /// Display and warnings only, plus one consequence: with an empty tank the engine stops (see BusSystems).
    /// </summary>
    public class VehicleSystemsModel
    {
        /// <summary>Inputs for one step.</summary>
        public struct Inputs
        {
            public bool engineRunning;
            public float rpm, load01, speedMs, brake01;
            public bool handbrake, doorMoved;
        }

        public readonly VehicleSystemsConfig cfg;
        public float AirBar { get; private set; }
        public float FuelLitres { get; private set; }
        public float CoolantC { get; private set; }
        public bool Compressing { get; private set; }
        public float FuelUsedLitres { get; private set; }
        public float Fuel01 => cfg.tankLitres > 0 ? FuelLitres / cfg.tankLitres : 0f;
        public bool LowAir => AirBar < cfg.lowAirWarning;
        public bool LowFuel => Fuel01 < cfg.lowFuel01;
        public bool Overheat => CoolantC > cfg.overheatWarning;
        public bool Empty => FuelLitres <= 0f;

        float lastBrake; bool lastHandbrake;

        public VehicleSystemsModel(VehicleSystemsConfig c)
        {
            cfg = c ?? new VehicleSystemsConfig();
            AirBar = cfg.airStart; FuelLitres = cfg.tankLitres * cfg.fuelStart01; CoolantC = cfg.coolantStart;
            lastHandbrake = true;
        }

        /// <summary>Refuel (litres added, clamped to the tank). Returns the litres actually added.</summary>
        public float AddFuel(float litres)
        {
            float add = Mathf.Clamp(litres, 0f, cfg.tankLitres - FuelLitres);
            FuelLitres += add; return add;
        }

        public void Step(Inputs i, float dt)
        {
            if (dt <= 0f) return;
            bool run = i.engineRunning && !Empty;

            // ---- air: compressor with governor hysteresis; brake applications, door cycles and parking release use air
            if (AirBar >= cfg.compressorCutOut) Compressing = false;
            else if (AirBar <= cfg.compressorCutIn) Compressing = true;
            if (run && Compressing)
                AirBar += cfg.compressorIdleRate * Mathf.Clamp(i.rpm / Mathf.Max(1f, cfg.idleRpm), 1f, cfg.maxRpmFactor) * dt;
            float applied = Mathf.Max(0f, Mathf.Clamp01(i.brake01) - lastBrake);
            AirBar -= applied * cfg.brakeFullApplication;
            if (i.doorMoved) AirBar -= cfg.doorCycle;
            if (lastHandbrake && !i.handbrake) AirBar -= cfg.parkingRelease;
            AirBar -= cfg.leakPerSec * dt;
            AirBar = Mathf.Clamp(AirBar, 0f, cfg.compressorCutOut + 0.2f);
            lastBrake = Mathf.Clamp01(i.brake01); lastHandbrake = i.handbrake;

            // ---- fuel
            if (run)
            {
                float lph = cfg.fuelIdleLph + cfg.fuelFullLph * Mathf.Clamp01(i.load01) * Mathf.Clamp01(i.rpm / cfg.ratedRpm);
                float used = Mathf.Min(FuelLitres, lph / 3600f * dt);
                FuelLitres -= used; FuelUsedLitres += used;
            }

            // ---- coolant: heat from combustion, loss through the block and (thermostat open) the radiator
            float heat = run ? cfg.heatIdle + cfg.heatFull * Mathf.Clamp01(i.load01) * Mathf.Clamp01(i.rpm / cfg.ratedRpm) : 0f;
            float open = Mathf.InverseLerp(cfg.thermostatOpen, cfg.thermostatFull, CoolantC);
            float k = cfg.lossBase + open * (cfg.lossRadiator + cfg.lossPerSpeed * Mathf.Max(0f, i.speedMs));
            CoolantC += (heat - k * (CoolantC - cfg.ambient)) * dt;
        }
    }
}
