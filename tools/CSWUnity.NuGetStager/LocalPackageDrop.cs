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
// File         : LocalPackageDrop.cs
// Module       : CSWUnity.NuGetStager
// Description  : Local NuGet drop selection, package versions, and version cohorts.
// Author       : Anders Modén
// Product      : CSWUnity 5.0.0
//
// Revision History...
//
// Who Date   Description
// AMO 261207 Created file (5.0.1)
//
//******************************************************************************

using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace CswUnity.NuGetStager;

/// <summary>
/// NuGet package version with SemVer 2 precedence and up to four numeric release parts.
/// </summary>
internal sealed class PackageVersion : IComparable<PackageVersion>
{
    private readonly long[] _release;
    private readonly string[] _prerelease;

    private PackageVersion(string text, long[] release, string[] prerelease)
    {
        Text = text;
        _release = release;
        _prerelease = prerelease;
    }

    public string Text { get; }

    public bool IsPrerelease => _prerelease.Length > 0;

    public static PackageVersion Parse(string text)
    {
        return TryParse(text, out PackageVersion? version)
            ? version!
            : throw new StagingException($"Invalid package version '{text}'.");
    }

    public static bool TryParse(string? text, out PackageVersion? version)
    {
        version = null;

        if (string.IsNullOrWhiteSpace(text))
            return false;

        string value = text.Trim();
        int metadata = value.IndexOf('+');
        string withoutMetadata = metadata >= 0 ? value[..metadata] : value;
        int dash = withoutMetadata.IndexOf('-');
        string releaseText = dash >= 0 ? withoutMetadata[..dash] : withoutMetadata;
        string prereleaseText = dash >= 0 ? withoutMetadata[(dash + 1)..] : string.Empty;
        string[] releaseParts = releaseText.Split('.');

        if (releaseParts.Length is < 1 or > 4)
            return false;

        long[] release = new long[4];

        for (int index = 0; index < releaseParts.Length; index++)
        {
            if (releaseParts[index].Length == 0
                || !releaseParts[index].All(char.IsAsciiDigit)
                || !long.TryParse(releaseParts[index], out release[index]))
            {
                return false;
            }
        }

        string[] prerelease = [];

        if (dash >= 0)
        {
            prerelease = prereleaseText.Split('.');

            if (prerelease.Any(label => label.Length == 0 || !label.All(IsLabelCharacter)))
                return false;
        }

        version = new PackageVersion(value, release, prerelease);
        return true;
    }

    public int CompareTo(PackageVersion? other)
    {
        if (other is null)
            return 1;

        for (int index = 0; index < _release.Length; index++)
        {
            int release = _release[index].CompareTo(other._release[index]);

            if (release != 0)
                return release;
        }

        if (!IsPrerelease || !other.IsPrerelease)
            return other.IsPrerelease.CompareTo(IsPrerelease);

        int count = Math.Min(_prerelease.Length, other._prerelease.Length);

        for (int index = 0; index < count; index++)
        {
            int label = CompareLabel(_prerelease[index], other._prerelease[index]);

            if (label != 0)
                return label;
        }

        return _prerelease.Length.CompareTo(other._prerelease.Length);
    }

    public bool IsSameVersion(PackageVersion other)
    {
        return CompareTo(other) == 0;
    }

    public override string ToString()
    {
        return Text;
    }

    private static int CompareLabel(string left, string right)
    {
        bool leftNumeric = left.All(char.IsAsciiDigit);
        bool rightNumeric = right.All(char.IsAsciiDigit);

        if (leftNumeric && rightNumeric)
        {
            string leftDigits = left.TrimStart('0');
            string rightDigits = right.TrimStart('0');
            int length = leftDigits.Length.CompareTo(rightDigits.Length);

            return length != 0 ? length : string.CompareOrdinal(leftDigits, rightDigits);
        }

        if (leftNumeric != rightNumeric)
            return leftNumeric ? -1 : 1;

        return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsLabelCharacter(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character == '-';
    }
}

internal sealed record PackageReferenceInfo(string Id, string Version);

internal sealed record LocalDropPackage(string Id, PackageVersion Version, string Path);

/// <summary>Package versions selected from a local drop for one dependency set.</summary>
internal sealed record LocalDropSelection(
    PackageVersion DriverVersion,
    IReadOnlyDictionary<string, string> Versions);

/// <summary>Generated restore inputs for one dependency set in local-drop mode.</summary>
internal sealed record LocalRestorePlan(
    string ProjectPath,
    string NuGetConfigPath,
    string PackagesDirectory,
    LocalDropSelection Selection);

internal static class LocalPackageDrop
{
    public const string DirectoryVariable = "CSW_LOCAL_NUGETS";
    public const string SourceKey = "csw-local-drop";

