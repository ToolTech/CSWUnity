//*****************************************************************************
//
// Copyright (C) SAAB AB
//
// Information Class:	COMPANY UNCLASSIFIED
// Defence Secrecy:		NOT CLASSIFIED
// Export Control:		NOT EXPORT CONTROLLED
//
// File			: CSWViewer.cs
// Description	: Viewer of the CSW reference scene that drives the map through the CSW interfaces
// Product		: Gizmo3D 2.12.326
//
// Revision History...
//
// Who	Date	Description
//
// AMO	261210	Created the viewer of the CSW reference scene with motion model selection, surface picking, fly to, HUD and tour.	(2.12.327)
// AMO	261211	Added the inverted mouse setting (I) that is saved in the player preferences.	(2.12.327)
//
//*****************************************************************************

using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using GizmoSDK.GizmoBase;
using UnityEngine;

namespace CSW.Unity.Demo
{
	/// <summary>Viewer of the CSW reference scene that drives the streamed map through the CSW interfaces.</summary>
	/// <remarks>
	/// The viewer uses the CSW.Navigator of the CSW.Unity.NavigationControl for everything it does: the number keys
	/// select its motion models, a click picks the surface through its CSW.SurfaceQuery and the ray of its CSW.Observer,
	/// T flies to the picked point and O flies to an overview of the map origin. G toggles the figure-eight demo flight,
	/// I toggles the inverted mouse of the navigation control and saves it in the player preferences,
	/// H toggles the HUD and Esc quits a player. The HUD shows the map state, the navigator diagnostics and the observer
	/// pose. The -csw-tour command-line argument walks through these functions once; -csw-tour-capture followed by a
	/// folder also saves a screenshot per step there and quits at the end. Use on the Unity main thread.
	/// </remarks>
	[DefaultExecutionOrder(-2050)]
	[RequireComponent(typeof(MapControl))]
	public sealed class CSWViewer : MonoBehaviour
	{
		// The HUD text is rebuilt at this interval to keep OnGUI free of native calls.
		private const float HudInterval = 0.25f;
		// Picks farther away than this miss.
		private const double PickDistance = 200000;
		private const string InvertMouseKey = "CSWViewer.InvertMouse";

		[Tooltip("Shows the HUD with the map state, navigator diagnostics and observer pose (H).")]
		public bool ShowHud = true;
		[Tooltip("Distance in metres the pick ray origin is moved back along the ray when the ray from the camera misses.")]
		public double PickLift = 10000;
		[Tooltip("Diameter in metres that fills the view when flying to the overview of the map origin (O).")]
		public double OverviewExtent = 6000;
		[Tooltip("Diameter in metres that fills the view when flying to the picked point (T).")]
		public double TargetExtent = 600;
		[Tooltip("View angle above the horizon in degrees at the end of a fly to.")]
		public double FlyToPitch = -35;
		[Tooltip("Duration of a fly to in seconds; a negative value uses the duration of the CSW.FlyToModel.")]
		public double FlyToDuration = 4;

		private MapControl _map;
		private NavigationControl _navigation;
		private SurfaceQuery _pickQuery;
		private uint _pickId;
		private uint _liftedPickId;
		private SurfaceHit _picked;
		private SurfaceStatus _pickStatus = SurfaceStatus.Invalid;
		private bool _hasPick;
		private float _nextHud;
		private string _hud = "";
		private GUIStyle _hudStyle;
		private readonly StringBuilder _text = new StringBuilder(512);

		private void Awake()
		{
			_map = GetComponent<MapControl>();
			_navigation = GetComponent<NavigationControl>();
			if (_navigation && PlayerPrefs.HasKey(InvertMouseKey))
				_navigation.InvertMouse = PlayerPrefs.GetInt(InvertMouseKey) != 0;
		}

		// [tour-args]
		private void Start()
		{
			var args = Environment.GetCommandLineArgs();
			var capture = Array.LastIndexOf(args, "-csw-tour-capture");
			if (capture >= 0 && capture + 1 >= args.Length)
				throw new ArgumentException("-csw-tour-capture requires a folder.");
			if (capture >= 0 || Array.IndexOf(args, "-csw-tour") >= 0)
				StartCoroutine(Tour(capture >= 0 ? args[capture + 1] : null));
		}
		// [/tour-args]

