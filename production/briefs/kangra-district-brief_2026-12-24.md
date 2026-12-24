<!-- The user's brief, verbatim, received 2026-12-24: "After that checkout this" (after the people work). -->

MASTER TASK — REALISTIC 3D DIGITAL RECREATION OF THE ENTIRE KANGRA DISTRICT

1. Project and Objective

Project: Bharat Bus Simulator

Project location:

"/Users/vishal/Downloads/BharatBusSimulator"

Existing reverse-engineering repository:

"~/Documents/All Documents/REA"

Continue developing the existing game. Do not rebuild it from scratch.

My objective is to create a realistic, geographically accurate, three-dimensional recreation of the entire Kangra district of Himachal Pradesh.

I am not referring only to Kangra town, Dharamshala or the existing Dharamshala–Kangra route.

I want the complete district, including its actual towns, villages, mountains, forests, highways, temples, airports, railway stations, cricket stadiums, rivers, markets and tourist destinations.

Use Blender as our primary 3D environment and asset production tool.

Use Unity as the game engine for rendering, driving, physics, traffic, navigation, weather, audio and gameplay.

The world should feel like real Kangra when someone familiar with the district drives through it.

2. Mandatory Research Before Implementation

Before creating any new terrain, building, road or landmark, conduct comprehensive internet research about Kangra district.

Understand:

- Official district boundaries.
- Total geographical area.
- Administrative subdivisions.
- Tehsils and sub-tehsils.
- Development blocks.
- Municipal areas.
- Towns.
- Villages.
- Panchayats.
- Population distribution.
- Elevation distribution.
- Mountain ranges.
- Valleys.
- Agricultural areas.
- Forest coverage.
- Rivers and streams.
- Lakes and reservoirs.
- Climate and seasonal conditions.
- Road infrastructure.
- Public transportation infrastructure.
- Religious destinations.
- Tourist destinations.
- Historical landmarks.
- Educational institutions.
- Commercial areas.

Use authoritative sources wherever possible:

- Official Kangra district administration: https://hpkangra.nic.in/
- Himachal Pradesh Government.
- Himachal Pradesh Tourism.
- OpenStreetMap.
- Survey of India publicly accessible datasets.
- Bhuvan and ISRO geographical resources.
- Copernicus elevation datasets.
- Airports Authority of India.
- Indian Railways.
- NHAI.
- Himachal Pradesh Public Works Department.
- HRTC.
- Archaeological Survey of India.
- Himachal Pradesh Cricket Association.
- Wikimedia Commons.
- Legally accessible geographical and photographic datasets.

Verify dataset licences and usage restrictions.

Do not assume publicly visible satellite imagery or photographs can automatically be redistributed inside a commercial game.

Create:

"Docs/KANGRA_DISTRICT_MASTER_RESEARCH.md"

3. Audit the Existing Map Coverage

Inspect the current Unity world and geographical source data.

Determine:

- Current geographical boundaries.
- Current map area in square kilometres.
- Existing road coverage.
- Existing village coverage.
- Existing building coverage.
- Existing terrain resolution.
- Existing elevation accuracy.
- Existing landmark coverage.
- Existing coordinate projection.
- Missing geographical areas.
- Existing navigation graph coverage.

Compare the current world against the official Kangra district boundary.

Generate an actual coverage map showing:

- Official district boundary.
- Existing playable world.
- Existing roads.
- Missing areas.
- Proposed expansion regions.

Do not claim that the current game covers the entire district unless verified.

Create:

"Docs/KANGRA_WORLD_COVERAGE_AUDIT.md"

4. Build a Complete Geographical Inventory

Create a machine-readable database of all discoverable real-world geographical features within Kangra district.

Include:

- Settlements.
- Villages.
- Towns.
- Roads.
- Buildings.
- Rivers.
- Streams.
- Lakes.
- Bridges.
- Tunnels.
- Temples.
- Monasteries.
- Churches.
- Mosques.
- Gurudwaras.
- Airports.
- Railway stations.
- Railway tracks.
- Bus stands.
- Bus stops.
- Schools.
- Colleges.
- Universities.
- Hospitals.
- Petrol pumps.
- Markets.
- Hotels.
- Restaurants.
- Dhabas.
- Stadiums.
- Playgrounds.
- Tourist attractions.
- Historical monuments.
- Forests.
- Tea gardens.
- Agricultural fields.
- Waterfalls.
- Mountain peaks.
- Parking areas.
- Workshops.
- Government buildings.
- Public infrastructure.

