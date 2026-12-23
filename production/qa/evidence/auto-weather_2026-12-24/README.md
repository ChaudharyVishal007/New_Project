# Automatic weather and closed cloud cover (2026-12-24, Unity Editor on the Mac; not measured on a phone)

- `weather_after.png`: one slow change, clear → clouds (35 %) → rain, and mist. `rain_before_after.png`: rain before / after the closed cloud cover and soft shadows.
- Frame time, standing at the ISBT: clear median 16.7 ms (95 % 34.5, worst 51.4), while the weather changes 16.7 (37.5, 53.3), rain 16.8 (34.4, 51.3). The median is capped by the display.
- Suites (12, 0 failing): automatic weather 14, traffic merge 5, weather cabin 15, ambience 9, lights and wipers 7, traffic 10, living traffic 11 twice, traffic lamp 17, rider 9, shift 14; settings 17, routes screen 8 and title 8 passed before the last tuning. Console errors 0. The full regression has not been run on this branch yet.
- APPROXIMATION: rainy days per month are published averages (sources disagree); mist chances and spell lengths are estimates.
- Traffic: an overtaker never checked that its slot in the home lane was free. TrafficMergeTests shows -11.6 m / -8.4 m (overlap) before the fix.