		// Walks through the viewer functions; with a capture folder it saves a screenshot per step and quits at the end.
		private IEnumerator Tour(string folder)
		{
			if (folder != null)
				Directory.CreateDirectory(folder);
			while (Navigator == null || _map.Scene == null || !_map.Scene.HasCommittedFrame)
				yield return null;
			yield return new WaitForSecondsRealtime(8);
			yield return TourStep(folder, "01-start");

			FlyToOverview();
			yield return WaitForFlyTo();
			yield return TourStep(folder, "02-overview");

			for (uint index = 0; Navigator != null && index < Navigator.ModelCount; index++)
			{
				Navigator.SetActiveModel(index);
				yield return new WaitForSecondsRealtime(1);
				yield return TourStep(folder, "03-model-" + (index + 1));
			}

			var view = _map.ViewCamera;
			_hasPick = false;
			// Sweeps from the near bottom of the view towards the horizon and keeps the farthest hit.
			var bestHit = default(SurfaceHit);
			foreach (var height in new[] { 0.9f, 0.8f, 0.7f, 0.6f, 0.5f })
			{
				_hasPick = false;
				Pick(new Vector2(view.pixelWidth * 0.5f, view.pixelHeight * height));
				for (var wait = 0f; _pickQuery != null && wait < 5; wait += UnityEngine.Time.unscaledDeltaTime)
					yield return null;
				UnityEngine.Debug.Log(string.Format(CultureInfo.InvariantCulture, "CSWViewer tour: pick at {0:0.0} of the view height: {1} {2:0} m.",
					height, _pickStatus, _hasPick ? _picked.Distance : 0));
				if (_hasPick)
					bestHit = _picked;
			}
			_hasPick = bestHit.Status == SurfaceStatus.Hit;
			_picked = bestHit;
			yield return TourStep(folder, "04-pick");

			FlyToPick();
			yield return WaitForFlyTo();
			yield return TourStep(folder, "05-fly-to-pick");

			ToggleDemoFlight();
			yield return new WaitForSecondsRealtime(15);
			yield return TourStep(folder, "06-demo-flight");

			ToggleDemoFlight();
			while (Navigator == null)
				yield return null;
			yield return new WaitForSecondsRealtime(2);
			yield return TourStep(folder, "07-navigation");

			// Round trip of the inverted mouse setting through CSW.Input; the saved preference is not touched.
			var invert = _navigation.InvertMouse;
			_navigation.InvertMouse = !invert;
			yield return null;
			yield return null;
			using (var input = Navigator.Input)
				UnityEngine.Debug.Log("CSWViewer tour: invert mouse " + _navigation.InvertMouse + " -> CSW.Input.InvertMouse " + input.InvertMouse + ".");
			yield return TourStep(folder, "08-invert-mouse");
			_navigation.InvertMouse = invert;

			UnityEngine.Debug.Log("CSWViewer tour: completed.");
			if (folder != null)
				Application.Quit();
		}

		private IEnumerator WaitForFlyTo()
		{
			yield return null;
			for (var wait = 0f; Navigator != null && Navigator.IsFlying && wait < 30; wait += UnityEngine.Time.unscaledDeltaTime)
				yield return null;
			yield return new WaitForSecondsRealtime(3);
		}

		private IEnumerator TourStep(string folder, string name)
		{
			_hud = BuildHud(Navigator);
			_nextHud = UnityEngine.Time.unscaledTime + HudInterval;
			UnityEngine.Debug.Log("CSWViewer tour " + name + ":\n" + _hud);
			if (folder == null)
				yield break;
			ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
			yield return null;
			yield return null;
		}

		private void OnEnable()
		{
			if (_navigation)
				_navigation.NavigationEvents += OnNavigationEvents;
		}

		private void OnDisable()
		{
			if (_navigation)
				_navigation.NavigationEvents -= OnNavigationEvents;
			CancelPick();
		}

		private void Update()
		{
			if (UnityEngine.Input.GetKeyDown(KeyCode.Escape) && !Application.isEditor && !GetComponent<DemoFlight>())
				Application.Quit();
			if (UnityEngine.Input.GetKeyDown(KeyCode.H))
				ShowHud = !ShowHud;
			if (UnityEngine.Input.GetKeyDown(KeyCode.G))
				ToggleDemoFlight();
			// [invert-key]
			if (UnityEngine.Input.GetKeyDown(KeyCode.I) && _navigation)
			{
				_navigation.InvertMouse = !_navigation.InvertMouse;
				PlayerPrefs.SetInt(InvertMouseKey, _navigation.InvertMouse ? 1 : 0);
				PlayerPrefs.Save();
			}
			// [/invert-key]

			// [viewer-keys]
			var navigator = Navigator;
			if (navigator != null)
			{
				for (uint index = 0; index < 9 && index < navigator.ModelCount; index++)
				{
					if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha1 + (int)index))
						navigator.SetActiveModel(index);
				}
				if (UnityEngine.Input.GetKeyDown(KeyCode.O))
					FlyToOverview();
				if (UnityEngine.Input.GetKeyDown(KeyCode.T))
					FlyToPick();
			}
			// [/viewer-keys]
			PollPick();