Every feature should have, wherever available:

- Unique identifier.
- Actual name.
- Feature category.
- Latitude.
- Longitude.
- Elevation.
- Actual orientation.
- Building footprint.
- Approximate or verified dimensions.
- Source dataset.
- Source URL.
- Reference photographs.
- Licence information.
- Verification status.
- Modelling status.
- Unity integration status.
- Visual QA status.

Store this information using suitable GeoJSON, GeoPackage, SQLite or equivalent structured geographical formats.

Create a district-wide searchable asset and geographical feature registry.

Do not limit the inventory to famous tourist attractions.

5. Research All Towns and Settlement Regions

Investigate the actual geography, architecture, roads and surroundings of major settlements, including but not limited to:

- Dharamshala.
- McLeod Ganj.
- Kangra.
- Palampur.
- Baijnath.
- Paprola.
- Bir.
- Billing.
- Jawalamukhi.
- Dehra Gopipur.
- Haripur.
- Guler.
- Nagrota Bagwan.
- Shahpur.
- Nurpur.
- Jawali.
- Fatehpur.
- Indora.
- Jaisinghpur.
- Thural.
- Pragpur.
- Garli.
- Dadasiba.
- Rait.
- Yol.
- Gaggal.
- Sidhbari.
- Kotla.
- Rehan.
- Gangath.
- Bhawarna.
- Panchrukhi.
- Sulah.
- Andretta.
- Chamunda.
- Khundian.
- Adhwani and surrounding villages.

This is only a starting list.

Use the official district boundary and administrative datasets to discover every additional settlement.

Do not assume that every nearby town belongs to Kangra district. Verify its administrative location.

For each settlement, investigate:

- Actual road network.
- Settlement layout.
- Building density.
- Architectural styles.
- Terrain slope.
- Markets.
- Local landmarks.
- Agricultural land.
- Surrounding vegetation.
- Roadside infrastructure.
- Public transport facilities.

The towns should have their own geographical and visual identity.

Dharamshala should not look identical to Jawalamukhi, Nurpur, Dehra or Palampur.

6. Reconstruct the Actual Terrain of Kangra

The terrain is one of the most important aspects of this game.

Research the actual topography of Kangra district.

Investigate:

- Dhauladhar mountain range.
- Kangra Valley.
- Lower Himalayan hills.
- Mountain ridges.
- Deep valleys.
- River valleys.
- Plains.
- Agricultural terraces.
- Steep mountain slopes.
- Rocky mountains.
- Forest-covered hills.
- Reservoir shorelines.
- Snow-covered high-altitude areas.
- Landslide-prone terrain.
- Natural rock formations.

Use real digital elevation models.

Evaluate:

- Copernicus DEM.
- SRTM.
- ALOS elevation datasets.
- Legally accessible higher-resolution Indian elevation datasets.
- Available LiDAR or photogrammetry datasets.

Compare resolution, accuracy, licensing and coverage.

Do not create mountains using random noise alone.

The actual mountain silhouettes, relative elevations, valley shapes and terrain slopes should come from real geographical data.

Use procedural detail only to improve visual fidelity where the source elevation data lacks fine detail.

Clearly distinguish measured geographical terrain from generated surface detail.

Use BlenderGIS, Blender Geometry Nodes, GIS tools and suitable mesh-generation techniques.

Create:

- Georeferenced terrain tiles.
- Terrain heightmaps.
- High-resolution roadside terrain.
- Mountain mesh LODs.
- Rock formations.
- Terrain material masks.
- Vegetation distribution masks.
- Water masks.
- Agricultural land masks.

Preserve the actual relationship between roads, mountains, buildings and rivers.

7. Reconstruct the Complete Real Road Network

Research all available road data within the official district boundary.

Include:

- National highways.
- State highways.
- District roads.
- Major roads.
- Village roads.
- Urban streets.
- Mountain roads.
- Single-lane roads.
- Two-lane roads.
- Four-lane highways.
- Divided highways.
- Service roads.
- Market roads.
- Bus stand approach roads.
- Airport approach roads.
- Railway crossing roads.
- Unpaved roads.
- Forest roads.
- Bridges.
- Tunnels.
- Flyovers.
- Bypasses.
- Hairpin bends.
- Roundabouts.
- Junctions.
- Footpaths and pedestrian routes.

