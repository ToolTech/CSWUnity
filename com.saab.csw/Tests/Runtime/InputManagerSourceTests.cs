//*****************************************************************************
//
// Copyright (C) SAAB AB
//
// Information Class:	COMPANY UNCLASSIFIED
// Defence Secrecy:		NOT CLASSIFIED
// Export Control:		NOT EXPORT CONTROLLED
//
// File			: InputManagerSourceTests.cs
// Description	: Tests of the Input Manager source of CSW.Unity.NavigationControl
// Product		: Gizmo3D 2.12.326
//
// Revision History...
//
// Who	Date	Description
//
// AMO	261207	Created file.	(2.12.327)
//
//*****************************************************************************

using NUnit.Framework;
using UnityEngine;

namespace CSW.Unity.Tests
{
	public sealed class InputManagerSourceTests
	{
		[Test]
		public void ViewStateStartsAtTheTopLeftCornerOfTheViewAndPointsDeltasDown()
		{
			var view = new Rect(100, 50, 800, 600);
			var state = new CSW.InputState();
			InputManagerSource.ToViewState(ref state, view, new Vector2(150, 600), new Vector2(3, 4), 2);
			Assert.That(state.MouseX, Is.EqualTo(50));
			Assert.That(state.MouseY, Is.EqualTo(50));
			Assert.That(state.MouseDeltaX, Is.EqualTo(3));
			Assert.That(state.MouseDeltaY, Is.EqualTo(-4), "Moving the mouse up moves it towards the top of the view.");
			Assert.That(state.WheelDelta, Is.EqualTo(2));
			Assert.That(state.IsPointerOverView, Is.True);

			InputManagerSource.ToViewState(ref state, view, new Vector2(50, 600), Vector2.zero, 0);
			Assert.That(state.MouseX, Is.EqualTo(-50));
			Assert.That(state.IsPointerOverView, Is.False);
		}

		[Test]
		public void AnUnfocusedApplicationReadsAClearedStateWithTheViewportSize()
		{
			var state = new CSW.InputState { MouseDeltaX = 5, WheelDelta = 1, Buttons = CSW.MouseButtons.Left };
			state.SetKey(CSW.Key.W);
			new UnfocusedInput().Read(new Rect(0, 0, 640.4f, 479.6f), ref state);
			Assert.That(state.MouseDeltaX, Is.Zero);
			Assert.That(state.WheelDelta, Is.Zero);
			Assert.That(state.Buttons, Is.EqualTo(CSW.MouseButtons.None));
			Assert.That(state.IsKeyDown(CSW.Key.W), Is.False);
			Assert.That(state.ViewportWidth, Is.EqualTo(640));
			Assert.That(state.ViewportHeight, Is.EqualTo(480));
		}

		private sealed class UnfocusedInput : InputManagerSource
		{
			public void Read(Rect view, ref CSW.InputState state)
			{
				Fill(ref state, view, false);
			}
		}
	}
}
