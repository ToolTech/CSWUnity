//*****************************************************************************
//
// Copyright (C) SAAB AB
//
// Information Class:	COMPANY UNCLASSIFIED
// Defence Secrecy:		NOT CLASSIFIED
// Export Control:		NOT EXPORT CONTROLLED
//
// File			: IInputSource.cs
// Description	: Device source of the raw input state of CSW.Navigation
// Product		: Gizmo3D 2.12.326
//
// Revision History...
//
// Who	Date	Description
//
// AMO	261207	Created for CSW.Unity.NavigationControl.	(2.12.327)
//
//*****************************************************************************

namespace CSW.Unity
{
	// [input-source]
	/// <summary>Fills the raw device state that CSW.Navigator steps on.</summary>
	/// <remarks>
	/// Implement to drive CSW.Unity.NavigationControl from another device layer, for example the Input System
	/// package, a remote client or a test. CSW.Unity.InputManagerSource reads the Unity Input Manager.
	/// </remarks>
	public interface IInputSource
	{
		/// <summary>Writes this frame's device state for a view into state.</summary>
		/// <remarks>
		/// Mouse positions are pixels from the top-left corner of the view's pixel rectangle. The mouse delta is
		/// positive right and down, and the wheel delta is in notches, positive away from the user.
		/// Clear the state while the application has no focus.
		/// </remarks>
		void Read(UnityEngine.Camera view, ref CSW.InputState state);

		/// <summary>Hides and confines the cursor while the navigator rotates around a pivot.</summary>
		void SetCursorHidden(bool hidden);
	}
	// [/input-source]
}
