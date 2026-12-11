# Introduction

CSWUnity is the Unity Engine realization of CSW. It streams the maps of the
CSW SceneManager into a Unity scene as GameObjects, meshes and materials,
presents them through a Unity camera, and moves that camera with the CSW
navigator. Everything that does not depend on Unity stays in CSW; CSWUnity
adds only the Unity component, scene, factories, presentation and input.

This chapter places CSWUnity between CSW, GizmoSDK and Unity, names its
packages and namespaces, and introduces the CSWReference viewer that the
following chapters use as their example.

## Classes and mechanisms

### CSW and the Unity layer

CSW is the generic, engine-neutral entry point for applications and AI agents.
Its libraries are used in the same way from any engine and from programs
without an engine:

| CSW library | C# namespace | Purpose |
| --- | --- | --- |
| CSW.SceneManager | `CSW` (`SceneManager`, `SurfaceQuery`) | Loads and streams a map, builds the scene graph on loader threads and reports it as commands |
| CSW.Navigation | `CSW` (`Navigator`, `Observer`, `Input`, `InputState`, motion models) | Moves an observer with motion models, constraints, fly-to and surface queries |
| GizmoSDK | `GizmoSDK.GizmoBase`, `GizmoSDK.Gizmo3D`, `GizmoSDK.Coordinate` | Scene graph, platform, messages, configuration and coordinate systems below CSW |

CSWUnity realizes these for Unity. Its types are `CSW.Unity.<Class>`: they
couple a generic CSW object to a Unity object and do the work that only an
engine can do, such as creating GameObjects, reading the Unity input devices
or converting between the GizmoSDK and the Unity axes:

| CSWUnity class | Realizes | Purpose |
| --- | --- | --- |
| `CSW.Unity.MapControl` | `CSW.SceneManager` | The component that streams one map into the scene of one Unity camera |
| `CSW.Unity.NavigationControl` | `CSW.Navigator` | The component that moves the map camera with the CSW navigator |
| `CSW.Unity.IInputSource`, `CSW.Unity.InputManagerSource` | `CSW.InputState` | The Unity device layer that fills the generic input state |
| `CSW.Unity.Camera` | The SceneManager camera | The double-precision camera pose and its presentation on a Unity camera |
| `CSW.Unity.Conversion` | | The conversion between GizmoSDK and Unity positions, directions and rotations |
| `CSW.Unity.Platform`, `CSW.Unity.PlatformComponent` | `CSW.Platform` | Platform startup, message routing and reference counting in a Unity process |
| `CSW.Unity.StreamingMap.UnityScene` | The scene graph of the map | The GameObjects, pools, meshes and events of the streamed scene |

The division is deliberate. `CSW.Input` is generic: it turns an
`InputState` of keys, buttons and mouse deltas into navigation. The code that
reads a Unity keyboard and mouse into that state, `InputManagerSource`, is
engine-specific and comes with the engine choice. An application that only
needs to navigate a map talks to `CSW.Navigator`; it reaches for the
`CSW.Unity` types only when it needs Unity-specific control, such as its own
camera, its own device layer or its own GameObjects for map nodes.

::: {.manual-reflection}
**Design reflection:** CSWUnity is the Unity Engine Provider of the CSW engine
integration levels. The generic control of maps, players, positions, paths
and objects is moving to the CSW library `CSW.WorldControl`, starting with a
generic `CSW.MapControl`. When it is available, `CSW.Unity.MapControl` uses it
and keeps only the Unity component, scene, factories, presentation and events.
Code that uses the generic CSW classes today keeps working when that happens;
code that depends on internal session classes does not.
:::

### Names

Three names are used for the same technology:

- **StreamingMap** is the CSW technology of streaming maps.
- **`CSW.Unity.StreamingMap`** is the namespace through which CSWUnity
  exposes StreamingMap in Unity: the scene, the settings, the coordinate
  context, the diagnostics and the rendering modules.
- **CSWUnity** is the project: the Unity package `com.saab.csw`, the Unity
  project `projects/CSWUnity` with the CSWReference viewer, the tests and the
  documentation.

Engine-independent classes are `CSW.<Class>`; every class coupled to Unity is
`CSW.Unity.<Class>`; engine-independent utilities are `CSW.Utility.<Class>`.

### Assemblies

| Assembly | Content |
| --- | --- |
| `CSW.Unity` | The runtime: `MapControl`, `NavigationControl`, `Camera`, `Conversion`, `Platform`, the builders, factories and the `CSW.Unity.StreamingMap` namespace |
| `CSW.Unity.StreamingMap.Interop` | The unsafe mesh and texture export of the native bridge and `CSW.Unity.StreamingMap.PreparedMesh`, used by `CSW.Unity` |
| `CSW.Unity.Demo` | The CSWReference viewer `CSW.Unity.Demo.CSWViewer` and the demo flight `CSW.Unity.Demo.DemoFlight` |
| `CSW.Unity.Demo.Editor` | The editor menu that builds the viewer player |
| `CSW.Unity.Tests`, `CSW.Unity.Tests.PlayMode` | Edit mode and play mode tests |

The managed CSW and GizmoSDK assemblies (`Navigation`, `SceneManager`,
`Gizmo3D`, `GizmoBase`, `Coordinate`, `GizmoDistribution`) and their native
libraries come from NuGet packages, which the setup scripts stage into the
Unity package `com.saab.csw.dependencies`; see
[Installation and project layout](installation.md).

### The CSWReference viewer

The scene `Assets/Scenes/CSWReference.unity` of the Unity project is the
reference viewer of the new generation. One GameObject carries a
`MapControl`, a `NavigationControl` and the viewer component
`CSW.Unity.Demo.CSWViewer`, which controls the map only through the CSW
interfaces: the number keys select the motion models of the navigator, a click
picks the surface through `CSW.SurfaceQuery`, T flies to the picked point and
O to an overview, G toggles a demo flight, I inverts the mouse and H toggles a
heads-up display. The chapter [The CSWReference viewer](reference-viewer.md)
walks through it.

## Use and choice

Use the components in the scene for the common case: add a `MapControl` with
a camera and builders, a `NavigationControl` and a `PlatformComponent` to one
GameObject, and the map streams and navigates without code. Control the map
from scripts through `CSW.Navigator`, `CSW.Observer` and `CSW.SurfaceQuery`,
which the components expose. Use the `CSW.Unity` extension points, described
in [Extending CSWUnity](extending.md), only for Unity-specific needs.

## Examples

The viewer selects a motion model with a number key and flies to an overview
or the picked point, using only the navigator of the navigation control:

```{.csharp include="projects/CSWUnity/Assets/Demo/CSWViewer.cs" region="viewer-keys"}
```

## Hints

::: {.manual-note}
**Note:** CSWUnity is the Unity counterpart of CSW. Read the CSW manuals for
the behavior of the generic classes; this manual describes what the Unity
layer adds and how the two meet.
:::

## References

- [`README.md`](../../../../../README.md) of the repository: naming, setup and
  the project layout.
- [`CHANGELOG.md`](../../../../../CHANGELOG.md), version 5.0: the new
  generation with the CSWReference viewer, `NavigationControl`, the NuGet
  stager, prepared meshes and SceneManager delegates.
- The design notes in [`docs/design`](../../../../design/README.md).
- CSW C# Programmer's Manual, CSW.Navigation C# Programmer's Manual and
  CSW.SceneManager C# Programmer's Manual in the CSW repository.
