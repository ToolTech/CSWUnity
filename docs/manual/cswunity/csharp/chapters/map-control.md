# The map: MapControl and the scene pipeline

`CSW.Unity.MapControl` is the component that streams one map into a Unity
scene. It starts a `CSW.SceneManager` session, sends it the camera of every
frame, receives the scene commands that describe the streamed scene graph and
realizes them as GameObjects, meshes and materials under one root. This
chapter describes the component, its life cycle and settings, the pipeline
from loader threads to GameObjects, and the rules for the main thread.

## Classes and mechanisms

### MapControl

`MapControl` is a sealed `MonoBehaviour` with `DefaultExecutionOrder(-2000)`.
Its Inspector fields are borrowed scene components and settings:

| Field | Default | Meaning |
| --- | --- | --- |
| `ViewCamera` | (required) | The Unity camera that renders the map |
| `TargetParent` | the GameObject | Parent of the scene root |
| `Builders` | (at least one) | The `GeometryBuilderBase` components that select and build the geometry, such as `AssetNodeBuilder` and `TerrainNodeBuilder` |
| `Foliage`, `TerrainShading`, `Diagnostics` | none | Optional modules: `FoliageModule`, `MapShadingModule`, `StreamingDiagnosticsOverlay` |
| `MapUrl` | empty | The map to stream |
| `ReadConfiguration` | true | Applies `config.xml` overrides such as `SceneManager/DynamicLoaders` |
| `Settings` | `SceneManagerSettings.Default` | Settings of the native SceneManager and the build budget |
| `MaximumCommandsPerTick` | 128 | Scene commands applied per update outside a started frame |
| `MaximumPooledObjects` | 4096 | Free GameObjects kept per pool |
| `PooledObjectReserve`, `PoolPrewarmTime` | 1024, 0.001 s | Pool prewarming ahead of demand and its time budget per update |
| `InitialAltitude` | 500 m | Altitude of the first camera pose above the map origin |

At run time it exposes the session:

| Member | Meaning |
| --- | --- |
| `State` | `MapControlState.Stopped`, `Loading`, `Running` or `Faulted` |
| `LoadedMapUrl`, `Error`, `CompletedFrames` | The resolved URL, the failure text and the number of committed refreshes |
| `Scene` | The `CSW.Unity.StreamingMap.UnityScene` with the GameObjects of the map |
| `Coordinates` | The `SceneCoordinateContext` of the map: definition, origin, local axes |
| `Camera` | The `CSW.Unity.Camera` with the double-precision pose |
| `CameraFactory` | Creates a derived camera; assign before streaming starts |
| `Failed`, `FrameCommitted` | Events for a session failure and a committed refresh |
| `StartStreaming(mapUrl)`, `OpenMap(url)`, `ClearMap()`, `StopStreaming()` | Session control |
| `CreateSurfaceQuery()` | A `CSW.SurfaceQuery` of the current map, or null |

The map URL is the argument of `StartStreaming`, otherwise `MapUrl`,
otherwise `SceneManager/MapUrl` in `config.xml`. GizmoSDK expands `%VARIABLE%`
environment variables and `$(key)` registry keys in the URL when it loads the
map.

### Life cycle

```mermaid
stateDiagram-v2
	[*] --> Stopped
	Stopped --> Loading : Start / OnEnable, StartStreaming
	Loading --> Running : map loaded
	Loading --> Faulted : load error
	Running --> Loading : OpenMap
	Running --> Faulted : session failure
	Running --> Stopped : OnDisable, StopStreaming
	Faulted --> Stopped : StopStreaming
	Loading --> Stopped : StopStreaming
```

Figure: States of `MapControl.State`. The component starts streaming in
`Start`, stops in `OnDisable` and `OnDestroy`, and restarts when it is enabled
again.

`StartStreaming` acquires a platform reference, resolves the URL, creates the
coordinate context and the camera, creates the `UnityScene` and the session
and opens the map. A startup failure in `Start` is reported through the
GizmoSDK message system and disables the component. `StopStreaming` disposes
the session, the scene and the coordinate context and releases the platform
reference last; the last released reference stops the dynamic loaders.

