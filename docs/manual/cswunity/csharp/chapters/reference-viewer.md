# The CSWReference viewer

The CSWReference scene is the reference viewer of the new generation of
CSWUnity. Its script, `CSW.Unity.Demo.CSWViewer`, controls the map only
through the CSW interfaces: `CSW.Navigator` for models, fly-to and picking,
`CSW.SurfaceQuery` for the surface, and the `MapControl` and
`NavigationControl` components for the rest. It is the example to copy when
you build your own viewer, and it is the scene used to check a release. This
chapter walks through the scene and the script.

## Classes and mechanisms

### The scene

The scene is `projects/CSWUnity/Assets/Scenes/CSWReference.unity`. Its
*CSWMap* GameObject carries the whole map:

| Component | Role |
| --- | --- |
| `PlatformComponent` | Starts the CSW and GizmoSDK platform (execution order -3000) |
| `MapControl` | Streams the map into the scene (-2000) |
| `NavigationControl` | Moves the camera with `CSW.Navigation` (-2100) |
| `CSWViewer` | Keys, picking, fly-to, HUD and tour (-2050) |
| `AssetNodeBuilder`, `TerrainNodeBuilder` | Build the geometry and terrain of the map |
| `StreamingDiagnosticsOverlay` | The F1 diagnostics overlay |
| `FoliageModule`, `MapShadingModule`, `BuiltInHiZDepthPyramid` | Foliage, terrain shading and the depth pyramid they use |

The scene also has the *Main Camera*, which is the `ViewCamera` of the map
control, a *Directional Light* and a *Modules* object. The `MapUrl` of the
scene points to a local test map; set it, or `SceneManager/MapUrl` in
`config.xml`, to your map.

### CSWViewer

`CSWViewer` is a `MonoBehaviour` with `DefaultExecutionOrder(-2050)`: it
runs after the navigation step and before the map control samples the
camera. Its Inspector fields:

| Field | Default | Meaning |
| --- | --- | --- |
| `ShowHud` | true | Shows the HUD |
| `PickLift` | 10000 m | Lift of the fallback pick ray |
| `OverviewExtent` | 6000 m | Extent framed by the overview fly-to |
| `TargetExtent` | 600 m | Extent framed by the fly-to the picked point |
| `FlyToPitch` | -35 degrees | Pitch of both fly-to views |
| `FlyToDuration` | 4 s | Duration of both fly-to animations |

The viewer uses the navigator only while the navigation control is enabled
and attached:

```{.csharp include="projects/CSWUnity/Assets/Demo/CSWViewer.cs" region="fly-to"}
```

`FlyToOverview` frames the map origin and `FlyToPick` the last picked point,
both with the current heading. The picked point is a metric position, so it
is converted with `Frame.FromMetric` into the coordinates of the map.

### Keys

| Key | Action | Handled by |
| --- | --- | --- |
| 1 to 9 | Activate the motion model with that number | `CSWViewer` |
| F2 | Next motion model | `CSW.Input` |
| Home | Return to the home pose | `CSW.Input` |
| O | Fly to the overview of the map origin | `CSWViewer` |
| Click | Pick the surface | `CSW.Input` (Select event), `CSWViewer` |
| T | Fly to the picked point | `CSWViewer` |
| G | Start or stop the demo flight | `CSWViewer` |
| I | Invert the mouse and save the choice | `CSWViewer` |
| H | Show or hide the HUD | `CSWViewer` |
| F1 | Show or hide the diagnostics overlay | `StreamingDiagnosticsOverlay` |
| Esc | Quit a player, except during the demo flight | `CSWViewer` |

The number keys and the fly-to keys work through the navigator:

```{.csharp include="projects/CSWUnity/Assets/Demo/CSWViewer.cs" region="viewer-keys"}
```

The I key toggles `NavigationControl.InvertMouse` and saves the choice in
`PlayerPrefs` under `CSWViewer.InvertMouse`; the viewer restores it in
`Awake`:

```{.csharp include="projects/CSWUnity/Assets/Demo/CSWViewer.cs" region="invert-key"}
```

### Picking

A click that the navigator recognizes as a selection arrives as a
`NavigatorEvents.Select` event with its view position. The viewer turns the
position into a ray of the observer and submits it to the surface query of
the navigator:

```{.csharp include="projects/CSWUnity/Assets/Demo/CSWViewer.cs" region="pick"}
```

The surface query works in metric (geocentric) space. On a geodetic map the
observer's ray direction is in its local east, north and up frame, so the
viewer rotates it with `GetENU` and converts the origin with
`Frame.ToMetric`.

Two rays are submitted. Close to the ground the native intersector can miss,
because the finest levels of detail along the ray are not resident. The
second ray starts `PickLift` metres behind the camera along the same
direction, so it passes through the coarser, resident levels and serves as
the fallback. The viewer polls both each frame:

