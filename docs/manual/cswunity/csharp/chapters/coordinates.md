# Coordinates and conversion

A CSW map has its own coordinate system: a flat projected system or an
Earth-centred one, with positions of many kilometres that need double
precision. Unity renders in single precision with a left-handed axis
convention. This chapter describes how CSWUnity keeps the camera pose in the
coordinates of the map, how it presents the scene close to the Unity origin,
and how `CSW.Unity.Conversion` maps values between GizmoSDK and Unity.

## Classes and mechanisms

### Three kinds of coordinates

| Coordinates | Type | Where they are used |
| --- | --- | --- |
| Global map position | `Vec3D`, double, metres | `Camera.GlobalPosition`, `SceneCoordinateContext.Origin`, `CameraFrame.GlobalPosition`, navigation |
| Local 3D Frame | `Vec3D` or `Vec3`, GizmoSDK axes | Native nodes and transforms, offsets from a reference position |
| Unity scene | `Vector3`, `Quaternion`, Unity axes | GameObjects, the Unity camera, shaders |

The global map position is a position in the coordinate system of the map,
for example a projected system with a local origin or geocentric (ECEF)
coordinates. `SceneCoordinateContext` converts it to and from geodetic
positions. A Local 3D Frame position is an offset from a reference position
in the axes of GizmoSDK. A Unity position is that offset with the Viewer
Coordinate Mapping of Unity applied.

### Gizmo and Unity axes

GizmoSDK uses right-handed axes and a camera that looks along -Z; Unity uses
left-handed axes and a camera that looks along +Z. Both use Y as the up axis of
a camera. The mapping between them, the Viewer Coordinate Mapping of Unity, is
the negation of Z, the matrix `M = diag(1, 1, -1)`. It is its own inverse:

```mermaid
flowchart LR
	gizmo["GizmoSDK<br/>right-handed, camera looks along -Z"] -- "negate Z" --> unity["Unity<br/>left-handed, camera looks along +Z"]
	unity -- "negate Z" --> gizmo
```

Figure: The Viewer Coordinate Mapping between GizmoSDK and Unity.

- A position or direction keeps X and Y and negates Z.
- A rotation `R` maps as `M R M`. Its determinant stays +1, so a rotation
  stays a rotation; as a quaternion, w and z are kept and x and y negated.
- A GizmoSDK camera and its Unity camera therefore look in the same
  direction.

The scene root *CSW Scene* has the scale `Conversion.UnityRootScale`,
(1, 1, -1). The transforms of the native nodes are copied unchanged under it,
and the root applies the mapping once for the whole scene.

### Conversion

`CSW.Unity.Conversion` is a static class. None of its methods allocates
managed memory.

| Method pair | Converts |
| --- | --- |
| `ToUnityPosition`, `ToGizmoPosition` | A Local 3D Frame position (`Vec3D`) and a Unity position; narrowed to float last |
| `ToUnityDirection`, `ToGizmoDirection` | A direction |
| `ToUnityNormal`, `ToGizmoNormal` | A unit normal |
| `ToUnityScale`, `ToGizmoScale` | An axis-aligned scale; unchanged components |
| `ToUnityRotation(Vec3 hpr)`, `ToGizmoRotation` | Heading, pitch and roll in degrees and a Unity rotation |
| `ToUnityRotation(QuaternionD)`, `ToGizmoOrientation` | A GizmoSDK orientation quaternion and a Unity rotation |
| `ToUnityMatrix`, `ToGizmoMatrix` | A matrix `A` as `M A M` |
| `CopyVec3D`, `CopyVec3`, `CopyVector3`, `CopyMatrix4`, `CopyMatrix4x4` | Components only, without any axis change |

Positions convert by negating Z:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/Conversion.cs" region="position"}
```

Orientations convert by negating the x and y components:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/Conversion.cs" region="orientation"}
```

Translation to and from the frame origin is not part of `Conversion`; it
belongs to the camera and the scene, described next.

### SceneCoordinateContext

`CSW.Unity.StreamingMap.SceneCoordinateContext` holds the parsed coordinate
system of the loaded map. `MapControl.Coordinates` returns it; it is
configured when the map reports its coordinate system and raises
`CoordinateContextChanged` in the session.

