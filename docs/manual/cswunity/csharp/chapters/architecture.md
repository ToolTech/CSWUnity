# Architecture

CSWUnity has two layers. The generic layer is CSW: `CSW.SceneManager` streams
the map and `CSW.Navigator` moves the observer, without knowing about Unity.
The Unity layer, `CSW.Unity`, owns the Unity objects: it turns the scene
commands into GameObjects and meshes, presents the camera, reads the devices
and converts between the axes of GizmoSDK and Unity. This chapter shows the
classes of both layers, who owns what, and on which thread each part runs.

## Classes and mechanisms

### Layers

```mermaid
flowchart TB
	subgraph app["Application"]
		viewer["CSWViewer, application scripts, AI agents"]
	end
	subgraph unity["CSW.Unity (Unity Engine Provider)"]
		mc["MapControl"]
		nc["NavigationControl"]
		input["IInputSource / InputManagerSource"]
		cam["Camera, Conversion, Platform"]
		scene["StreamingMap: UnityScene, factories, builders"]
	end
	subgraph csw["CSW (engine-neutral)"]
		sm["CSW.SceneManager, SurfaceQuery"]
		nav["CSW.Navigator, Observer, Input"]
	end
	subgraph gz["GizmoSDK"]
		g3d["Gizmo3D, GizmoBase, Coordinate"]
	end
	viewer --> nav
	viewer --> mc
	viewer --> nc
	nc --> nav
	nc --> input
	nc --> mc
	mc --> sm
	mc --> cam
	mc --> scene
	nav --> sm
	sm --> g3d
	nav --> g3d
	scene --> g3d
```

Figure: Package layers of a CSWUnity application. An application controls
the map through the generic CSW classes and uses the `CSW.Unity` components
that host them; dependencies never point from CSW to the Unity layer.

The application sees two kinds of interface. The generic one is
`CSW.Navigator` with its `CSW.Observer`, `CSW.Input` and `CSW.SurfaceQuery`:
the same calls work in a console program, in another engine or from an AI
agent that drives the view. The engine-specific one is the `CSW.Unity`
components and their extension points, which exist only in Unity.

### Classes

```mermaid
classDiagram
	class MapControl {
		+UnityEngine.Camera ViewCamera
		+GeometryBuilderBase[] Builders
		+string MapUrl
		+SceneManagerSettings Settings
		+MapControlState State
		+UnityScene Scene
		+SceneCoordinateContext Coordinates
		+Camera Camera
		+CameraFactory
		+StartStreaming(mapUrl)
		+OpenMap(url)
		+ClearMap()
		+CreateSurfaceQuery() SurfaceQuery
		+StopStreaming()
	}
	class NavigationControl {
		+MapControl MapControl
		+string InitialModel
		+bool InvertMouse
		+IInputSource InputSource
		+Navigator Navigator
		+bool IsAttached
		+NavigationEvents
	}
	class IInputSource {
		<<interface>>
		+Read(view, state)
		+SetCursorHidden(hidden)
	}
	class InputManagerSource {
		+Read(view, state)
		+ToViewState(state, view, position, delta, wheel)$
	}
	class Camera {
		+GlobalPosition
		+Rotation
		+SetPose(position, rotation)
		+Sample(time, lodFactor) CameraFrame
		+Present()
		+Commit(frame)
	}
	class Navigator {
		+Observer
		+Input
		+SurfaceQuery
		+Step(state, dt)
		+SetActiveModel(index)
		+FlyToTarget(target, extent, heading, pitch, duration)
	}
	class SurfaceQuery {
		+SubmitRay(origin, direction, maxDistance)
		+Poll(id, release) SurfaceHit
		+Cancel(id)
	}
	class UnityScene
	class SceneCoordinateContext
	class MapSession {
		<<internal>>
	}
	class SceneManager
	MapControl *-- MapSession : Session (owned)
	MapSession o-- SceneManager : manager (owned reference)
	MapControl *-- UnityScene : Scene (owned)
	MapControl *-- SceneCoordinateContext : Coordinates (owned)
	MapControl *-- Camera : Camera (owned)
	Camera --> SceneCoordinateContext : Coordinates (borrowed)
	MapControl ..> SurfaceQuery : creates
	NavigationControl --> MapControl : MapControl (borrowed)
	NavigationControl *-- Navigator : Navigator (owned)
	NavigationControl --> IInputSource : InputSource (not disposed)
	IInputSource <|.. InputManagerSource
	Navigator o-- SurfaceQuery : SurfaceQuery (counted)
	NavigationControl ..> Camera : SetPose
```

Figure: The main classes of CSWUnity and the CSW classes they host.
`MapControl`, `NavigationControl`, `Camera`, `IInputSource` and
`InputManagerSource` are in `CSW.Unity`; `UnityScene` and
`SceneCoordinateContext` are in `CSW.Unity.StreamingMap`; `Navigator`,
`SurfaceQuery` and `SceneManager` are in `CSW`. `MapSession` is internal.
"Owned" marks objects that the component creates and disposes; "counted"
marks a CSW reference that keeps the native object alive.