Research relevant national highway corridors, including NH-154, NH-503 and NH-303, and discover other highways using current authoritative data.

Verify their actual alignments, numbering and construction status.

Do not represent a proposed highway as an operational road.

Use actual OpenStreetMap road coordinates and official road information wherever available.

For every road segment, determine:

- Road classification.
- Number of lanes.
- Road width.
- Surface type.
- Direction of travel.
- Elevation.
- Gradient.
- Curvature.
- Junction connectivity.
- Speed restrictions where available.
- Vehicle accessibility.
- Bridge or tunnel status.
- Roadside infrastructure.

Do not make every road a two-lane highway.

Where a real road is single-lane, recreate it as single-lane.

Where a real road has four lanes, recreate its actual lane arrangement.

Where a road has a divider, create the divider.

Where a road is steep, narrow or winding, preserve those characteristics within safe and usable simulation limits.

Use Indian left-hand traffic.

Use Blender to create realistic road geometry, cross-sections, retaining walls, shoulders, barriers and roadside details.

Use Unity for colliders, vehicle physics, traffic AI and navigation.

The visual road mesh, collision surface and navigation graph must remain aligned.

8. Real Roadside Infrastructure

Research actual road infrastructure from reference photographs and geographical data.

Create realistic:

- Indian road signs.
- Direction signs.
- Village name boards.
- Highway milestone stones.
- Road markings.
- Zebra crossings.
- Traffic lights.
- Guardrails.
- Crash barriers.
- Concrete barriers.
- Mountain retaining walls.
- Stone retaining walls.
- Drainage channels.
- Culverts.
- Speed breakers.
- Road shoulders.
- Bus shelters.
- Toll infrastructure where present.
- Streetlights.
- Electric poles.
- Overhead electrical wires.
- Parking spaces.
- Roadside workshops.
- Petrol pumps.

Place these at verified locations wherever data is available.

For smaller features that cannot be individually verified, use realistic contextual placement rules.

Do not randomly place streetlights on remote forest roads or traffic signals in villages where they are inappropriate.

Do not place buildings, poles, trees or signs inside the driving lane.

9. Reconstruct Actual Religious Places

Research every discoverable religious place within Kangra district.

Start with:

- Shri Jwala Ji Temple, Jawalamukhi.
- Shri Bajreshwari Devi Temple, Kangra.
- Chamunda Devi Temple.
- Baijnath Shiv Temple.
- Masroor Rock Cut Temples.
- Baglamukhi Temple, Bankhandi.
- Kunal Pathri Temple.
- Bhagsunag Temple.
- Aghanjar Mahadev Temple.
- Brij Raj Swami Temple, Nurpur.
- Local village temples.
- Tibetan monasteries.
- Tsuglagkhang complex.
- Gyuto Monastery.
- Norbulingka Institute.
- Sherabling Monastery.
- Churches, gurudwaras and other religious buildings.

Verify each location and whether it falls within the district.

For major religious sites, collect:

- Front photographs.
- Side photographs.
- Rear photographs where available.
- Aerial references where legally accessible.
- Building footprints.
- Roof and dome designs.
- Entrance architecture.
- Courtyards.
- Staircases.
- Surrounding buildings.
- Approach roads.
- Nearby markets.
- Parking areas.
- Terrain elevation.
- Actual orientation.

Create distinctive Blender models.

Do not create one generic temple model and place it throughout Kangra.

Respect religious architecture and cultural details.

If exact geometry cannot be reconstructed, create a clearly documented reference-based approximation.

10. HPCA Cricket Stadium and Sports Infrastructure

Reconstruct the actual HPCA Cricket Stadium in Dharamshala.

Research:

- Actual geographical coordinates.
- Ground dimensions.
- Stadium orientation.
- Pavilion architecture.
- Roof designs.
- Spectator stands.
- Floodlights.
- Boundary walls.
- Entrance gates.
- Parking areas.
- Surrounding buildings.
- Approach roads.
- Dhauladhar mountain backdrop.

Create a detailed editable Blender master model.

The stadium should be recognisable from real photographs.

Place it at its actual location and elevation.

Do not place a generic cricket stadium somewhere near Dharamshala.

Also investigate other actual sports infrastructure throughout the district, including:

- Cricket grounds.
- Football grounds.
- Athletics facilities.
- Indoor stadiums.
- School sports grounds.
- Sports complexes.

Model important facilities according to available reference information.

