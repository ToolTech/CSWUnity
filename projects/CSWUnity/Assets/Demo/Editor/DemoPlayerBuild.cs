//*****************************************************************************
//
// Copyright (C) SAAB AB
//
// Information Class:	COMPANY UNCLASSIFIED
// Defence Secrecy:		NOT CLASSIFIED
// Export Control:		NOT EXPORT CONTROLLED
//
// File			: DemoPlayerBuild.cs
// Description	: Builds the Windows viewer player with its configuration and launchers
// Product		: Gizmo3D 2.12.326
//
// Revision History...
//
// Who	Date	Description
//
// AMO	261104	Added the demo player build with config.xml and the Start Demo.cmd launcher.	(2.12.327)
// AMO	261104	Moved to namespace CSW.Unity.Demo.	(2.12.327)
// AMO	261210	Builds the CSWUnity viewer into Builds/CSWUnity-Viewer with Start Viewer.cmd, Start Tour.cmd and Start Demo.cmd.	(2.12.327)
//
//*****************************************************************************

using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CSW.Unity.Demo
{
	/// <summary>Builds the Windows viewer player into Builds/CSWUnity-Viewer with config.xml and the Start Viewer.cmd, Start Tour.cmd and Start Demo.cmd launchers.</summary>
	/// <remarks>
	/// The launchers start the player in the player folder, where the player reads config.xml; Start Tour.cmd adds -csw-tour
	/// and Start Demo.cmd adds -csw-demo for the figure-eight flight. Scripts build the player with Unity -batchmode -quit -projectPath and
	/// -executeMethod CSW.Unity.Demo.DemoPlayerBuild.Build.
	/// </remarks>
	public static class DemoPlayerBuild
	{
		private const string PlayerFolder = "Builds/CSWUnity-Viewer";

		[MenuItem("CSWUnity/Build Viewer Player")]
		public static void Build()
		{
			var executable = PlayerSettings.productName + ".exe";
			var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
			{
				scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
				locationPathName = Path.Combine(PlayerFolder, executable),
				target = BuildTarget.StandaloneWindows64
			});
			if (report.summary.result != BuildResult.Succeeded)
				throw new BuildFailedException("The viewer player build ended with " + report.summary.result + ".");
			File.Copy("config.xml", Path.Combine(PlayerFolder, "config.xml"), true);
			File.WriteAllText(Path.Combine(PlayerFolder, "Start Viewer.cmd"),
				"@echo off\r\n" +
				"rem Starts the CSWUnity viewer of the CSW reference scene.\r\n" +
				"cd /d \"%~dp0\"\r\n" +
				"start \"\" \"" + executable + "\" %*\r\n");
			File.WriteAllText(Path.Combine(PlayerFolder, "Start Tour.cmd"),
				"@echo off\r\n" +
				"rem Starts the viewer and walks once through its functions.\r\n" +
				"cd /d \"%~dp0\"\r\n" +
				"start \"\" \"" + executable + "\" -csw-tour %*\r\n");
			File.WriteAllText(Path.Combine(PlayerFolder, "Start Demo.cmd"),
				"@echo off\r\n" +
				"rem Starts the demo flight. Extra arguments override its defaults, for example -csw-demo-speed 120.\r\n" +
				"cd /d \"%~dp0\"\r\n" +
				"start \"\" \"" + executable + "\" -csw-demo %*\r\n");
			Debug.Log("Viewer player built in " + Path.GetFullPath(PlayerFolder) + ".");
		}
	}
}