```{.csharp include="projects/CSWUnity/Assets/Demo/CSWViewer.cs" region="poll-pick"}
```

A lifted hit is used only when the direct ray missed and the hit lies in
front of the camera; its distance is corrected by the lift. The query
reference is released after the answer, and a new click cancels the previous
pick.

### HUD

The HUD is rebuilt four times per second. It shows the map state, URL,
completed frames, coordinate system and error; the active model, navigation
state, speed, clearance, constraints and fallback use from
`Navigator.Diagnostics`; the heading, pitch, roll, altitude and field of view
of the observer; the mouse mode; the last pick; and the numbered model list.
Its footer lists the keys.

### Tour and demo flight

The command line option `-csw-tour` runs a scripted tour; `-csw-tour-capture
<folder>` also saves a screenshot of each step and quits at the end:

```{.csharp include="projects/CSWUnity/Assets/Demo/CSWViewer.cs" region="tour-args"}
```

The tour waits for the first committed frame and then shows the start view
(*01-start*), the overview (*02-overview*), each model (*03-model-n*), a
pick swept from 0.9 to 0.5 of the view height (*04-pick*), the fly-to the
pick (*05-fly-to-pick*), the demo flight (*06-demo-flight*), navigation
again (*07-navigation*) and a round trip of the inverted mouse through
`CSW.Input` (*08-invert-mouse*). Each step writes the HUD to the log.

The G key and the `-csw-demo` option start `DemoFlight`, a figure-eight
flight over the map origin that sets the camera directly; see
[Coordinates and conversion](coordinates.md). It disables the navigation
control while it runs and enables it again when it stops. The appendix
[Viewer reference](../appendices/viewer-reference.md) lists its options.

### Building the player

The editor menu *CSWUnity > Build Viewer Player* builds a Windows player of
the scenes in the build settings into `Builds/CSWUnity-Viewer`, with
`config.xml` and three launchers: *Start Viewer.cmd*, *Start Tour.cmd*
(`-csw-tour`) and *Start Demo.cmd* (`-csw-demo`). Extra launcher arguments
are passed on to the player. Build scripts call the same method:

```bat
Unity.exe -batchmode -quit -projectPath projects\CSWUnity -executeMethod CSW.Unity.Demo.DemoPlayerBuild.Build -logFile build.log
```

## Use and choice

- Start from CSWReference for a new viewer: copy the *CSWMap* GameObject and
  replace `CSWViewer` with your own script, or keep it while you develop.
- Use the tour with screenshots as a smoke test of a map, a package update or
  a player build.
- Keep viewer logic on the CSW interfaces, as `CSWViewer` does: it then works
  with any input source and any motion model.

## Examples

::: {.manual-howto}
*How to:* run the reference viewer.

1. Run `setup.bat` once, then open `projects/CSWUnity` in the Unity Editor.
2. Open `Assets/Scenes/CSWReference.unity`.
3. Set `MapUrl` of *CSWMap* to your map.
4. Press Play, click the map, press T to fly to the pick and H to hide the
   HUD.
:::

::: {.manual-howto}
*How to:* capture the tour from a player.

1. Build the player with *CSWUnity > Build Viewer Player*.
2. Run `CSWUnity.exe -csw-tour-capture tour` in `Builds/CSWUnity-Viewer`.
3. Compare the screenshots in the `tour` folder with an earlier run.
:::

## Hints

::: {.manual-note}
**Note:** The scene does not serialize `NavigationControl.InvertMouse` or
`CSWViewer.PickLift`; the defaults apply, and the saved `PlayerPrefs` value
overrides `InvertMouse` at start.
:::

::: {.manual-warning}
**Warning:** A pick returns `Unavailable` when the map has no surface query,
for example before the map is attached. A pick that lands where no levels
are resident yet may return `Miss` from both rays; click again when the map
has loaded.
:::

::: {.manual-reflection}
**Design reflection:** The viewer uses no Unity raycast and no Unity
collider. Picking, fly-to and models are the same calls an AI agent or
another engine integration makes, which is why the reference viewer checks
the generic interfaces and not only the Unity layer.
:::

## References

- [`CSWViewer.cs`](../../../../../projects/CSWUnity/Assets/Demo/CSWViewer.cs),
  [`DemoFlight.cs`](../../../../../projects/CSWUnity/Assets/Demo/DemoFlight.cs),
  [`DemoPlayerBuild.cs`](../../../../../projects/CSWUnity/Assets/Demo/Editor/DemoPlayerBuild.cs)
- CSW.Navigation C# Programmer's Manual in the CSW repository: fly-to,
  selection events and surface queries.
