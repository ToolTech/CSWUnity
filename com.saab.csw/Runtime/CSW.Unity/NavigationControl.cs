//*****************************************************************************
//
// Copyright (C) SAAB AB
//
// Information Class:	COMPANY UNCLASSIFIED
// Defence Secrecy:		NOT CLASSIFIED
// Export Control:		NOT EXPORT CONTROLLED
//
// File			: NavigationControl.cs
// Description	: Unity component that moves the camera of a CSW.Unity.MapControl through CSW.Navigation
// Product		: Gizmo3D 2.12.326
//
// Revision History...
//
// Who	Date	Description
//
// AMO	261104	Created as CSW.Unity.FlightInput from the flight input of MapStreamerHost.	(2.12.327)
// AMO	261207	Replaced the keyboard flight of FlightInput with CSW.Navigator motion models and kept its script GUID.	(2.12.327)
// AMO	261211	Added the InvertMouse setting that drives CSW.Input.InvertMouse.	(2.12.327)
//
//*****************************************************************************

using System;
using GizmoSDK.GizmoBase;
using UnityEngine;
using Quaternion = UnityEngine.Quaternion;

namespace CSW.Unity
{
	/// <summary>Moves the camera of a CSW.Unity.MapControl with the motion models of CSW.Navigation.</summary>
	/// <remarks>
	/// Each update reads the raw device state from InputSource, steps the CSW.Navigator and writes the observer
	/// pose to MapControl.Camera before the map control samples it. The navigator registers the UFO, FlyingCarpet
	/// and MapExplorer models; F2 switches between them and Home returns to the pose at which the map became ready.
	/// InvertMouse is applied to CSW.Input.InvertMouse of the navigator when it changes.
	/// The navigator picks the surface through MapControl.CreateSurfaceQuery and falls back to the ellipsoid or the
	/// map plane where the map has no answer. A pose that other code writes to the camera is adopted on the next
	/// update. Use on the Unity main thread.
	/// </remarks>
	[DefaultExecutionOrder(-2100)]
	public sealed class NavigationControl : MonoBehaviour
	{
		[Tooltip("Map control whose camera is moved. When empty, the map control on this GameObject is used.")]
		public MapControl MapControl;
		[Tooltip("Motion model that is active when the navigator is created: UFO, FlyingCarpet or MapExplorer.")]
		public string InitialModel = "UFO";
		[Tooltip("Inverts the vertical mouse axis for look and orbit drags (CSW.Input.InvertMouse).")]
		public bool InvertMouse;

		private PlatformReference _platform;
		private SurfaceQuery _surfaceQuery;
		private CSW.Observer _observer;
		private CSW.Input _input;
		private Camera _camera;
		private ulong _generation;
		private string _definition;
		private bool _attached;
		private Vec3D _writtenPosition;
		private Quaternion _writtenRotation;
		private bool _hasWrittenPose;
		private IInputSource _inputSource;
		private IInputSource _cursorOwner;
		private CSW.InputState _state;
		private bool _appliedInvertMouse;

		/// <summary>Device source of the raw input state; CSW.Unity.InputManagerSource when none is assigned.</summary>
		public IInputSource InputSource
		{
			get => _inputSource ??= new InputManagerSource();
			set
			{
				ReleaseCursor();
				_inputSource = value;
			}
		}

		/// <summary>The navigator; null until the map control has a camera and after this component is disabled.</summary>
		/// <remarks>Use it to select models, change bindings, fly to targets and read diagnostics.</remarks>
		public CSW.Navigator Navigator { get; private set; }

		/// <summary>Whether the navigator moves the camera of the current map.</summary>
		public bool IsAttached => _attached;

		/// <summary>Raised after a step with its navigator events and their view position in pixels from the top-left corner.</summary>
		public event Action<CSW.NavigatorEvents, Vector2> NavigationEvents;

		private void Awake()
		{
			if (!MapControl)
				MapControl = GetComponent<MapControl>();
		}

