# Extending CSWUnity

CSWUnity is built to be extended at defined points rather than modified. An
application can bring its own input device, choose and configure motion
models, install its own camera, realize scene graph node types in its own
way, add geometry builders, and control the map from its own logic or from
an AI agent. This chapter lists the extension points and shows a sketch of
each.

## Classes and mechanisms

| Extension point | Type | Installed through | Thread |
| --- | --- | --- | --- |
| Input device | `CSW.Unity.IInputSource` | `NavigationControl.InputSource` | Main |
| Motion models | `CSW.MotionModel` and its typed models | `Navigator.AddModel`, `SetActiveModel` | Main |
| Camera behavior | class derived from `CSW.Unity.Camera` | `MapControl.CameraFactory` | Main |
| Node realization | class derived from `CSW.Unity.Factory` or a built-in factory | `Factory.Register` | Main; capture under edit access |
| Geometry selection | class derived from `GeometryBuilderBase` | `MapControl.Builders` | Main |
| Scene notifications | `UnityScene` events | `MapControl.Scene` | Main |
| Native node processing | `CSW.SceneManager` delegates | The session (internal today) | SceneManager and loader threads |

Everything an application installs runs on the Unity main thread, except the
SceneManager delegates, which CSWUnity owns.

### Own input source

Implement `IInputSource` to drive navigation from another device layer: the
Input System package, a remote client, a replay or a test. Fill the raw
state with view-relative positions from the top-left corner; the generic
`CSW.Input` interprets it. The interface:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/IInputSource.cs" region="input-source"}
```

A source that replays recorded states in a test could look like this:

```csharp
// Sketch, not part of the project: replays recorded input states.
public sealed class ReplayInputSource : CSW.Unity.IInputSource
{
	private readonly CSW.InputState[] _states;
	private int _next;

	public ReplayInputSource(CSW.InputState[] states)
	{
		_states = states;
	}

	public void Read(UnityEngine.Camera view, ref CSW.InputState state)
	{
		state = _next < _states.Length ? _states[_next++] : default;
	}

	public void SetCursorHidden(bool hidden)
	{
	}
}
```

Assign it with `navigationControl.InputSource = new ReplayInputSource(states)`.
The control borrows the source and never disposes it. To reuse the Input
Manager mapping and add a device, derive from `InputManagerSource` and
override `Read`.

### Own motion model selection

`NavigationControl.Navigator` is the full `CSW.Navigator`. After it exists,
an application can register more models, configure them and choose the
active one; `NavigationControl.InitialModel` covers the common case of
choosing the first model by name.

```csharp
// Sketch, not part of the project: adds the top-down model and slows the UFO.
var navigator = navigationControl.Navigator;
if (navigator != null)
{
	using (var existing = navigator.FindModel(CSW.MotionModel.TOP_DOWN))
		if (existing == null)
			using (var topDown = CSW.MotionModel.Create(CSW.MotionModel.TOP_DOWN))
				navigator.AddModel(topDown);
	using (var model = navigator.FindModel(CSW.MotionModel.UFO))
		if (model is CSW.UfoModel ufo)
			ufo.MaxSpeed = 200;
}
```

Model names, parameters, constraints and key bindings are described in the
CSW.Navigation C# Programmer's Manual. The navigator is recreated when the
control is enabled again, so apply the configuration when `Navigator`
changes.

### Own camera

`CSW.Unity.Camera` has virtual pose, projection, LOD and presentation
members. Derive from it to override them and install the derived camera with
`MapControl.CameraFactory` before streaming starts:

```{.csharp include="com.saab.csw/Runtime/CSW.Unity/MapControl.cs" region="camera-factory"}
```

```csharp
// Sketch, not part of the project: a camera with a fixed field of view.
public sealed class FixedFieldOfViewCamera : CSW.Unity.Camera
{
	public FixedFieldOfViewCamera(UnityEngine.Camera camera, SceneCoordinateContext coordinates)
		: base(camera, coordinates)
	{
	}

	public override float FieldOfView => 30;

	// Writes the projection so that the rendered and the sampled frustum agree.
	public override bool OwnsProjection => true;
}

