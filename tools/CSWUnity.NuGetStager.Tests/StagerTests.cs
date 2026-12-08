//******************************************************************************
//
// Copyright (C) SAAB AB
//
// All rights, including the copyright, to the computer program(s)
// herein belong to Saab AB. The program(s) may be used and/or
// copied only with the written permission of Saab AB, or in
// accordance with the terms and conditions stipulated in the
// agreement/contract under which the program(s) have been supplied.
//
// Information Class:  COMPANY UNCLASSIFIED
// Defence Secrecy:    NOT CLASSIFIED
// Export Control:     NOT EXPORT CONTROLLED
//
// File         : StagerTests.cs
// Module       : CSWUnity.NuGetStager.Tests
// Description  : Focused staging configuration and binary validation tests.
// Author       : Anders Modén
// Product      : CSWUnity 5.0.0
//
// Revision History...
//
// Who Date   Description
// AMO 261022 Created file (5.0.1)
// AMO 261207 Added local NuGet drop staging and version cohorts (5.0.1)
//
//******************************************************************************

using System.IO.Compression;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CswUnity.NuGetStager.Tests;

[TestClass]
public sealed class StagerTests
{
    [TestMethod]
    public void DeterministicGuidUsesNormalizedCaseInsensitiveAssetPath()
    {
        string windowsPath = UnityPackageWriter.CreateDeterministicGuid(@"Runtime\Managed\GizmoBase.dll");
        string unityPath = UnityPackageWriter.CreateDeterministicGuid("runtime/managed/gizmobase.dll");

        Assert.AreEqual(windowsPath, unityPath);
        Assert.AreEqual(32, windowsPath.Length);
    }

    [TestMethod]
    public void BinaryInspectorRecognizesManagedAssembly()
    {
        BinaryInspection inspection = BinaryInspector.Inspect(typeof(StagerTests).Assembly.Location);

        Assert.AreEqual(BinaryKind.Managed, inspection.Kind);
    }

    [TestMethod]
    public void BinaryInspectorRecognizesWindowsNativeLibrary()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Inconclusive("The phase-1 native binary test requires Windows.");

        string kernel32 = Path.Combine(Environment.SystemDirectory, "kernel32.dll");
        BinaryInspection inspection = BinaryInspector.Inspect(kernel32);

