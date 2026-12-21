using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Single place for all driving input: keyboard, gamepad, on-screen buttons and tilt.
    /// Uses the classic Input Manager, so set Project Settings > Player > Active Input Handling = "Both".
    /// Steer: -1 = full left, +1 = full right.
    /// </summary>
    public class BusInput : MonoBehaviour
    {
        public static BusInput I { get; private set; }

        [Header("Output (read by the bus)")]
        public float Throttle;
        public float Brake;
        public float Steer;
        public bool Handbrake;

        [Header("Feel")]
        public float steerSpeed = 2.6f;
        public float steerReturnSpeed = 4f;
        public float tiltSensitivity = 2.2f;

        // set by MobileButton / steering slider
        [NonSerialized] public bool mLeft, mRight, mAccel, mBrake, mHandbrake;
        /// <summary>Pedal depth used while <see cref="mBrake"/> is held (0–1; 1 = full). For partial braking (tests, analogue pedals). P5-03.</summary>
        [NonSerialized] public float mBrakeAmount = 1f;
        [NonSerialized] public float mSteerSlider;     // -1..1 from on-screen wheel, NaN when unused
        [NonSerialized] public bool sliderActive;

        public event Action OnDoor, OnHornDown, OnHornUp, OnCamera, OnLights, OnWeather, OnPause, OnIndicatorLeft, OnIndicatorRight, OnHazard, OnEngine;

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        void Update()
        {
            // P6-05: keys come from KeyBindings (remappable); arrows and Escape are fixed. Nothing while a key is being bound.
            bool kb = !KeyBindingsPanel.I || !KeyBindingsPanel.I.IsOpen;
            bool left = (kb && (KeyBindings.Held(GameKey.SteerLeft) || Input.GetKey(KeyCode.LeftArrow))) || mLeft;
            bool right = (kb && (KeyBindings.Held(GameKey.SteerRight) || Input.GetKey(KeyCode.RightArrow))) || mRight;
            float target = (right ? 1f : 0f) - (left ? 1f : 0f);

            // gamepad stick (keyboard is excluded because we read keys above)
            float pad = Input.GetAxisRaw("Horizontal");
            if (Mathf.Abs(pad) > 0.15f && !left && !right) target = pad;

            int mode = SaveData.Current.steeringMode;
            if (mode == 1 && Application.isMobilePlatform)
                target = Mathf.Clamp(Input.acceleration.x * tiltSensitivity, -1f, 1f);
            if (mode == 2 && sliderActive)
                target = mSteerSlider;

            float rate = Mathf.Approximately(target, 0f) ? steerReturnSpeed : steerSpeed;
            if (mode != 0) rate *= 3f; // analogue sources respond directly
            Steer = Mathf.MoveTowards(Steer, target, rate * Time.deltaTime);

            Throttle = ((kb && (KeyBindings.Held(GameKey.Accelerate) || Input.GetKey(KeyCode.UpArrow))) || mAccel) ? 1f : 0f;
            Brake = (kb && (KeyBindings.Held(GameKey.Brake) || Input.GetKey(KeyCode.DownArrow))) ? 1f : mBrake ? Mathf.Clamp01(mBrakeAmount) : 0f;
            Handbrake = (kb && KeyBindings.Held(GameKey.Handbrake)) || mHandbrake;

            if (!kb) return;
            if (KeyBindings.Down(GameKey.Door)) Door();
            if (KeyBindings.Down(GameKey.Horn)) HornDown();
            if (KeyBindings.Up(GameKey.Horn)) HornUp();
            if (KeyBindings.Down(GameKey.Camera)) Camera();
            if (KeyBindings.Down(GameKey.Lights)) Lights();
            if (KeyBindings.Down(GameKey.Weather)) Weather();
            if (KeyBindings.Down(GameKey.IndicatorLeft)) OnIndicatorLeft?.Invoke();
            if (KeyBindings.Down(GameKey.IndicatorRight)) OnIndicatorRight?.Invoke();
            if (KeyBindings.Down(GameKey.Hazard)) OnHazard?.Invoke();
            if (KeyBindings.Down(GameKey.Engine)) OnEngine?.Invoke();
            if (KeyBindings.Down(GameKey.SelectorUp)) OnSelectorStep?.Invoke(1);
            if (KeyBindings.Down(GameKey.SelectorDown)) OnSelectorStep?.Invoke(-1);
            if (KeyBindings.Down(GameKey.HighBeam)) OnHighBeam?.Invoke();
            if (KeyBindings.Down(GameKey.FogLights)) OnFogLights?.Invoke();
            if (KeyBindings.Down(GameKey.AirHorn)) OnAirHornDown?.Invoke();
            if (KeyBindings.Up(GameKey.AirHorn)) OnAirHornUp?.Invoke();
            if (Input.GetKeyDown(KeyCode.Escape) || KeyBindings.Down(GameKey.Pause)) Pause();
        }

        // Public so UI Buttons can call them from the Inspector (OnClick)
        public void Door() => OnDoor?.Invoke();
        public void HornDown() => OnHornDown?.Invoke();
        public void HornUp() => OnHornUp?.Invoke();
        public void Camera() => OnCamera?.Invoke();
        public void Lights() => OnLights?.Invoke();
        public void Weather() => OnWeather?.Invoke();
        public void Pause() => OnPause?.Invoke();
        public void IndicatorLeft() => OnIndicatorLeft?.Invoke();
        public void IndicatorRight() => OnIndicatorRight?.Invoke();
        public void Hazard() => OnHazard?.Invoke();
        public void Engine() => OnEngine?.Invoke();
        /// <summary>Brief 4: gear selector requests (keys F / B step it; touch buttons pick D, N or R). BusController applies them with its interlocks.</summary>
        public event Action<int> OnSelectorStep;
        public event Action<BusController.Selector> OnSelectorPick;
        public void SelectorStep(int dir) => OnSelectorStep?.Invoke(dir);
        public void SelectorPick(BusController.Selector s) => OnSelectorPick?.Invoke(s);
        /// <summary>Brief 4: high beam (K) and fog lamps (U) switches; wipers cycle (V, touch WIPER).</summary>
        public event Action OnHighBeam, OnFogLights, OnWipers, OnAirHornDown, OnAirHornUp;
        public void AirHornDown() => OnAirHornDown?.Invoke();
        public void AirHornUp() => OnAirHornUp?.Invoke();
        public void HighBeam() => OnHighBeam?.Invoke();
        public void FogLights() => OnFogLights?.Invoke();
        public void Wipers() => OnWipers?.Invoke();
    }
}
