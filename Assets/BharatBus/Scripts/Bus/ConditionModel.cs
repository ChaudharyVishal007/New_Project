using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Wear, effect and price formulas for bus condition (P5-03, design/gdd/maintenance.md §4 and §7). Pure functions;
    /// every coefficient is a tuning knob. Conditions are in % (100 = new); body damage 0–100.
    /// Example: <c>ConditionModel.BrakeWear(1000f, 0.5f)</c> = 0.77 % for 1 km at half brake.
    /// </summary>
    public static class ConditionModel
    {
        public const float BrakeBase = 0.00002f, BrakeHard = 0.003f;          // % per metre; × brake²
        public const float TyreBase = 0.00015f, TyreCorner = 0.0008f, TyreCornerFrom = 2f;   // % per metre; × (a_lat − 2 m/s²)
        public const float EngineBase = 0.0001f, EngineOverRev = 0.01f, OverRevFrom = 0.92f; // % per metre; % per second over 92 % rpm
        public const float BrakeFloor = 0.55f, TyreFloor = 0.70f, EngineFloor = 0.75f;
        public const float WarnSoon = 30f, WarnWorn = 15f;
        public const int PriceBrakes = 30, PriceTyres = 45, PriceEngine = 90, PriceBody = 60;   // ₹ per % restored / per damage point
        /// <summary>A step longer than this is a teleport (ResetTo), not driving.</summary>
        public const float MaxStepMetres = 5f;

        public static float BrakeWear(float metres, float brake01) => metres * (BrakeBase + BrakeHard * brake01 * brake01);
        public static float TyreWear(float metres, float latAccel) => metres * (TyreBase + TyreCorner * Mathf.Max(0f, Mathf.Abs(latAccel) - TyreCornerFrom));
        public static float EngineWear(float metres, float seconds, float rpm01) => metres * EngineBase + (rpm01 > OverRevFrom ? EngineOverRev * seconds : 0f);

        public static float BrakeFactor(float brakes) => BrakeFloor + (1f - BrakeFloor) * Mathf.Clamp01(brakes / 100f);
        public static float GripFactor(float tyres) => TyreFloor + (1f - TyreFloor) * Mathf.Clamp01(tyres / 100f);
        public static float EngineFactor(float engine) => EngineFloor + (1f - EngineFloor) * Mathf.Clamp01(engine / 100f);

        public enum Part { Brakes, Tyres, Engine, Body }
        public static readonly Part[] Parts = { Part.Brakes, Part.Tyres, Part.Engine, Part.Body };
        public static string NameOf(Part p) => p == Part.Body ? "Body" : p.ToString();

        /// <summary>Condition shown for a part: % health (body = 100 − damage).</summary>
        public static float Health(SaveData.VehicleCondition c, Part p) =>
            p == Part.Brakes ? c.brakes : p == Part.Tyres ? c.tyres : p == Part.Engine ? c.engine : 100f - c.damage;

        /// <summary>₹ to restore a part to new.</summary>
        public static int RepairCost(SaveData.VehicleCondition c, Part p) => p switch
        {
            Part.Brakes => Mathf.CeilToInt((100f - c.brakes) * PriceBrakes),
            Part.Tyres => Mathf.CeilToInt((100f - c.tyres) * PriceTyres),
            Part.Engine => Mathf.CeilToInt((100f - c.engine) * PriceEngine),
            _ => Mathf.CeilToInt(c.damage * PriceBody),
        };

        public static int ServiceCost(SaveData.VehicleCondition c)
        { int s = 0; foreach (var p in Parts) s += RepairCost(c, p); return s; }

        /// <summary>Restores a part to new.</summary>
        public static void Repair(SaveData.VehicleCondition c, Part p)
        {
            if (p == Part.Brakes) c.brakes = 100f; else if (p == Part.Tyres) c.tyres = 100f; else if (p == Part.Engine) c.engine = 100f; else c.damage = 0f;
        }
    }
}