		private void Update()
		{
			var camera = MapControl ? MapControl.Camera : null;
			var scene = MapControl ? MapControl.Scene : null;
			var coordinates = MapControl ? MapControl.Coordinates : null;
			if (camera == null || scene == null || coordinates == null || !coordinates.IsConfigured ||
				MapControl.State == MapControlState.Faulted)
			{
				Detach();
				return;
			}
			if (Navigator == null)
				CreateNavigator();
			// [invert-mouse]
			if (InvertMouse != _appliedInvertMouse)
			{
				_input.InvertMouse = InvertMouse;
				_appliedInvertMouse = InvertMouse;
			}
			// [/invert-mouse]
			if (_attached && (camera != _camera || scene.Generation != _generation || coordinates.Definition != _definition))
				Detach();
			if (!camera.HasPose)
				return;
			if (!_attached)
				Attach(camera, scene.Generation, coordinates.Definition);

			// [step]
			var observer = _observer;
			if (!_hasWrittenPose || !SamePose(camera.GlobalPosition, camera.Rotation))
				observer.SetPose(camera.GlobalPosition, Conversion.ToGizmoOrientation(camera.Rotation));
			observer.FieldOfView = camera.FieldOfView;

			InputSource.Read(camera.UnityCamera, ref _state);
			Navigator.Step(ref _state, UnityEngine.Time.unscaledDeltaTime);

			observer.GetPose(out var position, out var orientation);
			camera.SetPose(position, Conversion.ToUnityRotation(orientation));
			_writtenPosition = camera.GlobalPosition;
			_writtenRotation = camera.Rotation;
			_hasWrittenPose = true;

			SetCursorHidden(Navigator.CursorHidden);
			var events = Navigator.Events;
			if (events != CSW.NavigatorEvents.None)
				NavigationEvents?.Invoke(events, new Vector2((float)Navigator.EventX, (float)Navigator.EventY));
			// [/step]
		}

		private bool SamePose(Vec3D position, Quaternion rotation)
		{
			return position.x == _writtenPosition.x && position.y == _writtenPosition.y &&
				position.z == _writtenPosition.z && rotation == _writtenRotation;
		}

		private void CreateNavigator()
		{
			_platform = Platform.Acquire();
			try
			{
				Navigator = new CSW.Navigator();
				_observer = Navigator.Observer;
				_input = Navigator.Input;
				_input.InvertMouse = InvertMouse;
				_appliedInvertMouse = InvertMouse;
				Navigator.AddDefaultModels();
				if (!string.IsNullOrEmpty(InitialModel) && !Navigator.SetActiveModel(InitialModel))
				{
					using (var active = Navigator.ActiveModel)
						Platform.SendMessage(MessageLevel.WARNING,
							$"CSW NavigationControl: no motion model named '{InitialModel}'; {active?.Name} is active.");
				}
			}
			catch
			{
				DestroyNavigator();
				throw;
			}
		}

		// [attach]
		private void Attach(Camera camera, ulong generation, string definition)
		{
			if (!Navigator.SetCoordinateSystem(definition))
				Platform.SendMessage(MessageLevel.WARNING,
					$"CSW NavigationControl: the navigator cannot resolve the coordinate system '{definition}'.");
			_surfaceQuery = MapControl.CreateSurfaceQuery();
			Navigator.SurfaceQuery = _surfaceQuery;
			_input.ResetState();
			_observer.SetPose(camera.GlobalPosition, Conversion.ToGizmoOrientation(camera.Rotation));
			Navigator.SetHomeToCurrent();
			_camera = camera;
			_generation = generation;
			_definition = definition;
			_hasWrittenPose = false;
			_state = default;
			_attached = true;
		}
		// [/attach]

		private void Detach()
		{
			ReleaseCursor();
			if (!_attached && _surfaceQuery == null)
				return;
			_attached = false;
			_camera = null;
			_hasWrittenPose = false;
			if (Navigator != null)
			{
				Navigator.CancelFlyTo();
				_input.CancelGesture();
				Navigator.SurfaceQuery = null;
			}
			_surfaceQuery?.Dispose();
			_surfaceQuery = null;
		}

		private void SetCursorHidden(bool hidden)
		{
			if (hidden)
				_cursorOwner = InputSource;
			_cursorOwner?.SetCursorHidden(hidden);
			if (!hidden)
				_cursorOwner = null;
		}

		private void ReleaseCursor()
		{
			_cursorOwner?.SetCursorHidden(false);
			_cursorOwner = null;
		}

		private void DestroyNavigator()
		{
			Detach();
			_input?.Dispose();
			_input = null;
			_observer?.Dispose();
			_observer = null;
			Navigator?.Dispose();
			Navigator = null;
			_platform?.Dispose();
			_platform = null;
		}

		private void OnDisable()
		{
			DestroyNavigator();
		}

		private void OnDestroy()
		{
			DestroyNavigator();
		}
	}
}
