# Navigation

Navigation in CSWUnity is the generic CSW navigation running on a Unity
camera. The motion models, gestures, key bindings, constraints, fly-to and
surface picking all belong to `CSW.Navigation`; CSWUnity adds the component
that connects them to a `MapControl` and the input source that reads Unity's
devices. This chapter describes `CSW.Unity.NavigationControl`,
`CSW.Unity.IInputSource` and `CSW.Unity.InputManagerSource`, and how an
application selects models, inverts the mouse and picks the surface.

## Classes and mechanisms

```mermaid
classDiagram
	class NavigationControl {
		+MapControl MapControl
		+string InitialModel
		+bool InvertMouse
		+IInputSource InputSource
		+Navigator Navigator
		+bool IsAttached
	}
	class IInputSource {
		<<interface>>
		+Read(view, state)
		+SetCursorHidden(hidden)
	}
	class InputManagerSource
	class Navigator
	class Input
	class Observer
	class SurfaceQuery
	NavigationControl --> MapControl
	NavigationControl *-- Navigator
	NavigationControl --> IInputSource
	IInputSource <|.. InputManagerSource
	Navigator *-- Input
	Navigator *-- Observer
	Navigator o-- SurfaceQuery
```

Figure: The navigation control borrows its map control and input source and
owns its navigator; the navigator holds the surface query of the map.

### NavigationControl

`NavigationControl` is a sealed `MonoBehaviour` with
`DefaultExecutionOrder(-2100)`, so it writes the camera pose before the map
control samples it. Its Inspector fields:

| Field | Default | Meaning |
| --- | --- | --- |
| `MapControl` | the `MapControl` on the same GameObject | The map whose camera is moved |
| `InitialModel` | `UFO` | The motion model that is active first: `UFO`, `FlyingCarpet` or `MapExplorer` |
| `InvertMouse` | false | Inverts vertical mouse look; applied to `CSW.Input.InvertMouse` |

At run time:

| Member | Meaning |
| --- | --- |
| `InputSource` | The `IInputSource` that fills the device state; an `InputManagerSource` when none is assigned. Borrowed, never disposed |
| `Navigator` | The `CSW.Navigator`; null until the map control has a camera and after the component is disabled |
| `IsAttached` | Whether the navigator moves the camera of the current map |
| `NavigationEvents` | Raised after a step with `CSW.NavigatorEvents` and their view position in pixels from the top-left corner |

### Attaching to a map

Each update the control checks the map control. Without a camera, scene or
resolved coordinate system, or when the map control is faulted, it detaches.
Otherwise it creates the navigator once: it acquires a platform reference,
registers the default models (UFO, FlyingCarpet and MapExplorer) and
activates `InitialModel`, with a warning when no model has that name.

When the camera has its first pose, the control attaches the navigator to the
map. It gives the navigator the coordinate system of the map and a surface
query of the map control, and takes the current pose as the home pose:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/NavigationControl.cs" region="attach"}
```

The control detaches and attaches again when the camera, the scene generation
or the coordinate system changes, that is when a new map is opened.
Detaching cancels a fly-to and a running gesture and releases the surface
query. Disabling the component destroys the navigator.

### The navigation step

After attaching, every update copies the camera pose into the observer of the
navigator, reads the device state, steps the navigator with the unscaled
frame time and writes the observer pose back to the camera:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/NavigationControl.cs" region="step"}
```

The observer pose is a global map position with a GizmoSDK orientation, so
the orientation is converted with `Conversion`. A pose that other code wrote
to the camera since the last step is adopted by the observer, so scripts can
still place the camera. After the step the control hides or shows the cursor
as the navigator asks and raises `NavigationEvents` for clicks, arrivals,
model switches and resets.

### Input sources

`IInputSource` is the engine-specific device layer. It writes one frame of
raw device state into a `CSW.InputState`; the generic `CSW.Input` of the
navigator turns that state into gestures, key actions and motion:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/IInputSource.cs" region="input-source"}
```

`InputManagerSource` implements it with the Unity Input Manager. It reads
the mouse buttons, the modifiers, the wheel, the view size and the keys that
the navigation binds (W, A, S, D, Q, E, R, F, N, the arrow keys, Page Up,
Page Down, Space, F2, Home and Escape). The mouse delta is the difference of
successive positions, so the project needs no Input Manager axes. The state
is cleared while the application has no focus. The source requires the
legacy Input Manager (`ENABLE_LEGACY_INPUT_MANAGER`, *Active Input Handling*
set to *Input Manager* or *Both*); without it every state is cleared. Its
static `ToViewState` converts Unity screen
positions, which start at the bottom-left corner, to the view-relative,
top-left based positions of `CSW.Navigation`:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/InputManagerSource.cs" region="view-state"}
```

`Read` and `SetCursorHidden` are virtual, and the protected `Fill` writes the
Input Manager state for a given view rectangle and focus, so a derived source
can add or remap devices.

