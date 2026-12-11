# CSWUnity Programmer's Manual: Chapter Plan

This folder holds the CSWUnity programmer's manual. CSWUnity is the Unity
realization of CSW; the manual describes the `CSW.Unity` layer and how it
connects the generic CSW interfaces (`CSW.SceneManager`, `CSW.Navigation`,
`CSW.Input`) to a Unity scene. It is built with the GizmoSDK manual system by
`build\make_manuals.bat cswunity`; the book list is `csharp/book.lst`.

The manual has a C# edition only. Unity scripts cannot be compiled by the
manual builder, so the book has no example list. Code is shown as named
regions of the real project sources, marked with `// [name]` and
`// [/name]` comment lines; the build checks that every region exists, and
Unity compiles the sources.

## C# edition

| # | Chapter | Source | Status | Existing manual section | Howto |
| --- | --- | --- | --- | --- | --- |
| | Title | `csharp/title.md` | Draft | | |
| 1 | Introduction | `csharp/chapters/introduction.md` | Draft | `README.md` | |
| 2 | Installation and project layout | `csharp/chapters/installation.md` | Draft | `README.md`, `CONTRIBUTING.md` | `docs/howto/stage-nuget-dependencies.md`, `docs/howto/integrate-into-host-project.md` |
| 3 | Architecture | `csharp/chapters/architecture.md` | Draft | `docs/design/next-generation-architecture.md`, `docs/design/scene-control-and-threading.md` | |
| 4 | The map: MapControl and the scene pipeline | `csharp/chapters/map-control.md` | Draft | `docs/design/streaming-map-pipeline.md`, `docs/design/command-loop-and-locks.md` | `docs/howto/load-mapgen-map.md` |
| 5 | Coordinates and conversion | `csharp/chapters/coordinates.md` | Draft | `docs/design/rendering.md` | |
| 6 | Navigation | `csharp/chapters/navigation.md` | Draft | `docs/design/movement-models.md` | |
| 7 | The CSWReference viewer | `csharp/chapters/reference-viewer.md` | Draft | `CHANGELOG.md` (5.0) | |
| 8 | Extending CSWUnity | `csharp/chapters/extending.md` | Draft | `docs/design/object-integration.md` | |
| 9 | Frequently asked questions and troubleshooting | `csharp/chapters/faq.md` | Draft | | `docs/howto/configure-runtime-initialization.md` |

| | Appendix | Source | Status | Existing manual section |
| --- | --- | --- | --- | --- |
| A | Settings | `csharp/appendices/settings.md` | Draft | Inspector tooltips |
| B | Viewer reference | `csharp/appendices/viewer-reference.md` | Draft | `CSWViewer.cs`, `DemoPlayerBuild.cs` |

## Examples

| Excerpt region | Chapter | Source file | Verification |
| --- | --- | --- | --- |
| `acquire` | Installation | `com.saab.csw/Runtime/CSW.Unity/Platform.cs` | Region checked by the manual build; compiled by Unity |
| `camera-factory` | The map, Extending | `com.saab.csw/Runtime/CSW.Unity/MapControl.cs` | Region checked by the manual build; compiled by Unity |
| `frame-loop` | The map | `com.saab.csw/Runtime/CSW.Unity/MapControl.cs` | Region checked by the manual build; compiled by Unity |
| `surface-query` | The map | `com.saab.csw/Runtime/CSW.Unity/MapControl.cs` | Region checked by the manual build; compiled by Unity |
| `position` | Coordinates | `com.saab.csw/Runtime/CSW.Unity/Conversion.cs` | Region checked by the manual build; compiled by Unity |
| `orientation` | Coordinates | `com.saab.csw/Runtime/CSW.Unity/Conversion.cs` | Region checked by the manual build; compiled by Unity |
| `present` | Coordinates | `com.saab.csw/Runtime/CSW.Unity/Camera.cs` | Region checked by the manual build; compiled by Unity |
| `figure-eight` | Coordinates | `projects/CSWUnity/Assets/Demo/DemoFlight.cs` | Region checked by the manual build; compiled by Unity |
| `attach` | Navigation | `com.saab.csw/Runtime/CSW.Unity/NavigationControl.cs` | Region checked by the manual build; compiled by Unity |
| `step` | Navigation | `com.saab.csw/Runtime/CSW.Unity/NavigationControl.cs` | Region checked by the manual build; compiled by Unity |
| `invert-mouse` | Navigation | `com.saab.csw/Runtime/CSW.Unity/NavigationControl.cs` | Region checked by the manual build; compiled by Unity |
| `input-source` | Navigation, Extending | `com.saab.csw/Runtime/CSW.Unity/IInputSource.cs` | Region checked by the manual build; compiled by Unity |
| `view-state` | Navigation | `com.saab.csw/Runtime/CSW.Unity/InputManagerSource.cs` | Region checked by the manual build; compiled by Unity |
| `viewer-keys` | Introduction, Reference viewer | `projects/CSWUnity/Assets/Demo/CSWViewer.cs` | Region checked by the manual build; compiled by Unity |
| `fly-to` | Navigation, Reference viewer | `projects/CSWUnity/Assets/Demo/CSWViewer.cs` | Region checked by the manual build; compiled by Unity |
| `invert-key` | Reference viewer | `projects/CSWUnity/Assets/Demo/CSWViewer.cs` | Region checked by the manual build; compiled by Unity |
| `pick` | Reference viewer | `projects/CSWUnity/Assets/Demo/CSWViewer.cs` | Region checked by the manual build; compiled by Unity |
| `poll-pick` | Reference viewer | `projects/CSWUnity/Assets/Demo/CSWViewer.cs` | Region checked by the manual build; compiled by Unity |
| `tour-args` | Reference viewer | `projects/CSWUnity/Assets/Demo/CSWViewer.cs` | Region checked by the manual build; compiled by Unity |

The sketches in the Extending chapter are labeled as such and are not part
of the project.
