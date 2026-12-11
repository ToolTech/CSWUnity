//*****************************************************************************
//
// Copyright (C) SAAB AB
//
// Information Class:	COMPANY UNCLASSIFIED
// Defence Secrecy:		NOT CLASSIFIED
// Export Control:		NOT EXPORT CONTROLLED
//
// File			: InputManagerSource.cs
// Description	: Unity Input Manager source of the raw input state of CSW.Navigation
// Product		: Gizmo3D 2.12.326
//
// Revision History...
//
// Who	Date	Description
//
// AMO	261207	Created for CSW.Unity.NavigationControl.	(2.12.327)
//
//*****************************************************************************

using UnityEngine;

namespace CSW.Unity
{
	/// <summary>Reads the mouse and keyboard of the Unity Input Manager into the raw state of CSW.Navigation.</summary>
	/// <remarks>
	/// The mouse delta is the difference of successive positions, so the host project needs no Input Manager axes.
	/// The wheel delta is Input.mouseScrollDelta.y. Without the Input Manager, the active input handler of the
	/// player settings, every state is cleared. The Input Manager cannot move the cursor, so the cursor stays where
	/// the rotation leaves it when it is shown again.
	/// </remarks>
	public class InputManagerSource : IInputSource
	{
		private static readonly (CSW.Key Key, KeyCode Code)[] KeyMap =
		{
			(CSW.Key.W, KeyCode.W),
			(CSW.Key.A, KeyCode.A),
			(CSW.Key.S, KeyCode.S),
			(CSW.Key.D, KeyCode.D),
			(CSW.Key.Q, KeyCode.Q),
			(CSW.Key.E, KeyCode.E),
			(CSW.Key.R, KeyCode.R),
			(CSW.Key.F, KeyCode.F),
			(CSW.Key.N, KeyCode.N),
			(CSW.Key.Up, KeyCode.UpArrow),
			(CSW.Key.Down, KeyCode.DownArrow),
			(CSW.Key.Left, KeyCode.LeftArrow),
			(CSW.Key.Right, KeyCode.RightArrow),
			(CSW.Key.PageUp, KeyCode.PageUp),
			(CSW.Key.PageDown, KeyCode.PageDown),
			(CSW.Key.Space, KeyCode.Space),
			(CSW.Key.F2, KeyCode.F2),
			(CSW.Key.Home, KeyCode.Home),
			(CSW.Key.Escape, KeyCode.Escape),
		};

		private Vector2 _lastPosition;
		private bool _hasLastPosition;
		private bool _cursorHidden;
		private bool _restoreVisible = true;
		private CursorLockMode _restoreLockState = CursorLockMode.None;

		/// <summary>Whether the cursor is hidden by SetCursorHidden.</summary>
		public bool CursorHidden => _cursorHidden;

		/// <inheritdoc/>
		public virtual void Read(UnityEngine.Camera view, ref CSW.InputState state)
		{
			var rect = view ? view.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
			Fill(ref state, rect, Application.isFocused);
		}

		/// <summary>Writes the Input Manager state relative to a view's pixel rectangle; clears it without focus.</summary>
		protected void Fill(ref CSW.InputState state, Rect view, bool focused)
		{
			state.Clear();
			state.ViewportWidth = (uint)Mathf.Max(1, Mathf.RoundToInt(view.width));
			state.ViewportHeight = (uint)Mathf.Max(1, Mathf.RoundToInt(view.height));
#if ENABLE_LEGACY_INPUT_MANAGER
			if (!focused || !UnityEngine.Input.mousePresent)
			{
				_hasLastPosition = false;
				return;
			}
			Vector2 position = UnityEngine.Input.mousePosition;
			var delta = _hasLastPosition ? position - _lastPosition : Vector2.zero;
			_lastPosition = position;
			_hasLastPosition = true;
			ToViewState(ref state, view, position, delta, UnityEngine.Input.mouseScrollDelta.y);

			if (UnityEngine.Input.GetMouseButton(0))
				state.Buttons |= CSW.MouseButtons.Left;
			if (UnityEngine.Input.GetMouseButton(2))
				state.Buttons |= CSW.MouseButtons.Middle;
			if (UnityEngine.Input.GetMouseButton(1))
				state.Buttons |= CSW.MouseButtons.Right;

			if (UnityEngine.Input.GetKey(KeyCode.LeftShift) || UnityEngine.Input.GetKey(KeyCode.RightShift))
				state.Modifiers |= CSW.Modifiers.Shift;
			if (UnityEngine.Input.GetKey(KeyCode.LeftControl) || UnityEngine.Input.GetKey(KeyCode.RightControl))
				state.Modifiers |= CSW.Modifiers.Ctrl;
			if (UnityEngine.Input.GetKey(KeyCode.LeftAlt) || UnityEngine.Input.GetKey(KeyCode.RightAlt))
				state.Modifiers |= CSW.Modifiers.Alt;

			foreach (var (key, code) in KeyMap)
				if (UnityEngine.Input.GetKey(code))
					state.SetKey(key);
#else
			_hasLastPosition = false;
#endif
		}

		// [view-state]
		/// <summary>Writes a Unity screen position, delta and wheel into the view-relative fields of state.</summary>
		/// <remarks>Unity screen positions start at the bottom-left corner; CSW.Navigation's start at the top-left corner.</remarks>
		public static void ToViewState(ref CSW.InputState state, Rect view, Vector2 position, Vector2 delta, float wheel)
		{
			state.MouseX = position.x - view.x;
			state.MouseY = view.yMax - position.y;
			state.MouseDeltaX = delta.x;
			state.MouseDeltaY = -delta.y;
			state.WheelDelta = wheel;
			state.IsPointerOverView = view.Contains(position);
		}
		// [/view-state]

		/// <inheritdoc/>
		public virtual void SetCursorHidden(bool hidden)
		{
			if (hidden == _cursorHidden)
				return;
			if (hidden)
			{
				_restoreVisible = Cursor.visible;
				_restoreLockState = Cursor.lockState;
				Cursor.visible = false;
				Cursor.lockState = CursorLockMode.Confined;
			}
			else
			{
				Cursor.visible = _restoreVisible;
				Cursor.lockState = _restoreLockState;
			}
			_cursorHidden = hidden;
		}
	}
}