11. Kangra Airport

Reconstruct Kangra Airport, commonly known as Gaggal Airport.

Research publicly accessible information about:

- Actual airport location.
- Public terminal exterior.
- Runway alignment.
- Published airport dimensions.
- Airport entrance.
- Public parking.
- Approach roads.
- Surrounding terrain.
- Nearby settlements.

Use publicly available geographical data and reference photographs.

Create an accurate exterior visual representation suitable for a driving simulator.

Do not invent airport facilities or use restricted information.

If aircraft are included, use legally usable models and realistic animations.

Keep the player on appropriate public driving areas.

The airport should appear at its real geographical location rather than being placed randomly.

12. Railway Infrastructure

Research the actual Kangra Valley Railway network within the district.

Identify:

- Railway track alignments.
- Railway stations.
- Railway bridges.
- Railway tunnels.
- Level crossings.
- Railway buildings.
- Platforms.
- Station approach roads.

Investigate stations including Kangra, Kangra Mandir, Nagrota, Palampur, Paprola, Baijnath, Guler and other stations verified within the district.

Use actual railway alignments.

Create Blender models of important railway stations based on photographs.

Implement railway crossings where they exist in real life.

If train simulation is introduced, use appropriate narrow-gauge train models, track alignment and safe crossing behaviour.

Verify the current operational status separately from historical infrastructure.

13. Hill Stations and Tourist Destinations

Research actual tourist destinations, hill stations and natural attractions.

Include:

- Dharamshala.
- McLeod Ganj.
- Dharamkot.
- Naddi.
- Bhagsunag.
- Triund.
- Bir Billing.
- Palampur.
- Andretta.
- Pragpur.
- Garli.
- Kareri.
- Kareri Lake.
- Dal Lake near McLeod Ganj.
- Kangra Fort.
- Masroor.
- Pong Dam Lake.
- Relevant viewpoints.
- Waterfalls.
- Trekking destinations.
- Paragliding locations.
- Tea gardens.
- Heritage villages.

Verify district membership and geographical positions.

Recreate the actual terrain and environmental character of these locations.

For destinations that are accessible only by walking or trekking, do not create fictional bus roads.

Preserve realistic vehicle-access restrictions.

14. Historical and Cultural Landmarks

Research and reconstruct important heritage locations.

Include:

- Kangra Fort.
- Nurpur Fort.
- Masroor Rock Cut Temples.
- Heritage village Pragpur.
- Garli heritage buildings.
- Historical temples.
- Museums.
- Traditional Himachali buildings.
- Tibetan cultural institutions.

Use reference photographs and official heritage information.

Create distinct Blender models for major landmarks.

Preserve their actual geographical placement, orientation and surrounding landscape.

Do not replace historical architecture with generic rectangular buildings.

15. Rivers, Streams, Lakes and Reservoirs

Research the complete hydrological network within Kangra district.

Investigate:

- Beas River.
- Banganga River.
- Baner Khad.
- Neugal Khad.
- Gaj Khad.
- Manjhi Khad.
- Other local khads and streams.
- Pong Dam Lake.
- Kareri Lake.
- Dal Lake.
- Waterfalls.
- Irrigation channels.
- Seasonal streams.

Verify the actual names, routes, boundaries and relationships of these water bodies.

Use geographical datasets to create:

- River channels.
- Riverbeds.
- Water surfaces.
- Riverbanks.
- Gravel banks.
- Rocks.
- Bridges.
- Reservoir shorelines.
- Wetlands.
- Waterfalls.

Water must follow the actual terrain.

Do not place random rivers or lakes merely to make the game look attractive.

Implement realistic Unity water shaders and appropriate water sounds.

Account for seasonal variations where practical.

16. Authentic Himachali Houses and Village Layouts

The current rectangular building generation is not acceptable as the final visual quality.

Research actual houses across different regions of Kangra.

Collect legally accessible photographs showing:

- Traditional slate-roof houses.
- Stone houses.
- Mud-plastered houses.
- Modern concrete houses.
- Sloping metal roofs.
- Flat-roof houses.
- Balconies.
- Verandas.
- Exterior stairs.
- Courtyards.
- Boundary walls.
- Cattle sheds.
- Agricultural storage buildings.
- Rooftop water tanks.
- Local shops.
- Roadside houses.

Investigate how building styles change between mountain settlements, towns, agricultural areas and lower-altitude regions.