The camera is created through the camera factory, or as a plain
`CSW.Unity.Camera` when no factory is set. The installed camera must present
through `ViewCamera`:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/MapControl.cs" region="camera-factory"}
```

### The frame loop

Each Unity frame `MapControl` applies the current settings, samples the
camera into a `CameraFrame` and ticks the session. Unsynchronized sessions
tick in `Update`; synchronized sessions tick in `LateUpdate`. `LateUpdate`
then presents the camera and lets the scene finish the frame:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/MapControl.cs" region="frame-loop"}
```

A tick submits the refresh of the sampled camera to the SceneManager: the
traversal mode, the camera position and settings, the LOD factor and a scene
refresh. It also drains the command inbox and applies the commands to the
scene. When `Camera.OwnsProjection` is true, `MapControl` presents the camera
once more just before the Unity camera renders, through `Camera.onPreCull` in
the built-in pipeline and `RenderPipelineManager.beginCameraRendering` in a
scriptable pipeline.

### From loader threads to GameObjects

```mermaid
flowchart LR
	subgraph native["Native threads"]
		load["Loader threads<br/>load subtree"] --> prep["PrepareReference<br/>PreparedMesh.Create"]
		prep --> attach["SceneManager<br/>attach, traverse"]
		attach --> cmd["Command buffers"]
	end
	cmd --> inbox["Bounded inbox"]
	subgraph main["Unity main thread"]
		inbox --> capture["Capture under edit lock"]
		capture --> publish["Publish after unlock:<br/>GameObjects, meshes, textures"]
		publish --> present["Camera.Present"]
	end
```

Figure: The scene pipeline of a streaming map. The edit lock is held only
while the main thread captures command data.

1. The dynamic loader threads load the subtrees of the map. While a subtree is
   still private to its loader, the `PrepareReference` delegate of
   `CSW.SceneManager` copies each geometry into Unity's vertex layout as a
   `PreparedMesh`, in parallel and without the edit lock.
2. The SceneManager attaches the subtree, traverses the scene for the
   submitted camera and posts command buffers. A native callback enqueues them
   into a bounded inbox; an overflow faults the session rather than blocking a
   native thread.
3. The main thread tries the edit lock without waiting, captures the node data
   of the queued commands, including the prepared meshes, and releases the
   lock.
4. After the unlock the main thread publishes the captured data: it takes
   GameObjects from the pools, uploads the meshes and textures, and creates,
   moves or returns the occurrences. Outside a started frame at most
   `MaximumCommandsPerTick` commands are applied per update; a started frame
   always runs to its end.

### SceneManager delegates

`CSW.SceneManager` has managed delegates (`CheckCapability`,
`PreBuildReference`, `UpdateReference`, `PreDestroyReference` and
`PrepareReference`) that let an application take part in node processing.
They run on SceneManager and loader threads, never on the Unity main thread:
the first four while the native side holds the edit lock, `PrepareReference`
on parallel loader threads without it, before the subtree is attached. When a
delegate is not set, the native implementation runs without any managed call;
when a delegate throws, the exception is reported and the native
implementation runs instead.

CSWUnity sets only `PrepareReference`, and only when
`Settings.PrepareMeshesOnLoaders` is true. It moves the expensive mesh copy
off the main thread; textures are still read on the main thread. Prepared
meshes that do not reach the scene expire after 20 seconds.

### Scene, factories and builders

`UnityScene` owns the GameObjects of the map. Its root is named *CSW Scene*;
free GameObjects wait in pools under *CSW Pool*. It reports the map through
events that are raised on the main thread: `OnNewTerrain`, `OnNewGeometry`,
`OnNewCrossboard`, `OnNewLod`, `OnNewLoader`, `OnEnterPool`,
`OnRemoveGeometry`, `OnRemoveTerrain`, `OnPreTraverse`, `OnPostTraverse`,
`OnMapChanged`, `OnMapLoadError`, `OnUpdateCamera` and `FrameCommitting`.
`Generation` changes with every map, and `InstanceCount`,
`PooledObjectCount`, `MeshCount` and `MaterialCount` describe the scene.

Each scene graph node is realized by the `CSW.Unity.Factory` registered for
its GizmoSDK type (`gzNode`, `gzGroup`, `gzTransform`, `gzRoiNode`,
`gzGeometry`, `gzLod`, `gzCrossboard`, `gzDynamicLoader`), and geometry is
built by the first builder in `Builders` that accepts the node. The chapter
[Extending CSWUnity](extending.md) shows how to replace them.

### Settings