| Member | Meaning |
| --- | --- |
| `Definition`, `Type`, `IsConfigured` | The coordinate system definition of the map, its `CoordinateType` and whether it is resolved |
| `Origin` | The origin of the map as a global map position |
| `FromGeodetic(LatPos, Datum)` | The global map position of a geodetic position; WGS84 by default |
| `ToGeodetic(Vec3D, Datum)`, `ToGeocentric(Vec3D, Datum)` | The geodetic or geocentric position of a global map position |
| `Orientation(Vec3D)` | The local east, north and up axes at a position, as columns 0, 1 and 2 of a `Matrix3` |

East, north and up are needed whenever an application places something on
the map: the direction of up changes over a geocentric map.

### The double-precision camera

`CSW.Unity.Camera` keeps the camera pose as a global map position in double
precision and a Unity rotation. `SetPose(Vec3D, Quaternion)` sets it and
throws for non-finite values; `SetGeodeticPose(LatPos, Quaternion)` converts
a geodetic position first; `Move` and `Rotate` change it in camera-local
metres and degrees. When a map is loaded and the camera has no pose, the
camera is placed `MapControl.InitialAltitude` metres above the map origin,
looking north 45 degrees down.

Each tick the camera is sampled into a `CameraFrame` and submitted to the
SceneManager, which positions the native scene relative to that camera. When
a refresh is committed, `Camera.Commit` takes its position as the reference
position of the Unity scene: the Unity camera is at the Unity origin, and the
scene is near it. Between commits the camera presents its live pose as the
double-precision offset from the reference, narrowed to float last:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/Camera.cs" region="present"}
```

This is a floating origin that moves with every committed refresh. Unity
never holds a large coordinate, so precision does not degrade far from the
map origin. `Commit` also sets the shader globals `_WorldOffset`, the camera
position modulo a 5000 m tiling for stable texture patterns, and
`_LocalToEUN`, the local east, up and north basis of the camera.

## Use and choice

- Keep positions that must survive a frame as global map positions
  (`Vec3D`). Unity positions of the map are valid only until the next commit.
- Use `SceneCoordinateContext.FromGeodetic` and `ToGeodetic` for latitude,
  longitude and height, and `Orientation` for the local axes. Do not assume
  that Unity's Y axis is up on the map.
- Use `Conversion` for values in GizmoSDK axes, such as native transforms,
  `CSW.Observer` orientations and surface hit normals. Use the `Copy` methods
  only for values that are already in the right axes.
- Set the camera through `Camera.SetPose` or a navigator, not through the
  transform of the Unity camera; the next presentation overwrites the
  transform.

Common mistakes:

- Converting a global map position with `ToUnityPosition` without
  subtracting the reference position; the result is far from the origin and
  loses precision.
- Using a cached `Orientation` far from where it was computed on a
  geocentric map.

## Examples

`DemoFlight` flies a figure eight over the map origin. It computes the route
in global map positions with the east, north and up axes of the origin and
sets the camera with a Unity rotation built from the same axes:

```{.csharp include="projects/CSWUnity/Assets/Demo/DemoFlight.cs" region="figure-eight"}
```

::: {.manual-howto}
*How to:* place the camera at a geodetic position.

1. Wait until `MapControl.Coordinates.IsConfigured` is true.
2. Build a `LatPos` with latitude and longitude in radians and the height in
   metres, and convert it with `Coordinates.FromGeodetic`.
3. Build the Unity rotation from the `Orientation` axes at that position,
   converted with `Conversion.ToUnityDirection`.
4. Call `MapControl.Camera.SetPose`.
:::

## Hints

::: {.manual-note}
**Note:** While `NavigationControl` is attached, the navigator owns the
camera pose. It adopts a pose set from outside, so `SetPose` still works, but
the navigation model moves the camera again from the new pose.
:::

::: {.manual-warning}
**Warning:** `SceneCoordinateContext` is used on the Unity main thread and is
replaced when the map changes. Do not keep it across `OpenMap`.
:::

::: {.manual-reflection}
**Design reflection:** The scene root applies the axis mapping once, so the
native transforms are copied without conversion, and only values that cross
the boundary one by one, such as the camera pose and surface hits, are
converted with `Conversion`.
:::

## References

- [`Conversion.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/Conversion.cs),
  [`Camera.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/Camera.cs),
  [`SceneCoordinateContext.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity.StreamingMap/Coordinates/SceneCoordinateContext.cs)
- [Rendering](../../../../design/rendering.md)
- gzCoordinate C# Programmer's Manual in the GizmoSDK repository: coordinate
  systems, geodetic positions and local frames.