- `MapControl` owns one streaming session per map: an internal `MapSession`
  with the `CSW.SceneManager`, the command pump, the `UnityScene` with its
  GameObjects and pools, the `SceneCoordinateContext` of the map and the
  `CSW.Unity.Camera`. The Unity `ViewCamera` and the builders are borrowed
  scene components.
- `NavigationControl` owns a `CSW.Navigator` and borrows the `MapControl`
  and the input source. On every attach it gives the navigator a new
  `CSW.SurfaceQuery` of the current map.
- `CSW.Unity.Camera` keeps the camera pose in double precision and presents
  it on the Unity camera relative to the last committed frame.
- `Conversion` and `Platform` are static. `PlatformComponent` starts the
  platform from the scene.

### Frame order

The components run in a fixed order within a Unity frame, set by
`DefaultExecutionOrder`:

| Order | Component | Work in the frame |
| --- | --- | --- |
| -3000 | `PlatformComponent` | `Platform.Update`: monitor values and tracer |
| -2100 | `NavigationControl` | Reads the input, steps the navigator and writes the camera pose |
| -2050 | `CSWViewer` | Viewer keys, pick polling and HUD |
| -2000 | `MapControl` | Samples the camera, submits a refresh and applies the scene commands; in `LateUpdate` presents the camera |

The navigator therefore moves the camera before `MapControl` samples it, and
the scene that renders is the one built for the pose of the same frame, or for
the last committed pose when frames are synchronized.

### Threads

```mermaid
sequenceDiagram
	participant Main as Unity main thread
	participant SM as SceneManager thread
	participant L as Loader threads
	Main->>SM: SubmitFrame (camera, LOD, refresh)
	SM->>L: Load and prepare nodes
	L-->>L: PrepareReference: PreparedMesh.Create
	SM-->>Main: Command buffers (bounded inbox)
	Main->>Main: Pump: capture under edit lock
	Main->>Main: Publish: GameObjects, meshes, textures
	Main->>Main: Camera.Present, render
```

Figure: Threads of a streaming map. Native threads produce commands and
prepared meshes; only the Unity main thread touches Unity objects.

The native SceneManager runs its own thread and a configurable number of
dynamic loader threads. They load and build the GizmoSDK scene graph and post
scene commands, which a native callback enqueues into a bounded inbox. The
Unity main thread drains the inbox in `MapControl.Update`, captures the node
data under the SceneManager edit lock, releases the lock and then creates or
updates the GameObjects. The managed delegates of `CSW.SceneManager` run on
the native threads; CSWUnity sets only `PrepareReference`, which builds mesh
data on the loader threads. The chapter
[The map: MapControl and the scene pipeline](map-control.md) explains the
pipeline in detail.

## Use and choice

| Need | Use |
| --- | --- |
| Navigate, fly to a target, query the surface | `CSW.Navigator`, `CSW.Observer`, `CSW.SurfaceQuery` from `NavigationControl.Navigator` |
| Load, change or clear a map | `MapControl.StartStreaming`, `OpenMap`, `ClearMap` |
| Read map positions and local axes | `MapControl.Coordinates` |
| Place Unity content at a map position | `MapControl.Camera` and `Conversion`; see [Coordinates and conversion](coordinates.md) |
| Another input device | An `IInputSource`; see [Extending CSWUnity](extending.md) |
| Another camera behavior | A class derived from `CSW.Unity.Camera` through `MapControl.CameraFactory` |
| Other GameObjects for map nodes | A `Factory` or a `GeometryBuilderBase` |

Prefer the generic interfaces. Code written against `CSW.Navigator` is
portable to other CSW engine providers; code written against the internal
session classes is not part of the API and changes without notice.

## Hints

::: {.manual-warning}
**Warning:** Unity objects may be touched only on the Unity main thread.
`UnityScene` checks it and throws when called from another thread. Code that
runs in a SceneManager delegate runs on a native thread while the scene graph
is locked and must never call Unity.
:::

::: {.manual-reflection}
**Design reflection:** The command inbox decouples the native threads from
the Unity frame. Native threads never wait for Unity, and Unity never waits
for a loader; the edit lock is held only while the main thread copies the data
of the commands, never while it builds GameObjects.
:::

## References

- [`MapControl.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/MapControl.cs),
  [`NavigationControl.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/NavigationControl.cs),
  [`Camera.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/Camera.cs)
- [Scene control and threading](../../../../design/scene-control-and-threading.md),
  [Command loop and locks](../../../../design/command-loop-and-locks.md),
  [Next-generation architecture](../../../../design/next-generation-architecture.md)
- CSW.SceneManager C# Programmer's Manual and CSW.Navigation C# Programmer's
  Manual in the CSW repository.