        Assert.AreEqual(BinaryKind.Native, inspection.Kind);
    }

    [TestMethod]
    public void ConfigurationRejectsRequiredDisabledPlatform()
    {
        using TemporaryDirectory temporary = new();
        string projectPath = Path.Combine(temporary.Path, "Dependencies.csproj");
        File.WriteAllText(projectPath, "<Project Sdk=\"Microsoft.NET.Sdk\" />", Encoding.UTF8);
        File.WriteAllText(Path.Combine(temporary.Path, "packages.lock.json"), "{}", Encoding.UTF8);

        string configurationPath = Path.Combine(temporary.Path, "staging.json");
        File.WriteAllText(
            configurationPath,
            """
            {
              "schemaVersion": 1,
              "profile": "test",
              "outputDirectory": "generated/output/package",
              "workDirectory": "generated/work/temp",
              "unityPackage": {
                "name": "com.saab.test",
                "version": "1.0.0",
                "displayName": "Test",
                "unity": "6000.0",
                "author": "SAAB AB"
              },
              "dependencySets": [
                {
                  "id": "dependencies",
                  "project": "Dependencies.csproj",
                  "anchorAssembly": "Dependencies.dll",
                  "requiredManagedAssemblies": [ "Managed.dll" ]
                }
              ],
              "platforms": [
                {
                  "id": "disabled",
                  "displayName": "Disabled",
                  "enabled": false,
                  "required": true
                }
              ]
            }
            """,
            Encoding.UTF8);

        StagingException exception = Assert.ThrowsException<StagingException>(
            () => StagingConfiguration.Load(configurationPath));

        StringAssert.Contains(exception.Message, "cannot be required while disabled");
    }

    [TestMethod]
    public void PackageVersionUsesNuGetPrecedence()
    {
        string[] ordered =
        [
            "1.1.1.1-prepare.9",
            "1.1.1.1-prepare.10",
            "1.1.1.1-prepare.20261105.1",
            "1.1.1.1",
            "1.1.1.9",
            "1.1.1.10"
        ];

        for (int index = 1; index < ordered.Length; index++)
        {
            Assert.IsTrue(
                PackageVersion.Parse(ordered[index - 1]).CompareTo(PackageVersion.Parse(ordered[index])) < 0,
                $"{ordered[index - 1]} < {ordered[index]}");
        }

        Assert.IsTrue(PackageVersion.Parse("1.2").IsSameVersion(PackageVersion.Parse("1.2.0.0+build")));
        Assert.IsFalse(PackageVersion.TryParse("SceneManager.1.0", out _));
    }

    [TestMethod]
    public void LocalDropSelectsHighestCommonCswVersionAndFollowsGizmoDependencies()
    {
        using TemporaryDirectory drop = new();
        WritePackage(drop.Path, "CSW.SceneManager", "1.0.0", ("Gizmo3D", "[2.12.349]"));
        WritePackage(drop.Path, "CSW.SceneManager", "1.1.0", ("Gizmo3D", "[2.12.350]"), ("cswSceneManager", "[1.1.0]"));
        WritePackage(drop.Path, "CSW.SceneManager", "1.2.0", ("Gizmo3D", "[2.12.351]"));
        WritePackage(drop.Path, "CSW.Navigation", "1.0.0", ("GizmoBase", "[2.12.349]"));
        WritePackage(drop.Path, "CSW.Navigation", "1.1.0", ("GizmoBase", "2.12.350"));
        WritePackage(drop.Path, "GizmoDistribution", "2.12.350");
        WritePackage(drop.Path, "GizmoDistribution", "2.12.351");

        LocalDropSelection selection = LocalPackageDrop.Select(
            drop.Path,
            CreateCohortDependencySet(),
            [
                new PackageReferenceInfo("CSW.SceneManager", "[1.0.0]"),
                new PackageReferenceInfo("CSW.Navigation", "[1.0.0]"),
                new PackageReferenceInfo("GizmoDistribution", "[2.12.349]"),
                new PackageReferenceInfo("Other.Package", "3.0.0")
            ]);

        Assert.AreEqual("1.1.0", selection.DriverVersion.Text);
        Assert.AreEqual("1.1.0", selection.Versions["CSW.Navigation"]);
        Assert.AreEqual("2.12.350", selection.Versions["GizmoDistribution"]);
        Assert.AreEqual("3.0.0", selection.Versions["Other.Package"]);
    }

    [TestMethod]
    public void LocalDropRejectsMixedGizmoDependencies()
    {
        using TemporaryDirectory drop = new();
        WritePackage(drop.Path, "CSW.SceneManager", "1.1.0", ("Gizmo3D", "[2.12.350]"));
        WritePackage(drop.Path, "CSW.Navigation", "1.1.0", ("GizmoBase", "[2.12.351]"));
        WritePackage(drop.Path, "GizmoDistribution", "2.12.350");

        StagingException exception = Assert.ThrowsException<StagingException>(() => LocalPackageDrop.Select(
            drop.Path,
            CreateCohortDependencySet(),
            [
                new PackageReferenceInfo("CSW.SceneManager", "[1.0.0]"),
                new PackageReferenceInfo("CSW.Navigation", "[1.0.0]"),
                new PackageReferenceInfo("GizmoDistribution", "[2.12.349]")
            ]));

        StringAssert.Contains(exception.Message, "mixed 'GizmoSDK' versions");
    }

    [TestMethod]
    public void CohortCheckRejectsMixedResolvedVersions()
    {
        using TemporaryDirectory temporary = new();
        string assetsPath = Path.Combine(temporary.Path, "project.assets.json");
        File.WriteAllText(
            assetsPath,
            """
            {
              "libraries": {
                "CSW.SceneManager/1.1.0": { "type": "package" },
                "GizmoBase/2.12.350": { "type": "package" },
                "Gizmo3D/2.12.351": { "type": "package" },
                "Local/1.0.0": { "type": "project" }
              }
            }
            """,
            Encoding.UTF8);

        StagingException exception = Assert.ThrowsException<StagingException>(
            () => LocalPackageDrop.CheckCohorts(assetsPath, CreateCohortDependencySet()));

        StringAssert.Contains(exception.Message, "Gizmo3D 2.12.351");

        File.WriteAllText(
            assetsPath,
            """{ "libraries": { "CSW.SceneManager/1.1.0": { "type": "package" }, "gzBase/2.12.350": { "type": "package" } } }""",
            Encoding.UTF8);

        Assert.AreEqual("CSW 1.1.0, GizmoSDK 2.12.350", LocalPackageDrop.CheckCohorts(assetsPath, CreateCohortDependencySet()));
    }

    [TestMethod]
    public void CommandLineParsesLocalDropWithOptionalDirectory()
    {
        Program.CommandLineOptions defaultDrop = Program.CommandLineOptions.Parse(["stage", "--local"]);
        Program.CommandLineOptions explicitDrop = Program.CommandLineOptions.Parse(
            ["stage", "--local", @"D:\drop", "--config", "custom.json"]);

        Assert.IsTrue(defaultDrop.UseLocalDrop);
        Assert.IsNull(defaultDrop.LocalDropDirectory);
        Assert.IsTrue(explicitDrop.UseLocalDrop);
        Assert.AreEqual(@"D:\drop", explicitDrop.LocalDropDirectory);
        Assert.AreEqual("custom.json", explicitDrop.ConfigurationPath);
    }

    private static DependencySetConfiguration CreateCohortDependencySet()
    {
        return new DependencySetConfiguration
        {
            Id = "dependencies",
            VersionCohorts =
            [
                new VersionCohortConfiguration { Name = "CSW", Driver = true, Packages = ["CSW.*", "csw*"] },
                new VersionCohortConfiguration { Name = "GizmoSDK", Packages = ["Gizmo*", "gz*", "Coordinate"] }
            ]
        };
    }

    private static void WritePackage(string directory, string id, string version, params (string Id, string Version)[] dependencies)
    {
        string dependencyElements = string.Concat(
            dependencies.Select(dependency => $"<dependency id=\"{dependency.Id}\" version=\"{dependency.Version}\" />"));
        string nuspec =
            $"""
             <?xml version="1.0" encoding="utf-8"?>
             <package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
               <metadata>
                 <id>{id}</id>
                 <version>{version}</version>
                 <dependencies><group targetFramework=".NETFramework4.8">{dependencyElements}</group></dependencies>
               </metadata>
             </package>
             """;

        using ZipArchive archive = ZipFile.Open(Path.Combine(directory, $"{id}.{version}.nupkg"), ZipArchiveMode.Create);
        using StreamWriter writer = new(archive.CreateEntry($"{id}.nuspec").Open(), new UTF8Encoding(false));
        writer.Write(nuspec);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"cswunity-stager-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, true);
        }
    }
}
