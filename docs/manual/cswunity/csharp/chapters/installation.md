# Installation and project layout

CSWUnity is delivered as source: the Unity package `com.saab.csw` and the
Unity project `projects/CSWUnity` in one repository. The CSW and GizmoSDK
assemblies and native libraries are not checked in. They come from NuGet
packages that a setup script restores, verifies and stages into a generated
Unity package. This chapter describes the packages, the setup, the pinned
versions and the layout of the Unity project.

## Classes and mechanisms

### Packages

A Unity project that uses CSWUnity references two local Unity Package Manager
packages:

| Unity package | Location | Content |
| --- | --- | --- |
| `com.saab.csw` | `com.saab.csw/` (source, checked in) | The CSWUnity runtime (`CSW.Unity`, `CSW.Unity.StreamingMap`, `CSW.Utility`), the interop assembly, shaders, terrain and foliage assets, and the tests |
| `com.saab.csw.dependencies` | `artifacts/unity-packages/com.saab.csw.dependencies` (generated) | The managed CSW and GizmoSDK assemblies and their native libraries, with Unity `.meta` files and a platform report |

The example project references both by relative file paths in
`projects/CSWUnity/Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.saab.csw": "file:../../../com.saab.csw",
    "com.saab.csw.dependencies": "file:../../../artifacts/unity-packages/com.saab.csw.dependencies"
  }
}
```

The project uses Unity 6000.3; the package declares Unity 6000.0 as its
minimum version.

### Setup and the NuGet stager

`setup.bat` (Windows) and `setup.sh` (Git Bash on Windows) in the repository
root run the stager `tools/CSWUnity.NuGetStager`, a .NET 8 console program,
twice: `stage` restores and stages the dependencies, and `verify` checks every
staged file against its recorded SHA-256 hash.

```text
setup.bat
setup.bat --local
setup.bat --local D:\my_nugets
```

The stager has three commands and two options:

| Command or option | Effect |
| --- | --- |
| `stage` | Restores the locked dependency graph for `win-x64`, checks the version cohorts, verifies the required managed assemblies and native libraries and their machine type, generates `.meta` files and publishes the Unity package |
| `verify` | Verifies every owned file of the generated package and its hash |
| `clean` | Removes only the files that the ownership manifest of the generated package records |
| `--config <staging.json>` | Uses another staging configuration, for example for a private debug cohort |
| `--local [folder]` | Stages from a local NuGet drop instead of the feeds: the folder, otherwise `%CSW_LOCAL_NUGETS%`, otherwise `C:\dev_nugets` |

The package sources are in the repository `nuget.config`. Package source
mapping takes `CSW.*`, `csw*`, `Gizmo*`, `gz*` and `Coordinate` only from the
Saab feeds and everything else from nuget.org. The repository holds no
credentials; they belong in the user's NuGet configuration under the same
source keys.

### Pinned versions and cohorts

The dependency project `build/nuget-staging/GizmoDependencies.csproj` pins the
direct references exactly, and `packages.lock.json` records the resolved graph
with content hashes:

| Package | Version | Role |
| --- | --- | --- |
| `CSW.Navigation` | 1.1.2.1 | The navigator, observer, input and surface queries |
| `CSW.SceneManager` | 1.1.2.1 | The map streaming and the scene commands |
| `GizmoDistribution` | 2.12.354.1 | Used by CSWUnity; pinned to the GizmoSDK version of CSW |

CSW drives the versions. The GizmoSDK packages (`GizmoBase`, `Gizmo3D`,
`Coordinate` and their native `gz*` packages) are selected transitively by
the CSW packages. `build/nuget-staging/staging.json` declares two version
cohorts, `CSW` (`CSW.*`, `csw*`, the driver) and `GizmoSDK` (`Gizmo*`, `gz*`,
`Coordinate`), and the stager fails when a cohort resolves to more than one
version. A local stage selects the highest CSW version in the drop, takes the
GizmoSDK version that those CSW packages declare, and requires
`GizmoDistribution` at that version; it writes its own project, lock file and
private package cache below `artifacts/nuget-local` and never modifies the
committed lock file.

The staged package must contain the managed assemblies `Coordinate`,
`Gizmo3D`, `GizmoBase`, `GizmoDistribution`, `Navigation` and `SceneManager`,
and the native libraries of the platform profile, among them
`cswNavigation64`, `cswNavigationBridge`, `cswSceneManager64`,
`cswSceneManagerBridge` and the GizmoSDK `gz*` libraries. The current profile
`phase-1-windows-x64` enables only Windows x64; Android, Linux, macOS and iOS
are listed but disabled.

### The Unity project

