# Settings {.appendix}

This appendix lists the Inspector settings of the CSWUnity components and
their defaults. The chapters describe their use.

## SceneManagerSettings

`CSW.Unity.StreamingMap.SceneManagerSettings` is the `Settings` field of
`MapControl`; `SceneManagerSettings.Default` holds the defaults. *Applied*
tells whether `MapControl` applies a change every frame or only when
streaming starts.

| Field | Default | Applied | Meaning |
| --- | --- | --- | --- |
| `MaxBuildTime` | 0.012 s | Start | Time per Unity frame spent on building scene resources; at least 0.0001 s |
| `DynamicLoaders` | 4 | Start | Native dynamic loader threads; `SceneManager/DynamicLoaders` in `config.xml` overrides it when `ReadConfiguration` is set |
| `IntersectMask` | `ALL` | Start | Intersection mask of the scene; builders process only matching nodes |
| `OmniView` | true | Frame | Traverses and selects LODs in all directions instead of only the camera frustum |
| `SynchronizeFrames` | false | Frame | Renders the processed native frame of the previous update, one update behind the requested camera |
| `FrameWaitTimeout` | 5 s | Frame | Maximum wait of a synchronized update; expiration, or a value that is not positive and finite, faults the session |
| `InfiniteFarPlane` | false | Frame | Uses GizmoSDK's infinite far plane for culling and rendering; depth effects still use the finite far plane |
| `LodFactor` | 1 | Frame | LOD factor; larger values keep more detail farther away; a value that is not positive and finite is 1 |
| `LodReferenceFieldOfView` | 0 | Frame | Vertical field of view at which `LodFactor` applies unscaled; zero disables zoom scaling |
| `PrepareMeshesOnLoaders` | true | Start | Copies new meshes on the loader threads before their subtree is attached |

## MapControl

| Field | Default | Meaning |
| --- | --- | --- |
| `ViewCamera` | none | The Unity camera that renders the map; required |
| `TargetParent` | none | Parent of the *CSW Scene* root; the GameObject of the control when empty |
| `Builders` | none | Geometry builders; at least one is required |
| `Foliage` | none | Optional `FoliageModule` |
| `TerrainShading` | none | Optional `MapShadingModule` |
| `Diagnostics` | none | Optional `StreamingDiagnosticsOverlay` |
| `MapUrl` | empty | Map URL; `SceneManager/MapUrl` in `config.xml` when empty |
| `ReadConfiguration` | true | Reads `config.xml` overrides |
| `Settings` | `SceneManagerSettings.Default` | See above |
| `MaximumCommandsPerTick` | 128 | Scene commands applied per update outside a started frame |
| `MaximumPooledObjects` | 4096 | Free GameObjects kept per pool |
| `PooledObjectReserve` | 1024 | Free GameObjects prewarmed ahead of demand |
| `PoolPrewarmTime` | 0.001 s | Prewarming time per update |
| `InitialAltitude` | 500 m | Altitude of the first camera pose above the map origin |

## PlatformSettings

`CSW.Unity.PlatformSettings` is the `Settings` field of `PlatformComponent`.
`Platform.Start` applies it once per platform start.

| Field | Default | Meaning |
| --- | --- | --- |
| `MessageLevel` | `PERF_DEBUG` | Lowest GizmoSDK message level routed to the Unity log |
| `LocalRegistry` | `config.xml` | Local registry file; none when empty |
| `InstallMonitor` | true | Installs the GizmoSDK monitor, at most once per process |
| `MonitorUrl` | empty | Monitor URL; the platform default when empty |
| `EnableTracing` | false | Runs a performance tracer for all threads |
| `EnableMemoryMonitoring` | false | Traces native allocations and publishes memory values; heavy load |
| `EnableFrameRateMonitoring` | false | Publishes the frame rate to the monitor |
| `PreventScreenSleep` | true | Keeps the screen awake while the platform is started |
| `AndroidDefaultRegistry` | true | Android: uses the application files folder for the default registry |
| `AndroidMulticastLock` | true | Android: holds a Wi-Fi multicast lock while the platform is started |

## NavigationControl

| Field | Default | Meaning |
| --- | --- | --- |
| `MapControl` | none | The map control; the one on the same GameObject when empty |
| `InitialModel` | `UFO` | The first active motion model: `UFO`, `FlyingCarpet` or `MapExplorer` |
| `InvertMouse` | false | Applied to `CSW.Input.InvertMouse` of the navigator |

## CSWViewer

| Field | Default | Meaning |
| --- | --- | --- |
| `ShowHud` | true | Shows the HUD; the H key toggles it |
| `PickLift` | 10000 m | Lift of the fallback pick ray |
| `OverviewExtent` | 6000 m | Extent framed by the overview fly-to |
| `TargetExtent` | 600 m | Extent framed by the fly-to the pick |
| `FlyToPitch` | -35 degrees | Pitch of the fly-to views |
| `FlyToDuration` | 4 s | Duration of the fly-to animations |

## DemoFlight

| Field | Default | Command line | Meaning |
| --- | --- | --- | --- |
| `Speed` | 60 m/s | `-csw-demo-speed` | Ground speed |
| `HalfWidth` | 3000 m | `-csw-demo-size` | Half the east-west extent; the eight is a third as wide north-south |
| `Altitude` | 200 m | `-csw-demo-altitude` | Height above the map origin at the crossing |
| `Pitch` | -25 degrees | `-csw-demo-pitch` | View angle above the horizon |
| `InfiniteFarPlane` | true | `-csw-demo-infinite 1` or `0` | Sets the infinite far plane of the map control when the flight starts |