### Inverted mouse

`CSW.Input.InvertMouse` is a generic navigation setting. `NavigationControl`
exposes it in the Inspector as `InvertMouse` and applies it to the input of
the navigator whenever it changes:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/NavigationControl.cs" region="invert-mouse"}
```

Set `NavigationControl.InvertMouse` rather than `Navigator.Input.InvertMouse`;
the control would otherwise overwrite the value when the navigator is
created again. The reference viewer stores the user's choice in
`PlayerPrefs`; see [The CSWReference viewer](reference-viewer.md).

### Motion models

The default models are those of `CSW.Navigation`:

| Model | Input profile | Use |
| --- | --- | --- |
| `UFO` | Fly | Free flight with mouse look; speed follows height |
| `FlyingCarpet` | Fly | Flight that keeps a clearance above the ground |
| `MapExplorer` | Map | Pan, orbit and zoom around picked surface points |

F2 switches to the next model and Home returns to the home pose; both are key
bindings of `CSW.Input` and can be changed with `SetKeyBinding`. Further
models, such as `TopDown`, `OrbitTarget`, `Walk` and the `FlyTo` model, are
created with `CSW.MotionModel.Create` and registered with
`Navigator.AddModel`. Model parameters are set through the typed model
classes, for example `UfoModel.Speed` or `MapExplorerModel.LockNorthUp`.

### Surface queries

The navigator finds the ground, pivots and fly-to targets through
`Navigator.SurfaceQuery`. `NavigationControl` sets it to the query that
`MapControl.CreateSurfaceQuery` returns, which the native SceneManager
answers on its own worker thread from the streamed scene. Where the map has no
answer, the navigator uses its fallback surface, the ellipsoid or the map
plane; `Navigator.Diagnostics.FallbackInUse` tells when.

An application can submit its own rays to `Navigator.SurfaceQuery`:
`SubmitRay` and `SubmitVerticalProbe` return a request id, and `Poll` returns
a `SurfaceHit` with the status `Pending`, `Hit`, `Miss` or `Unavailable`, the
position as a metric (geocentric) position, the normal and the distance.
Queries are asynchronous: poll in later frames, and cancel requests that are
no longer needed. The reference viewer shows a complete pick.

## Use and choice

- Add `NavigationControl` to the GameObject of the `MapControl` for
  interactive navigation. Use `MapControl.Camera.SetPose` directly when the
  camera follows a simulation and the user does not navigate; disable the
  navigation control then, as `DemoFlight` does.
- Use `Navigator.FlyToTarget` for animated camera moves; it respects the
  surface, the constraints and user interruption
  (`InterruptFlyToOnInput`).
- Use `NavigationEvents` for clicks on the map (`Select`, `AddSelect`,
  `Context`); the navigator has already separated clicks from drags.
- Write an `IInputSource` for the Input System package, a remote client or
  automated tests; keep the device layer out of the navigation logic.

Common mistakes:

- Moving the Unity camera transform; the next presentation overwrites it.
  Move `MapControl.Camera` or the navigator.
- Disposing the assigned input source while the control uses it, or
  expecting the control to dispose it.
- Keeping a reference from a `using` getter, such as `Navigator.Observer` or
  `Navigator.SurfaceQuery`, without disposing it; each getter returns a new
  counted reference.

## Examples

The reference viewer selects models with the number keys and flies to the
map origin or to the picked point; see
[The CSWReference viewer](reference-viewer.md) for the full excerpts.

```{.csharp include="projects/CSWUnity/Assets/Demo/CSWViewer.cs" region="fly-to"}
```

## Hints

::: {.manual-howto}
*How to:* start in the map explorer model with an inverted mouse.

1. Select the GameObject with `NavigationControl`.
2. Set *Initial Model* to `MapExplorer`.
3. Enable *Invert Mouse*.
4. Press Play; F2 still switches models at run time.
:::

::: {.manual-note}
**Note:** The diagnostics overlay also uses F2, to reset its measurements,
while it is visible. Hide the overlay with F1, or rebind the navigator's
`SwitchModel` key action, to avoid the overlap.
:::

::: {.manual-warning}
**Warning:** `InputManagerSource` does not work when the project uses only
the Input System package. Assign your own `IInputSource` then.
:::

::: {.manual-reflection}
**Design reflection:** Only the device layer is engine specific. Gestures,
models, bindings and constraints are the same in every CSW engine
integration, so a user who knows one viewer knows them all, and an AI agent
can drive the same `CSW.Navigator` interface in any engine.
:::

## References

- [`NavigationControl.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/NavigationControl.cs),
  [`IInputSource.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/IInputSource.cs),
  [`InputManagerSource.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/InputManagerSource.cs)
- [Movement models](../../../../design/movement-models.md)
- CSW.Navigation C# Programmer's Manual and cswNavigation C++ Programmer's
  Manual in the CSW repository: models, bindings, constraints, fly-to and
  surface queries.