`SceneManagerSettings` is a structure in `CSW.Unity.StreamingMap`. Change its
fields on `MapControl.Settings`. `Update` applies the frame settings
(`OmniView`, `SynchronizeFrames`, `FrameWaitTimeout`, `InfiniteFarPlane`,
`LodFactor`, `LodReferenceFieldOfView`) every frame; the others
(`MaxBuildTime`, `DynamicLoaders`, `IntersectMask`, `PrepareMeshesOnLoaders`)
apply when streaming starts. The appendix
[Settings](../appendices/settings.md) lists all fields and their defaults.

### Diagnostics

Assign a `StreamingDiagnosticsOverlay` to `Diagnostics` to see frame times and
the mesh and texture build statistics of the scene. F1 toggles the overlay;
while it is visible, F2 resets its measurements and F3 toggles VSync.
`UnityScene` provides the statistics through `IStreamingDiagnosticsProvider`.

## Use and choice

- Let the component start itself in the common case. To choose the URL at
  run time, call `StartStreaming(url)` before `MapControl.Start` runs, for
  example from `Awake` of your own script; `Start` then does not start a
  second session.
- Use `OpenMap` to change the map of a running control; it resets the camera
  pose and starts a new scene generation. `ClearMap` removes the map and keeps
  the control.
- Keep `PrepareMeshesOnLoaders` enabled. Disable it only to compare timings;
  the main thread then copies every mesh.
- Use `SynchronizeFrames` when the rendered scene must match the camera of its
  refresh exactly, for example for image capture. The committed camera then
  lags the requested one by one tick.
- Use `InfiniteFarPlane` for views to the horizon; the camera then owns the
  projection.

Common mistakes:

- Starting without a `ViewCamera` or without builders; `StartStreaming`
  throws.
- Keeping a `SurfaceQuery` or GameObject references across a map change.
  Release them when `Scene.Generation` changes.
- Touching the GameObjects of the scene from a SceneManager delegate or
  another thread.

## Examples

A surface query is answered by the native SceneManager on its own worker, so
the host never answers its requests; the caller owns the query:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/MapControl.cs" region="surface-query"}
```

The navigation control creates the query when it attaches to a map; see
[Navigation](navigation.md).

## Hints

::: {.manual-howto}
*How to:* stream a map in a new scene.

1. Create a GameObject and add `PlatformComponent`, `MapControl`,
   `AssetNodeBuilder` and `TerrainNodeBuilder`.
2. Assign the main camera to `ViewCamera` and the two builders to
   `Builders`, with their materials.
3. Set `MapUrl`, or `SceneManager/MapUrl` in `config.xml`.
4. Add a `NavigationControl` to move the camera, and optionally a
   `StreamingDiagnosticsOverlay` assigned to `Diagnostics`.
5. Press Play and watch `State` change from Loading to Running.
:::

::: {.manual-warning}
**Warning:** All `MapControl` and `UnityScene` members run on the Unity main
thread. `UnityScene` throws when it is called from another thread.
:::

::: {.manual-note}
**Note:** A session failure, such as an inbox overflow or a load error, sets
`State` to `Faulted`, stores the text in `Error` and raises `Failed`. Stop
and start streaming, or open another map, to recover.
:::

::: {.manual-reflection}
**Design reflection:** Native threads never wait for Unity. The bounded inbox
and the non-blocking edit lock keep the main thread from stalling the loaders
and the loaders from stalling the frame; the price is that a scene change
becomes visible one tick later.
:::

## References

- [`MapControl.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/MapControl.cs),
  [`MapSession.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity.StreamingMap/MapSession.cs),
  [`SceneManagerSettings.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity.StreamingMap/SceneManagerSettings.cs),
  [`UnityScene.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity.StreamingMap/Scene/UnityScene.cs),
  [`PreparedMeshCache.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity.StreamingMap/Scene/PreparedMeshCache.cs),
  [`PreparedMesh.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity.StreamingMap/Interop/PreparedMesh.cs)
- [Streaming map pipeline](../../../../design/streaming-map-pipeline.md),
  [Command loop and locks](../../../../design/command-loop-and-locks.md)
- [Load a MapGen map](../../../../howto/load-mapgen-map.md),
  [Configure runtime initialization](../../../../howto/configure-runtime-initialization.md)
- CSW.SceneManager C# Programmer's Manual in the CSW repository: the
  delegates, commands and surface queries.
