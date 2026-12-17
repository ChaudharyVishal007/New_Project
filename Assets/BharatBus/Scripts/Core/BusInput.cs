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
            bool left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) || mLeft;
            bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) || mRight;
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

            Throttle = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) || mAccel) ? 1f : 0f;
            Brake = (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) ? 1f : mBrake ? Mathf.Clamp01(mBrakeAmount) : 0f;
            Handbrake = Input.GetKey(KeyCode.Space) || mHandbrake;

            if (Input.GetKeyDown(KeyCode.E)) Door();
            if (Input.GetKeyDown(KeyCode.H)) HornDown();
            if (Input.GetKeyUp(KeyCode.H)) HornUp();
            if (Input.GetKeyDown(KeyCode.C)) Camera();
            if (Input.GetKeyDown(KeyCode.L)) Lights();
            if (Input.GetKeyDown(KeyCode.R)) Weather();
            if (Input.GetKeyDown(KeyCode.Q)) OnIndicatorLeft?.Invoke();
            if (Input.GetKeyDown(KeyCode.Z)) OnIndicatorRight?.Invoke();
            if (Input.GetKeyDown(KeyCode.X)) OnHazard?.Invoke();
            if (Input.GetKeyDown(KeyCode.I)) OnEngine?.Invoke();
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) Pause();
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
    }
}