public sealed class FixedFieldOfViewSetup : MonoBehaviour
{
	private void Awake()
	{
		GetComponent<MapControl>().CameraFactory =
			(view, coordinates) => new FixedFieldOfViewCamera(view, coordinates);
	}
}
```

The factory must return a camera that presents through the `ViewCamera` it
receives; `MapControl` throws otherwise.

### Own node realization

`CSW.Unity.Factory` realizes the occurrences of a GizmoSDK node type. The
built-in factories are `NodeFactory` (`gzNode`, `gzGroup`),
`TransformFactory`, `RoiNodeFactory`, `GeometryFactory`, `LodFactory`,
`CrossboardFactory` and `DynamicLoaderFactory`. An application derives from
the built-in factory of a type and overrides the hooks:

| Hook | When | Rules |
| --- | --- | --- |
| `Capture(Node, State)` | New and updated occurrences, under edit access | Read the node only; do not touch Unity objects; do not keep the node or state |
| `Construct(GameObject, object)` | After the unlock, for a new occurrence | Add the application part to the pooled GameObject |
| `Update(GameObject, object)` | After the unlock, for an updated occurrence | Change the application part |
| `Destroy(GameObject, object)` | Before the GameObject returns to the pool | Undo everything `Construct` did |

```csharp
// Sketch, not part of the project: names the GameObject of each geometry after its node.
public sealed class NamedGeometryFactory : CSW.Unity.GeometryFactory
{
	protected override object Capture(Node node, State state)
	{
		return node.Name;
	}

	protected override void Construct(GameObject gameObject, object data)
	{
		gameObject.name = (string)data;
	}

	protected override void Update(GameObject gameObject, object data)
	{
		gameObject.name = (string)data;
	}
}

// Before the map loads, for example in Awake:
CSW.Unity.Factory.Unregister("gzGeometry");
CSW.Unity.Factory.Register("gzGeometry", new NamedGeometryFactory());
```

`Register` returns false with a warning when the type already has a
factory, so unregister the built-in one first. A factory registered for a
more specific GizmoSDK type, such as an application node type, takes
precedence over the factory of its base type. The registry is process-wide
and applies to occurrences captured afterwards.

### Own geometry selection

`GeometryBuilderBase` components decide which geometry they build and which
materials and layer they use. `AssetNodeBuilder` and `TerrainNodeBuilder` are
the concrete builders. Derive from one of them and override `CanBuild(Node,
TraversalState, IntersectMaskValue)` to select nodes in another way, and list
the builder in `MapControl.Builders`; the first builder that accepts a node
builds it.

### Engine-specific control and AI agents

Generic control of the map, the camera and the navigation belongs to the
CSW interfaces: `CSW.Navigator`, `CSW.SurfaceQuery`, `CSW.SceneManager`. A
script, a test or an AI agent that uses them works the same in every CSW
engine integration. Use the `CSW.Unity` types only for what is specific to
Unity: the GameObjects of the scene, the Unity camera and the Unity input.

```csharp
// Sketch, not part of the project: an agent command that flies to a geodetic position.
public bool FlyTo(double latitudeRadians, double longitudeRadians, double extentMetres)
{
	var navigator = navigationControl.Navigator;
	var coordinates = mapControl.Coordinates;
	if (navigator == null || coordinates == null || !coordinates.IsConfigured)
		return false;
	var target = coordinates.FromGeodetic(new LatPos(latitudeRadians, longitudeRadians, 0));
	using (var observer = navigator.Observer)
		navigator.FlyToTarget(target, extentMetres, observer.Heading, -35, 4);
	return true;
}
```

## Use and choice

- Prefer configuration over derivation: Inspector fields, `Settings`,
  `InitialModel` and key bindings cover most needs.
- Prefer the CSW interfaces over the Unity layer for anything that is not
  about Unity objects, so the code moves with the application to another
  engine.
- Derive a factory to attach application data to the GameObjects of a node
  type; use the `UnityScene` events only to observe the scene.
- Keep `Capture` fast; it runs while the native scene is locked.

Common mistakes:

- Creating Unity objects in `Capture`.
- Forgetting to undo `Construct` in `Destroy`; pooled GameObjects are reused
  for other nodes.
- Installing `CameraFactory` after streaming has started; it applies only to
  the next session.

## Hints

::: {.manual-note}
**Note:** The SceneManager delegates are not exposed by `MapControl` today;
CSWUnity sets `PrepareReference` itself. Use factories and builders for
application processing on the Unity side.
:::

::: {.manual-warning}
**Warning:** The factory registry is static. Register factories once per
process, and unregister your own factories when a test or a domain reload
should start with the built-in ones.
:::

::: {.manual-reflection}
**Design reflection:** Factories follow `cswFactory` of the Unreal
integration, so the same node types are realized through the same hooks in
both engines; only the engine objects differ.
:::

## References

- [`Factory.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/Factories/Factory.cs),
  [`GeometryBuilder.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/Builders/GeometryBuilder.cs),
  [`Camera.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/Camera.cs),
  [`IInputSource.cs`](../../../../../com.saab.csw/Runtime/CSW.Unity/IInputSource.cs)
- [Object integration](../../../../design/object-integration.md),
  [Next generation architecture](../../../../design/next-generation-architecture.md)
- CSW.Navigation C# Programmer's Manual and CSW.SceneManager C# Programmer's
  Manual in the CSW repository.
