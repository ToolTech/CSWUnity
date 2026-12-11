# Frequently asked questions and troubleshooting

This chapter collects the questions and failures that come up most often
when CSWUnity is installed, a map is streamed and the reference viewer is
used. Each answer points to the chapter with the details.

## Classes and mechanisms

Most failures are reported in three places:

| Where | What |
| --- | --- |
| The Unity console and the GizmoSDK message log | Platform, configuration and load messages, warnings of `NavigationControl` and `Factory`, exceptions from `MapControl.Start` |
| `MapControl.State` and `MapControl.Error` | `Faulted` with the failure text of the session; `Failed` is raised once |
| The HUD of the reference viewer and the F1 overlay | Map state, URL, coordinate system, navigation diagnostics, build statistics |

`PlatformSettings.MessageLevel` decides which GizmoSDK messages reach the
console; the default, `PERF_DEBUG`, shows nearly all of them.

## Use and choice

### Installation

**Unity reports `DllNotFoundException` or missing CSW and GizmoSDK
assemblies.**
The generated package `com.saab.csw.dependencies` is missing or stale. Close
Unity, run `setup.bat` (or `setup.sh`) in the repository root and open the
project again. With a local NuGet drop, use the stager's `stage --local`
option. See [Installation and project layout](installation.md).

**The stager refuses the packages because of a version cohort.**
All CSW packages must have the same version, and all GizmoSDK packages must
have the version that the CSW packages were built with. A mixed local drop,
for example a new CSW build with an old GizmoSDK, fails the check on
purpose. Stage a complete, matching drop, or update the pinned versions in
the dependency project together.

**The stager finds a native library with the wrong machine type.**
The first profile is Windows x64 only. Make sure the drop contains the
`win-x64` native libraries.

**Navigation does not react to the mouse or the keyboard.**
The project must have *Active Input Handling* set to *Input Manager* or
*Both*. With only the Input System package, assign your own `IInputSource`;
see [Navigation](navigation.md).

### Maps

**Nothing appears and `MapControl` is disabled after Play.**
`StartStreaming` failed in `Start`, and the exception is in the console. The
usual causes are a missing `ViewCamera`, no builders, and no map URL in
`MapUrl` or in `SceneManager/MapUrl` of `config.xml`.

**`State` stays `Loading`, or turns `Faulted` with a load error.**
Check the URL in `LoadedMapUrl`; GizmoSDK expands `%VARIABLE%` and `$(key)`
in it. Check that the map is reachable from the player as well as from the
editor; the player reads `config.xml` from its working folder.

**The session faults with an inbox overflow.**
The main thread did not drain the scene commands for a long time, for
example during a long editor pause or a blocking script. Avoid blocking the
main thread while streaming; the session is restarted with `OpenMap` or by
disabling and enabling the control.

**`SynchronizeFrames` faults the session.**
A synchronized tick waits at most `FrameWaitTimeout` seconds for its
refresh. A timeout of zero or less faults the next synchronized tick; set a
positive value.

**The map looks coarse or loads slowly.**
Increase `DynamicLoaders`, check `LodFactor` and
`LodReferenceFieldOfView`, and look at the build statistics in the F1
overlay. Keep `PrepareMeshesOnLoaders` enabled. See
[The map: MapControl and the scene pipeline](map-control.md).

### Camera and navigation

**My script moves the Unity camera, but the camera jumps back.**
The camera transform is written by `CSW.Unity.Camera` on every
presentation. Set the pose with `MapControl.Camera.SetPose` or through the
navigator; see [Coordinates and conversion](coordinates.md).

**`NavigationControl` warns that the navigator cannot resolve the coordinate
system.**
The map's coordinate system definition is not known to the navigation
platform. Navigation still runs, but the surface and the geodetic frame may
be wrong. Check the map's coordinate system and the CSW and GizmoSDK
versions.

**F2 resets the diagnostics instead of switching models.**
While the F1 overlay is visible, both the overlay and the navigator react to
F2. Hide the overlay or rebind the navigator's `SwitchModel` key action.

**The mouse is inverted, or not, after a restart of the reference viewer.**
The viewer saves the I key choice in `PlayerPrefs` and restores it in
`Awake`, over the Inspector value of `NavigationControl.InvertMouse`.

### Picking

**A click close to the ground returns no hit.**
The native intersector can miss where the finest levels of detail along the
ray are not resident. The reference viewer submits a second ray from
`PickLift` metres behind the camera and uses its hit as a fallback; do the
same in your own picking, or click again when the area has loaded. See
[The CSWReference viewer](reference-viewer.md).

**A pick returns `Unavailable`.**
The navigator has no surface query, because no map is attached or the map
control is not running.

**The picked position is far from where I clicked.**
On a geodetic map the observer's ray direction is in its local east, north
and up frame, and the surface query expects metric space. Rotate the
direction with `Observer.GetENU` and convert the origin with
`Frame.ToMetric`, as the viewer does.

## Hints

::: {.manual-howto}
*How to:* collect information for a problem report.

1. Run the reference viewer with `-csw-tour-capture <folder>`.
2. Keep the screenshots and the player log; each tour step writes the HUD to
   the log.
3. Add the versions of `artifacts/unity-packages/com.saab.csw.dependencies`
   and the map URL.
:::

::: {.manual-note}
**Note:** The Unity Editor keeps native libraries loaded until it is closed.
Close the editor before you stage new CSW or GizmoSDK packages.
:::

## References

- [Stage NuGet dependencies](../../../../howto/stage-nuget-dependencies.md),
  [Configure runtime initialization](../../../../howto/configure-runtime-initialization.md),
  [Load a MapGen map](../../../../howto/load-mapgen-map.md)
- [Runtime initialization](../../../../design/runtime-initialization.md)