    public static string DefaultDirectory => OperatingSystem.IsWindows()
        ? @"C:\dev_nugets"
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "dev_nugets");

    /// <summary>Resolves the drop folder: argument, then CSW_LOCAL_NUGETS, then the default folder.</summary>
    public static string ResolveDirectory(string? argument, string? environmentValue)
    {
        string selected = !string.IsNullOrWhiteSpace(argument)
            ? argument
            : !string.IsNullOrWhiteSpace(environmentValue)
                ? environmentValue
                : DefaultDirectory;

        string fullPath = Path.GetFullPath(selected);

        if (!Directory.Exists(fullPath))
        {
            throw new StagingException(
                $"Local NuGet drop does not exist: {fullPath}. Publish CSW packages locally first "
                + "(publish_nuget_local) or pass --local <directory>.");
        }

        return fullPath;
    }

    public static IReadOnlyList<PackageReferenceInfo> ReadPackageReferences(string projectPath)
    {
        XDocument document = LoadXml(projectPath);

        return document
            .Descendants()
            .Where(element => element.Name.LocalName == "PackageReference")
            .Select(element => new PackageReferenceInfo(
                (string?)element.Attribute("Include") ?? string.Empty,
                (string?)element.Attribute("Version") ?? string.Empty))
            .Where(reference => reference.Id.Length > 0)
            .ToList();
    }