Use actual building footprints from geographical datasets.

Preserve:

- Building position.
- Distance between houses.
- Settlement density.
- Building orientation.
- Relationship to roads.
- Relationship to terrain.
- Agricultural spaces between houses.

Do not randomly distribute buildings.

Do not turn every village into a dense urban area.

Do not create identical houses everywhere.

Create a modular Blender architectural library.

Use real reference photographs to design roof shapes, windows, doors, balconies, walls and materials.

Use procedural assembly only to generate appropriate variations of realistic components.

Important individually identifiable buildings should receive custom models.

Ordinary buildings without sufficient reference photographs should receive regionally appropriate approximations.

17. Actual Shops, Dhabas and Commercial Areas

Research real commercial areas and roadside businesses.

Include:

- Local kirana shops.
- Dhabas.
- Restaurants.
- Tea stalls.
- Sweet shops.
- Medical stores.
- Clothing shops.
- Vehicle workshops.
- Tyre shops.
- Hotels.
- Guest houses.
- Petrol pumps.
- Vegetable markets.
- Local shopping streets.

Use real location data where available.

Collect reference photographs of Himachali commercial architecture.

Create authentic:

- Shop shutters.
- Shop entrances.
- Display shelves.
- Signboards.
- Roofs.
- Outdoor seating.
- Roadside parking.
- Shop lighting.

Do not use Western commercial buildings as permanent substitutes.

Use real business names only where appropriate and legally permissible.

Where business details cannot be verified, use fictional signage on appropriately located and documented commercial building approximations.

18. HRTC and Public Transportation Infrastructure

Research actual HRTC and public transportation infrastructure throughout the district.

Include:

- Dharamshala Bus Stand.
- Kangra Bus Stand.
- Palampur Bus Stand.
- Jawalamukhi Bus Stand.
- Dehra Bus Stand.
- Baijnath Bus Stand.
- Nagrota Bagwan Bus Stand.
- Other verified bus stands.
- Bus depots.
- Workshops.
- Bus stops.
- Roadside shelters.
- Bus parking areas.

Collect real photographs and geographical information.

Recreate:

- Bus stand buildings.
- Entry and exit roads.
- Bus bays.
- Ticket counters.
- Passenger waiting areas.
- Shops.
- Parking areas.
- Platforms.
- Signboards.

Integrate these locations into the existing passenger, route and navigation systems.

Create real routes based on verified road connectivity.

Do not invent bus stops at arbitrary locations.

19. Vegetation, Agriculture and Natural Landscape

Research actual vegetation distribution in different parts of Kangra.

Investigate:

- Pine forests.
- Deodar forests where present.
- Oak and other broadleaf forests.
- Shrubs.
- Grasslands.
- Mountain vegetation.
- Tea gardens.
- Wheat fields.
- Paddy fields.
- Maize fields.
- Orchards.
- Agricultural terraces.
- Riverbank vegetation.
- Roadside vegetation.

Use land-cover datasets, elevation information and reference photographs.

Vegetation should depend on:

- Altitude.
- Terrain slope.
- Land-cover category.
- Soil and moisture conditions where known.
- Distance from roads.
- Distance from buildings.
- Agricultural land use.

Do not randomly scatter the same four tree species throughout the district.

Create realistic Blender vegetation assets with suitable LODs.

Use GPU instancing and impostors for distant forests.

Recreate Palampur tea gardens using appropriate planting patterns and terrain.

Preserve agricultural fields instead of filling them with random buildings or trees.

20. Reference Photography Research

Before modelling any important landmark or distinctive asset, collect sufficient real-world references.

For each landmark, collect where available:

- Front view.
- Rear view.
- Left view.
- Right view.
- Three-quarter views.
- Elevated views.
- Roof references.
- Architectural details.
- Material details.
- Surrounding terrain.
- Nearby road references.

Use:

- Official tourism photographs.
- Wikimedia Commons.
- Legally accessible public photographs.
- Authorised street-level imagery.
- My own photographs when provided.
- Appropriate aerial imagery with compatible usage rights.

Maintain a source register.

Record whether each photograph is:

- Suitable for visual reference only.
- Licensed for texture reuse.
- Licensed for reconstruction.
- Licensed for commercial distribution.

Do not download restricted imagery and embed it in the game.

Do not fabricate missing reference photographs.

If more photographs are required, tell me the exact location and angles needed.

21. Use MapAnything and AI Reconstruction

