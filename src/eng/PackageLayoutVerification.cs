// Copyright (c) 2019-2026 ReactiveUI Association Incorporated. All rights reserved.
// ReactiveUI Association Incorporated licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#:property TargetFramework=net11.0
#:package Microsoft.Extensions.Logging.Console

using System.IO.Compression;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using ReactiveUI.AspNetCore.SignalR.Client.Rx.Eng;

using var loggerFactory = LoggerFactory.Create(static builder => builder.AddSimpleConsole(static options => options.SingleLine = true));

return PackageLayoutVerification.Run(args.Length > 0 ? args[0] : "packages", loggerFactory.CreateLogger("PackageLayout"));

namespace ReactiveUI.AspNetCore.SignalR.Client.Rx.Eng
{
    /// <summary>Verifies the identities, dependencies and contents of the release NuGet packages.</summary>
    internal static partial class PackageLayoutVerification
    {
        /// <summary>The exit code when a package breaks a rule.</summary>
        private const int Failure = 1;

        /// <summary>Gets each expected package id and the Primitives package it must depend on.</summary>
        private static Dictionary<string, string> ExpectedPackages { get; } = new(StringComparer.Ordinal)
        {
            ["ReactiveUI.AspNetCore.SignalR.Client.Rx"] = "ReactiveUI.Primitives",
            ["ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive"] = "ReactiveUI.Primitives.Reactive",
        };

        /// <summary>Gets the target frameworks every package must ship an assembly for.</summary>
        private static HashSet<string> ExpectedFrameworks { get; } = [with(StringComparer.Ordinal), "net47", "net471", "net472", "net48", "net481", "net10.0", "net11.0"];

        /// <summary>Gets the path and file name parts no package may contain.</summary>
        private static string[] ForbiddenParts { get; } = ["/analyzers/", "/bin/", "/obj/", "ReactiveMarbles.ObservableEvents", "SourceGenerator"];

