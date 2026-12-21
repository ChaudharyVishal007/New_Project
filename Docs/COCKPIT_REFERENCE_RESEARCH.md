# Cockpit reference research (brief 4, phase 2)

2026-12-21. Public pages read with a generic user agent; nothing downloaded into the project. Photos found during research are for study only and are not stored in the repository (`Reference/` stays private).

## Resources named in the brief

| Resource | What it is | Licence | Use for us |
|---|---|---|---|
| [akash098p/Desi-Bus-Simulator](https://github.com/akash098p/Desi-Bus-Simulator) | Browser bus game (React Three Fiber, TypeScript), 87 files | MIT | No models, cockpit or sounds in the repository. Nothing to reuse. |
| [hhaveri/cluster](https://github.com/hhaveri/cluster) | Qt/QML car cluster demo (2018): dials, indicators, DSEG14 font | Unlicense (public domain) | Architecture idea only (signals → gauges). A car cluster; the brief warns against car clusters. |
| [redline-labs/digital_dashboard](https://github.com/redline-labs/digital_dashboard) | Configurable digital cluster: YAML layout, signal expressions, editor | GPL-3.0 | **Study only.** Copying code or art would make the game GPL. Useful idea: one data-driven layout file binding each widget to a signal. |
| [arcos-dev/icsim](https://github.com/arcos-dev/icsim) | SocketCAN instrument cluster simulator | GPL-3.0 | **Study only.** |
| [Blendswap 24696](https://blendswap.com/blend/24696) | "Transit Bus, Two Service Doors" by KurtisC, Blender 2.8/3 | CC-BY 4.0 | **Not usable** (project allows CC0 / procedural / own only) and it is a city transit bus, not a coach. Proportion reference at most. |

## Volvo 9600 (India) facts relevant to the cockpit

- Curved, ergonomically designed dashboard with controls in easy reach; air-suspended driver seat with fore/aft movement and adjustable headrest ([Volvo 9600 brochure](https://www.volvobuses.com/content/dam/volvo-buses/markets/india/Volvo%209600%20Brochure.pdf), [Volvo Buses India 9600 page](https://www.volvobuses.com/in/coaches/products/volvo-9600.html)).
- Driver systems listed by Volvo India: EVSC stability control, ABS, hydraulic power-assisted steering ([Volvo Buses India](https://www.volvobuses.com/in/coaches/products/volvo-9600.html)).
- Transmission on the 15 m seater-sleeper: **I-Shift 12-speed AMT (12F + 4R)** with an integrated hydrodynamic retarder, EBS, hill start aid, ESP ([Volvo 9600 15 m sleeper PDF](https://www.volvobuses.com/content/dam/volvo-buses/markets/india/9600-15M-%20Sleeper.pdf), [Business Today](https://www.businesstoday.in/auto/story/volvo-9600-seater-sleeper-launched-in-india-check-specs-safety-features-and-passenger-capacity-542606-2026-07-13), [AutocarPro](https://www.autocarpro.in/news-national/volvo-buses-india-launches-9600-platform-92383)). Engine: D8K 260 kW in the older brochure; newer coverage names VEDX8. **The game's 6-speed automatic is an APPROXIMATION**; the brief says keep it.
- Newer variants add a 360° camera monitor, TPMS, driver state monitoring, alcohol interlock and electronic mirrors ([CarToq](https://www.cartoq.com/car-life/volvo-9600-seater-sleeper-coach-launch/), [Sustainable Bus](https://www.sustainable-bus.com/events-public-transport/volvo-9600-prawaas-5-0/)). Not needed for the HRTC-style coach in the game.
- **No source found for HRTC's own cockpit configuration.** Anything HRTC-specific in the cockpit is an APPROXIMATION.
- No source gave a detailed 9600 instrument-cluster layout. The cluster design stays brand-neutral.

## Air brakes (general, not model-specific)

- Dual-circuit systems: each circuit feeds part of the brakes; losing one leaves the other working; spring brakes stay off unless both fail ([Newfoundland air brake manual](https://www.gov.nl.ca/airbrakemanual/dual-air-systems/a-simple-dual-circuit-air-system/)).
- Low-pressure warning: required visible (usually red) lamp, often a buzzer; thresholds 55–85 psi (≈ 3.8–5.9 bar) depending on vehicle and jurisdiction; large buses commonly 80–85 psi ([California DMV CDL handbook](https://www.dmv.ca.gov/portal/dmv/detail/pubs/cdl_htm/sec5), [Oregon CDL manual](https://www.oregon.gov/odot/dmv/pages/online_cdl_manual_2/section_5.aspx), [Volvo VNL manual](https://www.manualslib.com/manual/822061/Volvo-Vnl.html?page=279)).
- Spring brakes begin to drag below about 85 psi (≈ 5.9 bar) in a failing system and apply fully around 35 psi (≈ 2.4 bar) ([Newfoundland manual](https://www.gov.nl.ca/airbrakemanual/dual-air-systems/a-simple-dual-circuit-air-system/)).
- These are North American figures. Indian and European coaches commonly run higher system pressures; without OEM data every threshold in the game is an APPROXIMATION and is kept in `VehicleSystemsConfig`.

## Not found / open

- Front-on 9600 dashboard photographs with a clear licence: none. Study photos may be used privately; none are shipped.
- Authentic Volvo coach horn configuration: no evidence found; the brief says not to claim one.
- CC0 coach cockpit model: none found.