Evaluate the previously shared tools:

MapAnything:

https://github.com/facebookresearch/map-anything

Blender MCP:

https://github.com/ahujasid/mcp-for-blender

Hunyuan3D:

https://github.com/Tencent-Hunyuan/Hunyuan3D-2

Poly Haven:

https://polyhaven.com/

Additional guide:

https://drive.google.com/file/d/1sniILSLz_vs3bNJyqbaaQ9-nPXfa6hZ1/view

Use MapAnything where suitable overlapping photographs are available to reconstruct local scenes.

Use Hunyuan3D where compatible to create initial object geometry.

Use Blender MCP for interactive inspection, modelling, correction and rendering.

Use Poly Haven for realistic CC0 materials, textures, HDRIs and suitable models.

Investigate Apple Silicon compatibility before installation.

Our previously reported development machine has Apple M1, 16 GB unified memory and no NVIDIA GPU.

Do not assume CUDA-dependent models will run.

Evaluate CPU, Metal and MPS support where applicable.

Do not purchase cloud GPU services or paid APIs without approval.

Do not treat AI-generated geometry as automatically geographically accurate.

All reconstructed assets must be measured, corrected and validated.

22. Blender Must Be the Main 3D Production Environment

Use Blender for actual three-dimensional modelling and refinement.

Do not limit Blender to generating primitive shapes from numerical parameters.

Use:

- Reference-based mesh modelling.
- Surface modelling.
- Sculpting where appropriate.
- Bezier curves.
- Subdivision surfaces.
- Geometry Nodes.
- Photogrammetry processing.
- Point cloud processing.
- Mesh reconstruction.
- Retopology.
- UV mapping.
- PBR materials.
- Texture baking.
- Normal maps.
- Material atlases.
- LOD generation.
- Collision mesh preparation.
- Visual rendering.

Use interactive Blender MCP where it provides measurable benefits.

Keep headless Blender scripts for reproducible production.

Preserve editable .blend master files for every important custom asset.

Do not create thousands of low-quality models merely to report progress.

Quality is more important than asset count.

23. Accurate Geographical Placement System

This is a mandatory requirement.

Every verified geographical feature must appear at its actual geographical location.

Implement a common geospatial coordinate system shared by:

- Terrain.
- Roads.
- Buildings.
- Landmarks.
- Rivers.
- Railway tracks.
- Vegetation zones.
- Traffic routes.
- Navigation.
- Blender exports.
- Unity world tiles.

Use WGS84 source coordinates and a suitable consistent projected or local metric coordinate system.

Preserve the existing coordinate system where practical.

For every asset, validate:

- Latitude and longitude.
- World position.
- Elevation.
- Rotation.
- Scale.
- Terrain alignment.
- Road accessibility.
- Building footprint alignment.

For example:

The HPCA Stadium must appear at its actual location in Dharamshala.

Kangra Airport must appear at Gaggal.

Jwala Ji Temple must appear in Jawalamukhi.

Kangra Fort must appear on its actual hill.

Pong Dam Lake must follow its real geographical boundaries.

A real bridge must cross its actual river or valley.

Do not place these objects randomly for visual convenience.

Create automated tests for geographical alignment and placement accuracy.

24. Geographical Accuracy Classification

Every asset must have one of the following classifications.

Level A — Verified reconstruction

Actual location, verified dimensions or footprints, and sufficient photographic references.

Level B — Reference-based reconstruction

Actual location and available photographs, but some geometry is estimated.

Level C — Geographically placed approximation

Actual footprint or location, but appearance is generated from appropriate regional architecture.

Level D — Contextual environmental detail

Small details such as grass, stones or roadside clutter that are placed using realistic environmental rules rather than individually surveyed coordinates.

Level E — Missing or unverified

Insufficient information to confidently reconstruct the feature.

Never present Level C or Level D assets as exact real-world replicas.

Do not invent important landmarks when reference information is missing.

25. Entire District World Streaming

The complete Kangra district is much larger than our existing playable area.

Do not load the entire district simultaneously.

Create an efficient geographical tile system.

Evaluate:

- Terrain tile sizes.
- Road network partitioning.
- Building tile partitioning.
- Shared asset libraries.
- Asynchronous scene loading.
- Nearby tile activation.
- Distant tile unloading.
- Terrain LODs.
- Building LODs.
- Vegetation impostors.
- GPU instancing.
- Floating-origin systems where needed.
- Coordinate precision.
- Collision streaming.
- Traffic streaming.
- Navigation continuity.

