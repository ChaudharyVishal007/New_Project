using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Cows, goats, dogs and monkeys (common on Kangra roads). They graze, wander around a home
    /// point (sometimes onto the road) and run off the road when the bus honks nearby.
    /// Tag the root "Animal" and give it a collider. Animator float "Speed" is optional.
    /// </summary>
    public class AnimalAI : MonoBehaviour
    {
        public static readonly List<AnimalAI> All = new List<AnimalAI>();

        public float wanderRadius = 12f;
        public float walkSpeed = 0.8f, fleeSpeed = 3.2f;
        [Range(0, 1)] public float chanceToWalkOntoRoad = 0.25f;
        public Animator animator;
        public AudioSource voice;   // moo / bark / monkey call

        public bool OnRoad => Mathf.Abs(RouteLateral) < 4f && distFromRoute < 6f;
        public float RouteS { get; private set; }
        public float RouteLateral { get; private set; }

        enum State { Idle, Walk, Flee }
        State state;
        Vector3 home, target;
        float timer, distFromRoute;
        int hint = -1;
        static readonly int SpeedId = Animator.StringToHash("Speed");

        void OnEnable() { All.Add(this); BusAudioManager.OnHorn += Heard; }
        void OnDisable() { All.Remove(this); BusAudioManager.OnHorn -= Heard; }

        void Start()
        {
            home = transform.position;
            if (!animator) animator = GetComponentInChildren<Animator>();
            timer = Random.Range(2f, 8f);
            FloatingOrigin.OnShift += Shift;
        }

        void OnDestroy() { FloatingOrigin.OnShift -= Shift; }
        void Shift(Vector3 d) { home -= d; target -= d; }

        void Heard(Vector3 from, float radius)
        {
            if ((from - transform.position).sqrMagnitude > radius * radius) return;
            if (voice && Random.value < 0.6f) voice.Play();
            // run perpendicular to the road, away from its centre
            Vector3 away = transform.position - from; away.y = 0;
            if (RoutePath.Main)
            {
                RoutePath.Main.Sample(RouteS, 0, out Vector3 c, out Vector3 f);
                Vector3 r = Vector3.Cross(Vector3.up, f);
                away = r * Mathf.Sign(RouteLateral == 0 ? 1 : RouteLateral);
            }
            target = transform.position + away.normalized * Random.Range(10f, 16f);
            state = State.Flee; timer = 5f;
        }

        void Update()
        {
            if (RoutePath.Main)
            {
                RouteS = RoutePath.Main.Project(transform.position, ref hint, out float lat, out distFromRoute);
                RouteLateral = lat;
            }
            else RouteLateral = 99f;

            timer -= Time.deltaTime;
            switch (state)
            {
                case State.Idle:
                    if (timer <= 0) PickWander();
                    break;
                case State.Walk:
                case State.Flee:
                    Vector3 to = target - transform.position; to.y = 0;
                    if (to.magnitude < 0.4f || timer <= 0) { state = State.Idle; timer = Random.Range(4f, 15f); break; }
                    float sp = state == State.Flee ? fleeSpeed : walkSpeed;
                    transform.position += to.normalized * sp * Time.deltaTime;
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 3f);
                    if (Physics.Raycast(transform.position + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, 1, QueryTriggerInteraction.Ignore))
                        transform.position = new Vector3(transform.position.x, hit.point.y, transform.position.z);
                    break;
            }
            if (animator) animator.SetFloat(SpeedId, state == State.Idle ? 0f : (state == State.Flee ? fleeSpeed : walkSpeed));
        }

        void PickWander()
        {
            if (RoutePath.Main && Random.value < chanceToWalkOntoRoad)
            {
                RoutePath.Main.Sample(RouteS + Random.Range(-5f, 5f), Random.Range(-2.5f, 2.5f), out target, out _);
            }
            else
            {
                Vector2 r = Random.insideUnitCircle * wanderRadius;
                target = home + new Vector3(r.x, 0, r.y);
            }
            state = State.Walk; timer = 25f;
        }
    }
}
