# Google Navigation SDK for Android: assessment for an optional online navigation mode

Status: **assessment only.** Nothing was integrated, and no Google Maps content was downloaded, copied or stored. Researched 2026-12-04 from Google's public developer documentation (links at the end). Prices and terms change, so re-check before any decision.

## Summary

**Not suitable, and not recommended, even as an optional mode.** The game's navigation stays fully offline (see `Docs/NAVIGATION.md`).

| Question | Finding | Effect on this project |
|---|---|---|
| What it does | Real-time turn-by-turn guidance for a real device's position on Google's road network. | The game needs guidance for a simulated bus in a simulated world. The SDK works from the phone's real GPS and Google's live routing, not from an in-game position on our own OSM route. |
| API / billing | Requires a Google Maps Platform project, an API key and an active billing account. Pay-as-you-go, billed per destination requested ("Navigation Request", an Enterprise SKU, with separate India pricing). Reroutes are not billed. | Every player trip would cost money and needs a billing account. That doesn't fit a free, offline game. |
| Licence / policy | Google's policy page says the SDK is for commercial apps that give drivers real-time turn-by-turn navigation. Usage is governed by the Maps Platform Terms of Service (licence restrictions: no caching or storing content outside the SDK, plus attribution rules). | Using it in a game's fictional context is not a described use case. Our local map database must never contain Google content, and it doesn't. |
| Android requirements | Target API 33+ (newer releases target 37). Minimum API 23, raised to 24 in 7.x. Google Play services must be installed and enabled. | Our minimum is API 26, so that's fine. But Play services excludes some devices, and it adds a dependency the offline game doesn't have today. |
| Offline | The FAQ says there is **no offline mode** (only pre-cached data for a journey that has already started). | It conflicts with the core requirement to work in airplane mode, without a SIM, without Wi-Fi and without the INTERNET permission. |
| Heavy vehicles / buses | Large-vehicle routing is limited-access (request form). It is available only in the contiguous US (GA) and Japan (experimental), requires a Routes API backend with `travelMode: TRUCK`, and may return "best effort" routes. **India is not covered.** | There is no bus- or heavy-vehicle-aware routing for Himachal roads. Plain car routing ignores bus constraints. |
| Attribution | The SDK shows Google attribution and must not be obscured. | That fits a map view, not a game HUD. |
| Data use | Map content cannot be copied into another database. | We could never use it to improve the offline map. |

## Decision

- The offline navigation core is unchanged and stays the only navigation. It uses OSM (ODbL) and Copernicus DEM data packaged with the game.
- No Google SDK, API key, billing or INTERNET permission was added. `PlayerSettings.Android.forceInternetPermission = false` stays as it is.
- If an online mode is ever wanted, it should be a separate optional module with its own permissions and consent, in a separate build flavour. It must never feed the offline navigation database. A better first candidate would be optional live traffic or weather from a provider whose licence allows game use, not turn-by-turn navigation.

## Sources

- [Navigation SDK for Android: usage and billing](https://developers.google.com/maps/documentation/navigation/android-sdk/usage-and-billing) (also [pricing](https://developers.google.com/maps/documentation/navigation/android-sdk/pricing)). Last updated 2026-02-25 per a localised copy.
- [Making Navigation SDKs more accessible with new pricing](https://mapsplatform.google.com/intl/zh-TW_tw/resources/blog/making-navigation-sdks-more-accessible-with-new-pricing/)
- [Set up your project](https://developers.google.com/maps/documentation/navigation/android-sdk/set-up-project) and [release notes](https://developers.google.com/maps/documentation/navigation/android-sdk/release-notes-archive). These give the minimum and target API levels.
- [Policies and attributions](https://developers.google.com/maps/documentation/navigation/android-sdk/policies)
- [FAQ](https://developers.google.com/maps/documentation/navigation/android-sdk/faq). Covers offline mode.
- [Navigate large vehicle routes](https://developers.google.com/maps/documentation/navigation/android-sdk/large-vehicle-navigation) and [Routes API: large vehicles](https://developers.google.com/maps/documentation/routes/lvr-navigation)
- [Google Maps Platform OS and software support](https://developers.google.com/maps/software-support)