Keep the complete geographical inventory available offline.

Load detailed assets only where necessary.

Use high-detail assets near roads and player-accessible locations.

Use simplified distant mountains, forests and settlements.

Avoid loading detailed interiors for buildings that cannot be entered.

Preserve seamless driving between geographical tiles.

Do not introduce loading screens at every village boundary.

26. Offline 3D District Map

Improve the existing navigation system to provide a complete offline 3D representation of Kangra district.

Include:

- Actual district boundaries.
- Terrain elevation.
- Mountain ranges.
- Valleys.
- Roads.
- Towns.
- Villages.
- Rivers.
- Lakes.
- Temples.
- Bus stands.
- Railway stations.
- Airport.
- Stadiums.
- Important landmarks.
- Current bus location.
- Destination.
- Highlighted navigation route.

Provide:

- Lightweight 2D minimap.
- Optional tilted 3D navigation view.
- Full-screen 3D district map.
- Zoom.
- Pan.
- Rotation.
- North-up mode.
- Heading-up mode.
- Searchable locations.
- Destination selection.
- Route overview.
- Distance and ETA.

Use simplified map geometry to avoid rendering the complete high-detail gameplay world twice.

The navigation map must correspond to the actual gameplay world.

All routing and map functionality must remain offline.

27. Independent Multi-Agent Production Studio

Use the existing Claude Code Game Studios framework.

Create or extend specialised agents for:

- District research.
- GIS and geographical data.
- Terrain reconstruction.
- Road engineering.
- Landmark research.
- Religious architecture.
- Himachali architecture.
- Blender environment modelling.
- Photogrammetry.
- AI geometry reconstruction.
- Railway infrastructure.
- Public transport infrastructure.
- Vegetation and agriculture.
- Water systems.
- Materials and textures.
- Unity integration.
- World streaming.
- Independent geographical QA.
- Independent visual QA.
- Android performance.

Each agent must produce actual files, assets, code or validated research.

Avoid duplicate agents.

Use separate working directories and controlled concurrency.

Do not allow multiple agents to modify the same Blender file simultaneously.

28. First Implementation Milestones

Do not immediately generate the entire district using an unproven pipeline.

Proceed incrementally.

Milestone 1 — District research and inventory

Complete official boundary verification, geographical feature discovery and current map coverage audit.

Milestone 2 — District terrain foundation

Create the complete georeferenced terrain foundation and validate major mountains, valleys, water bodies and settlements.

Milestone 3 — Road network

Import and validate all discoverable road classes, junctions, bridges and vehicle-access restrictions.

Milestone 4 — Dharamshala benchmark

Create a realistic section containing the HPCA Stadium, authentic buildings, roads, vegetation and mountain scenery.

Milestone 5 — Kangra and Gaggal benchmark

Reconstruct Kangra Airport, important Kangra landmarks, connecting roads and surrounding terrain.

Milestone 6 — Jawalamukhi and Dehra benchmark

Reconstruct temple surroundings, markets, settlements, lower hill terrain and connecting roads.

Milestone 7 — Palampur and Baijnath benchmark

Reconstruct tea gardens, mountain scenery, temples, town architecture and road infrastructure.

Milestone 8 — Remaining district expansion

Expand through the remaining verified administrative regions, villages and towns.

Milestone 9 — Offline 3D district navigation

Integrate the complete navigable geographical network and searchable locations.

Milestone 10 — Android optimisation

Profile and optimise the complete streamed world.

Present actual visual results at every milestone.

Do not mass-produce low-quality assets before the benchmark pipeline is validated.

29. Geographical and Visual Quality Assurance

For every major reconstructed location, generate:

- Original reference photographs.
- Geographical source map.
- Asset location coordinates.
- Blender wireframe screenshots.
- Clay renders.
- Textured renders.
- Aerial Unity screenshots.
- Road-level Unity screenshots.
- Bus cockpit screenshots.
- Before-and-after comparisons.
- Real-world versus game comparisons.

Validate:

- Correct location.
- Correct elevation.
- Correct orientation.
- Correct scale.
- Correct road alignment.
- Correct terrain alignment.
- Appropriate architecture.
- Realistic materials.
- No floating objects.
- No roads passing through buildings.
- No buildings placed inside rivers.
- No incorrect landmark placement.
- No duplicate landmarks.
- No fictional roads presented as real.
- No missing collision surfaces.
- No inaccessible roads incorrectly classified as bus routes.

