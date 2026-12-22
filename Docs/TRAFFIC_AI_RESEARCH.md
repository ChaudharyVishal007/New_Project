# Traffic AI Research

2026-12-22. Repositories and licences checked on GitHub that day. **No external code is imported**; only published methods
are re-implemented in the existing C# classes.

| Source | Licence | What was looked at | Decision |
|---|---|---|---|
| [HighwayEnv](https://github.com/Farama-Foundation/HighwayEnv) | MIT | `highway_env/vehicle/behavior.py`: IDM acceleration and desired gap, MOBIL lane change | Use both methods. Its limit of 2 m/s² braking forced on others is the starting value for the overtake check |
| [CityFlow](https://github.com/cityflow-project/CityFlow) | Apache-2.0 | `roadnet.h` (`Intersection`, `Cross`, `LaneLink`), `vehicle.cpp` no-collision speed | Use the idea of conflict points between turning paths for T6 |
| [CARLA](https://github.com/carla-simulator/carla) | MIT (code) | Traffic Manager constants: path horizon grows with speed; hybrid mode for far vehicles | Use both ideas (T1, T12) |
| [Eclipse SUMO](https://github.com/eclipse-sumo/sumo) | EPL-2.0 or GPL-2.0+ | `MSCFModel_IDM.cpp` | Study only: no code copied, because of the licence |
| [ML-Agents](https://github.com/Unity-Technologies/ml-agents) | Apache-2.0 | list of example projects | Not used: no road-vehicle example in the list, and rules are testable and cheap |

## Methods chosen

- **Following (T2):** Intelligent Driver Model. `a = a_max [1 − (v/v0)^4 − (s*/s)²]`,
  `s* = s0 + v·T + v·Δv / (2·sqrt(a_max·b))`. Values per vehicle and driver come from data. The existing 1.5 m hard gap stays as a
  last safety limit.
- **Overtaking (T4):** the existing rule-based check, plus MOBIL's limit on the braking it may force on others.
- **Steering:** vehicles stay on the route kinematically. Pure Pursuit and Stanley are not needed until vehicles leave the route
  line (T5, T6), and may not be needed then.
- **Collision risk (T1):** time to collision and stopping distance per neighbour.
- **Neighbour search (T1):** one list sorted by route distance. It is simpler than a spatial hash while all traffic is on one route;
  revisit with side roads.
- **State:** explicit states, as now. No utility AI or machine learning.