			if (ShowHud && UnityEngine.Time.unscaledTime >= _nextHud)
			{
				_nextHud = UnityEngine.Time.unscaledTime + HudInterval;
				_hud = BuildHud(navigator);
			}
		}

		// [fly-to]
		/// <summary>The navigator of the navigation control; null while the demo flight runs or no map is attached.</summary>
		public Navigator Navigator => _navigation && _navigation.enabled && _navigation.IsAttached ? _navigation.Navigator : null;

		/// <summary>Flies to a view of the map origin that frames OverviewExtent.</summary>
		public void FlyToOverview()
		{
			var navigator = Navigator;
			var coordinates = _map.Coordinates;
			if (navigator == null || coordinates == null || !coordinates.IsConfigured)
				return;
			using (var observer = navigator.Observer)
				navigator.FlyToTarget(coordinates.Origin, OverviewExtent, observer.Heading, FlyToPitch, FlyToDuration);
		}

		/// <summary>Flies to a view of the last picked surface point that frames TargetExtent.</summary>
		public void FlyToPick()
		{
			var navigator = Navigator;
			if (navigator == null || !_hasPick)
				return;
			using (var observer = navigator.Observer)
			using (var frame = observer.Frame)
				navigator.FlyToTarget(frame.FromMetric(_picked.Position), TargetExtent, observer.Heading, FlyToPitch, FlyToDuration);
		}
		// [/fly-to]

		// [pick]
		private void OnNavigationEvents(NavigatorEvents events, Vector2 position)
		{
			if ((events & NavigatorEvents.Select) != 0)
				Pick(position);
		}

		// Submits a ray through the view position in pixels from the top-left corner.
		private void Pick(Vector2 position)
		{
			var navigator = Navigator;
			var view = _map.ViewCamera;
			if (navigator == null || !view)
				return;
			CancelPick();
			using (var observer = navigator.Observer)
			using (var frame = observer.Frame)
			{
				if (!observer.ScreenPointToRay(position.x, position.y, view.pixelWidth, view.pixelHeight, out var origin, out var direction))
					return;
				// The surface query works in the metric space; a geodetic observer turns in its local east-north-up frame.
				if (frame.IsGeodetic)
				{
					observer.GetENU(out var east, out var north, out var up);
					direction = east * direction.x + north * direction.y + up * direction.z;
				}
				_pickQuery = navigator.SurfaceQuery;
				if (_pickQuery == null)
				{
					_pickStatus = SurfaceStatus.Unavailable;
					return;
				}
				_pickStatus = SurfaceStatus.Pending;
				var metric = frame.ToMetric(origin);
				_pickId = _pickQuery.SubmitRay(metric, direction, PickDistance);
				// The native intersector misses near the ground where fine levels of detail are not resident;
				// the same ray from a lifted origin selects resident levels and serves as the fallback.
				_liftedPickId = _pickQuery.SubmitRay(metric - direction * PickLift, direction, PickDistance + PickLift);
			}
		}
		// [/pick]

		// [poll-pick]
		private void PollPick()
		{
			if (_pickQuery == null)
				return;
			var hit = _pickQuery.Poll(_pickId, false);
			var lifted = _pickQuery.Poll(_liftedPickId, false);
			if (hit.Status == SurfaceStatus.Pending || (hit.Status == SurfaceStatus.Miss && lifted.Status == SurfaceStatus.Pending))
				return;
			// A lifted hit before the camera lies behind it.
			if (hit.Status == SurfaceStatus.Miss && lifted.Status == SurfaceStatus.Hit && lifted.Distance >= PickLift)
			{
				hit = lifted;
				hit.Distance -= PickLift;
			}
			_pickStatus = hit.Status;
			if (hit.Status == SurfaceStatus.Hit)
			{
				_picked = hit;
				_hasPick = true;
			}
			CancelPick();
		}

		private void CancelPick()
		{
			if (_pickQuery == null)
				return;
			_pickQuery.Cancel(_pickId);
			_pickQuery.Cancel(_liftedPickId);
			_pickQuery.Dispose();
			_pickQuery = null;
		}
		// [/poll-pick]

		private void ToggleDemoFlight()
		{
			if (TryGetComponent<DemoFlight>(out var flight))
			{
				Destroy(flight);
				if (_navigation)
					_navigation.enabled = true;
			}
			else
			{
				CancelPick();
				_hasPick = false;
				_pickStatus = SurfaceStatus.Invalid;
				gameObject.AddComponent<DemoFlight>();
			}
		}

		private string BuildHud(Navigator navigator)
		{
			var text = _text.Clear();
			text.Append("<b>CSWUnity viewer</b>  CSW.Navigation through CSW.Unity\n");
			text.Append("Map: ").Append(_map.State);
			if (!string.IsNullOrEmpty(_map.LoadedMapUrl))
				text.Append("  ").Append(_map.LoadedMapUrl);
			text.Append("\nFrames: ").Append(_map.CompletedFrames.ToString(CultureInfo.InvariantCulture));
			var coordinates = _map.Coordinates;
			if (coordinates != null && coordinates.IsConfigured)
				text.Append("  Coordinates: ").Append(coordinates.Definition);
			if (!string.IsNullOrEmpty(_map.Error))
				text.Append("\n<color=#ff8080>Error: ").Append(_map.Error).Append("</color>");

			if (GetComponent<DemoFlight>())
				text.Append("\n\nDemo flight (G returns to navigation)");
			else if (navigator == null)
				text.Append("\n\nNavigator waiting for the map");
			else
			{
				var diagnostics = navigator.Diagnostics;
				text.Append("\n\nModel: <b>").Append(diagnostics.ModelName).Append("</b>  ").Append(diagnostics.State);
				if (navigator.IsFlying)
					text.Append("  (flying to)");
				text.AppendFormat(CultureInfo.InvariantCulture, "\nSpeed {0:0.0} m/s", diagnostics.Speed);
				// Only ground following models report the ground and the clearance.
				if (diagnostics.GroundAvailable)
					text.AppendFormat(CultureInfo.InvariantCulture, "  Clearance {0:0} m", diagnostics.Clearance);
				if (!string.IsNullOrEmpty(diagnostics.ActiveConstraints))
					text.Append("\nConstraints: ").Append(diagnostics.ActiveConstraints);
				if (diagnostics.FallbackInUse)
					text.Append("\n<color=#ffd080>Surface: fallback</color>");
				using (var observer = navigator.Observer)
				{
					observer.GetHPR(out var heading, out var pitch, out _);
					text.AppendFormat(CultureInfo.InvariantCulture, "\nHeading {0:0}°  Pitch {1:0}°  Altitude {2:0} m  FOV {3:0}°",
						heading, pitch, observer.Altitude, observer.FieldOfView);
				}
				text.Append("\nMouse: ").Append(_navigation.InvertMouse ? "inverted" : "normal");
				if (_hasPick)
					text.AppendFormat(CultureInfo.InvariantCulture, "\nPicked at {0:0} m (T flies there)", _picked.Distance);
				else if (_pickStatus != SurfaceStatus.Invalid)
					text.Append("\nPick: ").Append(_pickStatus);
				text.Append("\n\n");
				for (uint index = 0; index < navigator.ModelCount && index < 9; index++)
				{
					using (var model = navigator.GetModel(index))
						text.Append(index + 1).Append(' ').Append(model?.Name).Append("  ");
				}
			}
			text.Append("\nClick pick  O overview  Home reset  F2 next model  G demo  I invert mouse  H HUD  F1 diagnostics");
			return text.ToString();
		}

		private void OnGUI()
		{
			if (!ShowHud || string.IsNullOrEmpty(_hud))
				return;
			_hudStyle ??= new GUIStyle(GUI.skin.box)
			{
				alignment = TextAnchor.UpperLeft,
				richText = true,
				fontSize = 13,
				padding = new RectOffset(10, 10, 8, 8)
			};
			var content = new GUIContent(_hud);
			var size = _hudStyle.CalcSize(content);
			GUI.Box(new Rect(10, Screen.height - size.y - 10, size.x, size.y), content, _hudStyle);
		}
	}
}