Use independent agents to inspect actual screenshots and reference photographs.

Do not claim visual quality based only on successful script execution.

30. Android Performance and Offline Requirements

The game must remain completely offline.

Do not introduce Android INTERNET permission.

Do not include reconstruction AI models or Blender MCP servers in the released APK.

Optimise:

- Triangle counts.
- Draw calls.
- Texture memory.
- Terrain memory.
- World streaming.
- CPU usage.
- GPU usage.
- RAM.
- Loading times.
- APK size.
- Battery consumption.
- Traffic density.
- Pedestrian density.

Use appropriate graphics profiles.

Target stable 30 FPS on a representative mid-range Android phone as an initial engineering objective.

Evaluate 60 FPS on capable devices.

Do not claim either target has been achieved until physical-device testing is completed.

31. Preserve Existing Game Systems

Preserve:

- Existing HRTC bus physics.
- Existing driving controls.
- Existing vehicle mod support.
- Existing traffic AI.
- Existing navigation.
- Existing weather.
- Existing passenger systems.
- Existing spatial audio.
- Existing vehicle library.
- Existing geographical data.
- Existing Android build architecture.

Resolve the existing stuck-bus issue through actual driving tests before expanding the road network.

Use incremental changes and Git checkpoints.

Do not discard working systems unnecessarily.

32. Required Deliverables

Create:

- Docs/KANGRA_DISTRICT_MASTER_RESEARCH.md
- Docs/KANGRA_WORLD_COVERAGE_AUDIT.md
- Docs/KANGRA_GEOGRAPHICAL_FEATURE_REGISTER.md
- Docs/KANGRA_TERRAIN_RECONSTRUCTION.md
- Docs/KANGRA_ROAD_NETWORK.md
- Docs/KANGRA_LANDMARK_RECONSTRUCTION.md
- Docs/KANGRA_ARCHITECTURAL_LIBRARY.md
- Docs/KANGRA_HYDROLOGY.md
- Docs/KANGRA_VEGETATION_AND_AGRICULTURE.md
- Docs/KANGRA_PUBLIC_TRANSPORT_INFRASTRUCTURE.md
- Docs/KANGRA_WORLD_STREAMING.md
- Docs/KANGRA_3D_NAVIGATION_MAP.md
- Docs/KANGRA_REFERENCE_AND_LICENSE_REGISTER.md
- Docs/KANGRA_GEOGRAPHICAL_QA.md
- Docs/KANGRA_ANDROID_PERFORMANCE.md

Also provide actual:

- Geographical datasets.
- District boundary data.
- Coverage maps.
- Terrain tiles.
- Blender master files.
- Road meshes.
- Landmark models.
- Building models.
- Materials.
- Textures.
- Unity prefabs.
- Geographical placement data.
- Offline navigation data.
- Visual evidence.
- Automated tests.
- Android builds.

FINAL INSTRUCTION

I want a person who lives in Kangra district to recognise the real places while driving in Bharat Bus Simulator.

If I drive through Jawalamukhi, it should feel like Jawalamukhi.

If I drive through Dharamshala, I should recognise its mountains, roads, buildings and cricket stadium.

If I drive through Gaggal, the airport should appear at its actual location.

If I drive through Palampur, I should see the appropriate tea gardens and mountain scenery.

If I drive through a village, the houses, agricultural fields, road widths, vegetation and settlement spacing should feel authentic.

I do not want random mountains, random houses, random temples, fictional roads or randomly placed landmarks.

First research the entire Kangra district.

Discover everything that exists within its geographical boundaries using the available authoritative datasets.

Collect actual reference photographs.

Use Blender, MapAnything, Blender MCP, Hunyuan3D, GIS data, realistic materials and professional 3D modelling techniques wherever they provide genuine benefits.

Reconstruct important assets in Blender.

Place them at their actual geographical locations in Unity.

Use realistic approximations only where exact information is unavailable, and document those limitations.

Use Unity as the game engine that brings this realistic three-dimensional world to life.

Do not provide another theoretical roadmap without implementation.

Start with the complete district research, geographical inventory and existing map coverage audit.

Then establish the terrain foundation and produce a geographically accurate, visually realistic benchmark.

Show actual evidence before expanding the new production pipeline throughout Kangra district.