    public static IReadOnlyList<LocalDropPackage> FindPackages(string dropDirectory, string packageId)
    {
        string prefix = packageId + ".";
        List<LocalDropPackage> packages = [];

        foreach (string path in Directory.EnumerateFiles(dropDirectory, "*.nupkg", SearchOption.TopDirectoryOnly))
        {
            string name = Path.GetFileNameWithoutExtension(path);

            if (name.EndsWith(".symbols", StringComparison.OrdinalIgnoreCase)
                || !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string versionText = name[prefix.Length..];

            if (versionText.Length > 0
                && char.IsAsciiDigit(versionText[0])
                && PackageVersion.TryParse(versionText, out PackageVersion? version))
            {
                packages.Add(new LocalDropPackage(packageId, version!, path));
            }
        }

        return packages;
    }

    /// <summary>
    /// Selects the highest driver-cohort version present for every direct driver reference and
    /// derives the other cohort versions from the driver packages' declared dependencies.
    /// </summary>
    public static LocalDropSelection Select(
        string dropDirectory,
        DependencySetConfiguration dependencySet,
        IReadOnlyList<PackageReferenceInfo> references)
    {
        VersionCohortConfiguration driver = dependencySet.VersionCohorts.SingleOrDefault(cohort => cohort.Driver)
            ?? throw new StagingException(
                $"Dependency set '{dependencySet.Id}' has no driver version cohort; local-drop mode cannot select versions.");

        PackageReferenceInfo[] driverReferences = references
            .Where(reference => driver.Matches(reference.Id))
            .ToArray();

        if (driverReferences.Length == 0)
            throw new StagingException($"Dependency set '{dependencySet.Id}' has no direct '{driver.Name}' package reference.");

        Dictionary<string, IReadOnlyList<LocalDropPackage>> driverPackages = driverReferences.ToDictionary(
            reference => reference.Id,
            reference => FindPackages(dropDirectory, reference.Id),
            StringComparer.OrdinalIgnoreCase);

        PackageVersion? driverVersion = driverPackages.Values
            .First()
            .Select(package => package.Version)
            .Where(version => driverPackages.Values.All(
                packages => packages.Any(package => package.Version.IsSameVersion(version))))
            .OrderByDescending(version => version, Comparer<PackageVersion>.Default)
            .FirstOrDefault();

        if (driverVersion is null)
        {
            string available = string.Join("; ", driverPackages.Select(pair => pair.Value.Count == 0
                ? $"{pair.Key}: none"
                : $"{pair.Key}: {string.Join(", ", pair.Value.Select(package => package.Version.Text))}"));

            throw new StagingException(
                $"Local NuGet drop {dropDirectory} has no common '{driver.Name}' version for "
                + $"{string.Join(", ", driverPackages.Keys)} ({available}). Publish them together with publish_nuget_local.");
        }

        Dictionary<string, string> versions = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, Dictionary<string, PackageVersion>> followerVersions = new(StringComparer.OrdinalIgnoreCase);

        foreach (PackageReferenceInfo reference in driverReferences)
        {
            LocalDropPackage package = driverPackages[reference.Id].First(candidate => candidate.Version.IsSameVersion(driverVersion));
            versions[reference.Id] = package.Version.Text;

            foreach ((string dependencyId, PackageVersion dependencyVersion) in ReadDependencies(package.Path))
            {
                VersionCohortConfiguration? cohort = dependencySet.FindCohort(dependencyId);

                if (cohort is null || cohort.Driver)
                    continue;

                if (!followerVersions.TryGetValue(cohort.Name, out Dictionary<string, PackageVersion>? declared))
                {
                    declared = new Dictionary<string, PackageVersion>(StringComparer.OrdinalIgnoreCase);
                    followerVersions[cohort.Name] = declared;
                }

                declared[$"{package.Id} -> {dependencyId}"] = dependencyVersion;
            }
        }

        Dictionary<string, PackageVersion> cohortVersions = new(StringComparer.OrdinalIgnoreCase);

        foreach ((string cohortName, Dictionary<string, PackageVersion> declared) in followerVersions)
        {
            PackageVersion[] distinct = DistinctVersions(declared.Values);

            if (distinct.Length != 1)
            {
                throw new StagingException(
                    $"'{driver.Name}' {driverVersion.Text} packages declare mixed '{cohortName}' versions: "
                    + string.Join(", ", declared.Select(pair => $"{pair.Key} {pair.Value.Text}")));
            }

            cohortVersions[cohortName] = distinct[0];
        }

        foreach (PackageReferenceInfo reference in references)
        {
            if (versions.ContainsKey(reference.Id))
                continue;

            VersionCohortConfiguration? cohort = dependencySet.FindCohort(reference.Id);

            if (cohort is null)
            {
                versions[reference.Id] = reference.Version;
                continue;
            }

            if (!cohortVersions.TryGetValue(cohort.Name, out PackageVersion? cohortVersion))
            {
                throw new StagingException(
                    $"'{driver.Name}' {driverVersion.Text} packages declare no '{cohort.Name}' dependency, "
                    + $"so the version of {reference.Id} cannot be selected.");
            }

            LocalDropPackage? package = FindPackages(dropDirectory, reference.Id)
                .FirstOrDefault(candidate => candidate.Version.IsSameVersion(cohortVersion));

            if (package is null)
            {
                throw new StagingException(
                    $"Local NuGet drop {dropDirectory} is missing {reference.Id} {cohortVersion.Text}, required by "
                    + $"'{driver.Name}' {driverVersion.Text}. Publish it with publish_nuget_local.");
            }

            versions[reference.Id] = package.Version.Text;
        }

        return new LocalDropSelection(driverVersion, versions);
    }

    /// <summary>Writes a copy of the dependency project with exact package versions.</summary>
    public static void WriteProject(string sourceProject, string targetProject, IReadOnlyDictionary<string, string> versions)
    {
        XDocument document = LoadXml(sourceProject);

        foreach (XElement element in document.Descendants().Where(element => element.Name.LocalName == "PackageReference"))
        {
            string id = (string?)element.Attribute("Include") ?? string.Empty;

            if (versions.TryGetValue(id, out string? version) && version.Length > 0)
                element.SetAttributeValue("Version", version.StartsWith('[') ? version : $"[{version}]");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(targetProject)!);
        WriteXml(document, targetProject);
    }

    /// <summary>Writes a NuGet configuration whose only package source is the local drop.</summary>
    public static void WriteNuGetConfig(string path, string dropDirectory)
    {
        XDocument document = new(
            new XElement(
                "configuration",
                new XElement(
                    "packageSources",
                    new XElement("clear"),
                    new XElement(
                        "add",
                        new XAttribute("key", SourceKey),
                        new XAttribute("value", dropDirectory))),
                new XElement("packageSourceMapping", new XElement("clear"))));

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        WriteXml(document, path);
    }

    /// <summary>
    /// Verifies that every version cohort resolved to exactly one version in project.assets.json
    /// and returns a short summary such as "CSW 1.2.0, GizmoSDK 2.12.350".
    /// </summary>
    public static string CheckCohorts(string assetsPath, DependencySetConfiguration dependencySet)
    {
        if (dependencySet.VersionCohorts.Count == 0)
            return string.Empty;

        if (!File.Exists(assetsPath))
            throw new StagingException($"NuGet assets file is missing: {assetsPath}");

        Dictionary<string, List<(string Id, PackageVersion Version)>> resolved = new(StringComparer.OrdinalIgnoreCase);

        using (JsonDocument assets = JsonDocument.Parse(File.ReadAllText(assetsPath)))
        {
            if (!assets.RootElement.TryGetProperty("libraries", out JsonElement libraries))
                throw new StagingException($"NuGet assets file has no libraries: {assetsPath}");

            foreach (JsonProperty library in libraries.EnumerateObject())
            {
                if (!library.Value.TryGetProperty("type", out JsonElement type)
                    || !string.Equals(type.GetString(), "package", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                int slash = library.Name.IndexOf('/');

                if (slash <= 0)
                    continue;

                string id = library.Name[..slash];
                VersionCohortConfiguration? cohort = dependencySet.FindCohort(id);

                if (cohort is null)
                    continue;

                if (!resolved.TryGetValue(cohort.Name, out List<(string Id, PackageVersion Version)>? packages))
                {
                    packages = [];
                    resolved[cohort.Name] = packages;
                }

                packages.Add((id, PackageVersion.Parse(library.Name[(slash + 1)..])));
            }
        }

        List<string> summary = [];

        foreach (VersionCohortConfiguration cohort in dependencySet.VersionCohorts)
        {
            if (!resolved.TryGetValue(cohort.Name, out List<(string Id, PackageVersion Version)>? packages))
                continue;

            PackageVersion[] distinct = DistinctVersions(packages.Select(package => package.Version));

            if (distinct.Length != 1)
            {
                throw new StagingException(
                    $"Mixed '{cohort.Name}' package versions resolved: "
                    + string.Join(", ", packages
                        .OrderBy(package => package.Id, StringComparer.OrdinalIgnoreCase)
                        .Select(package => $"{package.Id} {package.Version.Text}")));
            }

            summary.Add($"{cohort.Name} {distinct[0].Text}");
        }

        return string.Join(", ", summary);
    }

    private static IEnumerable<(string Id, PackageVersion Version)> ReadDependencies(string packagePath)
    {
        XDocument nuspec;

        try
        {
            using ZipArchive archive = ZipFile.OpenRead(packagePath);
            ZipArchiveEntry entry = archive.Entries.FirstOrDefault(candidate =>
                    !candidate.FullName.Contains('/')
                    && candidate.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase))
                ?? throw new StagingException($"Package has no nuspec: {packagePath}");

            using Stream stream = entry.Open();
            nuspec = XDocument.Load(stream);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or XmlException)
        {
            throw new StagingException($"Cannot read package {packagePath}: {exception.Message}", exception);
        }

        foreach (XElement dependency in nuspec.Descendants().Where(element => element.Name.LocalName == "dependency"))
        {
            string id = (string?)dependency.Attribute("id") ?? string.Empty;
            PackageVersion? version = LowerBound((string?)dependency.Attribute("version"));

            if (id.Length > 0 && version is not null)
                yield return (id, version);
        }
    }

    private static PackageVersion? LowerBound(string? range)
    {
        if (string.IsNullOrWhiteSpace(range))
            return null;

        string value = range.Trim().TrimStart('[', '(');
        int comma = value.IndexOf(',');
        string lower = (comma >= 0 ? value[..comma] : value).TrimEnd(']', ')').Trim();

        return PackageVersion.TryParse(lower, out PackageVersion? version) ? version : null;
    }

    private static PackageVersion[] DistinctVersions(IEnumerable<PackageVersion> versions)
    {
        List<PackageVersion> distinct = [];

        foreach (PackageVersion version in versions)
        {
            if (!distinct.Any(existing => existing.IsSameVersion(version)))
                distinct.Add(version);
        }

        return distinct.ToArray();
    }

    private static XDocument LoadXml(string path)
    {
        try
        {
            return XDocument.Load(path, LoadOptions.PreserveWhitespace);
        }
        catch (Exception exception) when (exception is IOException or XmlException)
        {
            throw new StagingException($"Cannot read {path}: {exception.Message}", exception);
        }
    }

    private static void WriteXml(XDocument document, string path)
    {
        XmlWriterSettings settings = new()
        {
            Encoding = new UTF8Encoding(false),
            Indent = true,
            NewLineChars = "\r\n",
            OmitXmlDeclaration = false
        };

        using XmlWriter writer = XmlWriter.Create(path, settings);
        document.Save(writer);
    }
}