| Path | Content |
| --- | --- |
| `projects/CSWUnity/Assets/Scenes/CSWReference.unity` | The reference viewer scene |
| `projects/CSWUnity/Assets/Scenes/ExampleScene.unity` | The basic example scene |
| `projects/CSWUnity/Assets/Demo/CSWViewer.cs` | The reference viewer component |
| `projects/CSWUnity/Assets/Demo/DemoFlight.cs` | The figure-eight demo flight |
| `projects/CSWUnity/Assets/Demo/Editor/DemoPlayerBuild.cs` | The menu *CSWUnity > Build Viewer Player* |
| `projects/CSWUnity/Packages/manifest.json` | The package references |

### Assemblies

The runtime assembly definition `CSW.Unity` is not auto-referenced. Scripts in
the predefined `Assembly-CSharp` therefore do not see it; put application
scripts in an assembly definition that references `CSW.Unity`, as
`CSW.Unity.Demo` does. The managed CSW and GizmoSDK assemblies of the
dependency package are precompiled assemblies and are referenced
automatically.

```mermaid
flowchart LR
	app["Application assembly<br/>(asmdef)"] --> unity["CSW.Unity"]
	demo["CSW.Unity.Demo"] --> unity
	editor["CSW.Unity.Demo.Editor"] --> demo
	unity --> interop["CSW.Unity.StreamingMap.Interop"]
	unity --> deps["com.saab.csw.dependencies<br/>Navigation, SceneManager, Gizmo3D,<br/>GizmoBase, Coordinate, GizmoDistribution"]
	interop --> deps
	deps --> native["Native libraries<br/>cswNavigation64, cswSceneManager64, gz*"]
```

Figure: Assembly dependencies of a CSWUnity application. Dependencies point
from the application down to the native libraries.

## Use and choice

Run `setup.bat` without arguments to stage the committed, locked baseline from
the Saab feeds. Use `setup.bat --local` when you build CSW and GizmoSDK
yourself and publish them to a local drop; run `setup.bat` without arguments
again to return to the baseline. Close the Unity Editor before staging: the
stager replaces the generated package as a whole and refuses to touch an
output folder with files it does not own.

To use CSWUnity in another Unity project, reference the two packages from that
project's `manifest.json` with paths to the CSWUnity repository, and add an
assembly definition for the application scripts that references `CSW.Unity`.

Common mistakes:

- Copying individual DLLs into `Assets/Plugins`. The dependency package is the
  only installation path; a partial copy mixes builds of a cohort.
- Mixing a managed CSW assembly with a native library or bridge of another
  build. The stager's cohort check exists to prevent it.
- Expecting Linux, macOS or Android to work: the current profile stages only
  Windows x64 binaries.

## Examples

The platform starts with the first session reference. `MapControl` acquires
one when streaming starts; the first reference initializes `CSW.Platform`
(which also initializes CSW.Navigation for surface queries) and the
Coordinate platform:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/Platform.cs" region="acquire"}
```

## Hints

::: {.manual-howto}
*How to:* install CSWUnity in a clean checkout.

1. Install a .NET 8 SDK and the .NET Framework 4.8 targeting pack.
2. Store the feed credentials in your user NuGet configuration, or have a
   local drop of the CSW and GizmoSDK packages.
3. Run `setup.bat` (or `setup.bat --local`) in the repository root and wait
   for *Setup completed successfully*.
4. Open `projects/CSWUnity` in Unity 6000.3 and open the scene
   `Assets/Scenes/CSWReference.unity`.
5. Set the map URL of the `MapControl`, or `SceneManager/MapUrl` in
   `config.xml`, and press Play.
:::

::: {.manual-warning}
**Warning:** `setup.sh` runs only in Git Bash, MSYS or Cygwin on Windows,
because the profile stages only Windows x64 binaries. It fails on Linux and
macOS by design.
:::

::: {.manual-note}
**Note:** The staged versions are visible in the platform report of the stage
command, for example *Windows x64 - n managed, m native (CSW 1.1.2.1,
GizmoSDK 2.12.354.1)*. Compare it with the versions you expect before you
investigate a runtime problem.
:::

## References

- [Stage NuGet dependencies for Unity](../../../../howto/stage-nuget-dependencies.md)
- [Integrate into a host project](../../../../howto/integrate-into-host-project.md)
- [`setup.bat`](../../../../../setup.bat), [`setup.sh`](../../../../../setup.sh),
  [`nuget.config`](../../../../../nuget.config)
- [`staging.json`](../../../../../build/nuget-staging/staging.json),
  [`GizmoDependencies.csproj`](../../../../../build/nuget-staging/GizmoDependencies.csproj)