        /// <summary>Verifies every release package in <paramref name="packageDirectory"/>.</summary>
        /// <param name="packageDirectory">The folder holding the packed .nupkg files.</param>
        /// <param name="logger">Receives the result and each failure.</param>
        /// <returns>Zero when every package passes; otherwise, a failure code.</returns>
        internal static int Run(string packageDirectory, ILogger logger)
        {
            var directory = Path.GetFullPath(packageDirectory);
            if (!Directory.Exists(directory))
            {
                LogFailure(logger, $"Package directory does not exist: {directory}");
                return Failure;
            }

            HashSet<string> verified = [with(StringComparer.Ordinal)];
            foreach (var path in Directory.EnumerateFiles(directory, "*.nupkg"))
            {
                if (path.EndsWith(".symbols.nupkg", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (VerifyPackage(path, logger) is not { } packageId)
                {
                    return Failure;
                }

                _ = verified.Add(packageId);
            }

            if (!verified.SetEquals(ExpectedPackages.Keys))
            {
                LogFailure(logger, $"Verified package identities were [{Sorted(verified)}]; expected [{Sorted(ExpectedPackages.Keys)}].");
                return Failure;
            }

            var packages = Sorted(verified);
            LogVerified(logger, packages);
            return 0;
        }

        /// <summary>Checks one package.</summary>
        /// <param name="path">The .nupkg file.</param>
        /// <param name="logger">Receives each failure.</param>
        /// <returns>The package id, or null when the package breaks a rule.</returns>
        private static string? VerifyPackage(string path, ILogger logger)
        {
            var fileName = Path.GetFileName(path);
            using var archive = ZipFile.OpenRead(path);
            var (entryNames, manifest) = ReadEntries(archive);
            if (manifest is null)
            {
                return Reject(logger, $"{fileName} must contain exactly one root package manifest.");
            }

            if (ReadIdentity(manifest) is not ({ } packageId, { } version, { } metadataElement))
            {
                return Reject(logger, $"{fileName} manifest is missing its metadata, id or version.");
            }

            if (!ExpectedPackages.TryGetValue(packageId, out var expectedDependency))
            {
                return Reject(logger, $"Unexpected package identity '{packageId}' in {fileName}.");
            }

            if (!fileName.StartsWith($"{packageId}.{version}", StringComparison.Ordinal))
            {
                return Reject(logger, $"{fileName} does not match manifest identity {packageId} {version}.");
            }

            var failure = DependencyFailure(metadataElement, packageId, expectedDependency) ?? ContentFailure(entryNames, packageId);
            return failure is null ? packageId : Reject(logger, failure);
        }

        /// <summary>Lists the entry paths and finds the single root manifest.</summary>
        /// <param name="archive">The package archive.</param>
        /// <returns>The entry paths with forward slashes, and the manifest, or null unless there is exactly one.</returns>
        private static (List<string> Names, ZipArchiveEntry? Manifest) ReadEntries(ZipArchive archive)
        {
            List<string> entryNames = [];
            ZipArchiveEntry? manifest = null;
            var manifestCount = 0;
            foreach (var entry in archive.Entries)
            {
                var entryName = entry.FullName.Replace('\\', '/');
                entryNames.Add(entryName);
                if (!entryName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase) || entryName.Contains('/', StringComparison.Ordinal))
                {
                    continue;
                }

                manifest = entry;
                manifestCount++;
            }

            return (entryNames, manifestCount == 1 ? manifest : null);
        }

        /// <summary>Reads the package id, version and metadata element from the manifest.</summary>
        /// <param name="manifest">The manifest entry.</param>
        /// <returns>The id, version and metadata element; each is null when missing.</returns>
        private static (string? Id, string? Version, XElement? Metadata) ReadIdentity(ZipArchiveEntry manifest)
        {
            using var stream = manifest.Open();
            var metadataElement = FirstChild(XDocument.Load(stream).Root, "metadata");
            var packageId = FirstChild(metadataElement, "id")?.Value.Trim();
            var version = FirstChild(metadataElement, "version")?.Value.Trim();
            return (string.IsNullOrEmpty(packageId) ? null : packageId, string.IsNullOrEmpty(version) ? null : version, metadataElement);
        }

        /// <summary>Checks that the package depends on its Primitives package and the lean package avoids System.Reactive.</summary>
        /// <param name="metadataElement">The manifest metadata element.</param>
        /// <param name="packageId">The package id.</param>
        /// <param name="expectedDependency">The package it must depend on.</param>
        /// <returns>The failure message, or null when the dependencies pass.</returns>
        private static string? DependencyFailure(XElement metadataElement, string packageId, string expectedDependency)
        {
            HashSet<string> dependencies = [with(StringComparer.Ordinal)];
            foreach (var element in metadataElement.Descendants())
            {
                if (element.Name.LocalName == "dependency" && element.Attribute("id")?.Value is { } dependencyId)
                {
                    _ = dependencies.Add(dependencyId);
                }
            }

            if (!dependencies.Contains(expectedDependency))
            {
                return $"{packageId} must depend on {expectedDependency}.";
            }

            return packageId.EndsWith(".Rx", StringComparison.Ordinal) && dependencies.Contains("System.Reactive")
                ? "The lean package must not depend on System.Reactive."
                : null;
        }

        /// <summary>Checks the package files: no build output or generators, and one assembly per expected framework.</summary>
        /// <param name="entryNames">The package entry paths, with forward slashes.</param>
        /// <param name="packageId">The package id.</param>
        /// <returns>The failure message, or null when the contents pass.</returns>
        private static string? ContentFailure(List<string> entryNames, string packageId)
        {
            var assemblyName = $"{packageId}.dll";
            HashSet<string> frameworks = [with(StringComparer.Ordinal)];
            foreach (var entryName in entryNames)
            {
                var rooted = $"/{entryName}";
                if (ContainsAny(rooted, ForbiddenParts))
                {
                    return $"{packageId} contains forbidden analyzer, generator, bin, or obj content: {entryName}";
                }

                if (entryName.Split('/') is ["lib", var framework, var file] && file == assemblyName)
                {
                    _ = frameworks.Add(framework);
                    continue;
                }

                if (rooted.Contains("/lib/", StringComparison.Ordinal) && entryName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                {
                    return $"{packageId} contains an unexpected library assembly: {entryName}";
                }
            }

            return frameworks.SetEquals(ExpectedFrameworks)
                ? null
                : $"{packageId} framework assemblies were [{Sorted(frameworks)}]; expected [{Sorted(ExpectedFrameworks)}].";
        }

        /// <summary>Finds the first child element with the given local name.</summary>
        /// <param name="parent">The parent element, or null.</param>
        /// <param name="localName">The local name, ignoring the manifest namespace.</param>
        /// <returns>The child, or null when there is none.</returns>
        private static XElement? FirstChild(XElement? parent, string localName)
        {
            foreach (var child in parent?.Elements() ?? [])
            {
                if (child.Name.LocalName == localName)
                {
                    return child;
                }
            }

            return null;
        }

        /// <summary>Checks whether <paramref name="value"/> contains any of <paramref name="parts"/>, ignoring case.</summary>
        /// <param name="value">The text to search.</param>
        /// <param name="parts">The parts to look for.</param>
        /// <returns>Whether one part is present.</returns>
        private static bool ContainsAny(string value, string[] parts)
        {
            foreach (var part in parts)
            {
                if (value.Contains(part, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Joins values in ordinal order.</summary>
        /// <param name="values">The values.</param>
        /// <returns>The values, comma separated.</returns>
        private static string Sorted(IEnumerable<string> values)
        {
            List<string> list = [.. values];
            list.Sort(StringComparer.Ordinal);
            return string.Join(", ", list);
        }

        /// <summary>Logs a failed check.</summary>
        /// <param name="logger">The logger.</param>
        /// <param name="message">What failed.</param>
        /// <returns>Always null, for a failed package.</returns>
        private static string? Reject(ILogger logger, string message)
        {
            LogFailure(logger, message);
            return null;
        }

        /// <summary>Logs a verification failure.</summary>
        /// <param name="logger">The logger.</param>
        /// <param name="message">What failed.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "Package verification failed: {Message}")]
        private static partial void LogFailure(ILogger logger, string message);

        /// <summary>Logs the verified package ids.</summary>
        /// <param name="logger">The logger.</param>
        /// <param name="packages">The verified package ids.</param>
        [LoggerMessage(Level = LogLevel.Information, Message = "Verified package layout for: {Packages}")]
        private static partial void LogVerified(ILogger logger, string packages);
    }
}
