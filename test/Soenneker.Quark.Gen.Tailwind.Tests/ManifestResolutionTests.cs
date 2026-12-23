using Soenneker.Utils.Path;
using Soenneker.Utils.Directory.Abstract;
using Soenneker.Utils.MemoryStream;
using Microsoft.Extensions.Logging.Abstractions;
using Soenneker.Utils.File.Abstract;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Soenneker.Quark.Gen.Tailwind.BuildTasks;

namespace Soenneker.Quark.Gen.Tailwind.Tests;

public sealed class ManifestResolutionTests
{
    private static readonly IDirectoryUtil _directories = new Soenneker.Utils.Directory.DirectoryUtil(new PathUtil(), NullLogger<Soenneker.Utils.Directory.DirectoryUtil>.Instance);

    private static readonly IFileUtil _files = new Soenneker.Utils.File.FileUtil(NullLogger<Soenneker.Utils.File.FileUtil>.Instance, new MemoryStreamUtil());

    [Test]
    [Arguments("$(LocalQuarkSuiteProject)", false)]
    [Arguments("Missing.csproj", false)]
    [Arguments("LocalSuite/Quark.csproj", true)]
    public async Task ProjectReferenceResolutionUsesExistingProjectsOrRestoredPackage(string include, bool localProjectExists, CancellationToken cancellationToken)
    {
        string root = Path.Combine(Path.GetTempPath(), "quark-manifest-" + Guid.NewGuid());
        await _directories.Create(Path.Combine(root, "tailwind"), cancellationToken: cancellationToken);
        await _directories.Create(Path.Combine(root, "obj"), cancellationToken: cancellationToken);
        string packages = Path.Combine(root, "packages");
        string packageManifest = Path.Combine(packages, "soenneker.quark.suite", "4.0.1", "tailwind", "quark-suite-tailwind-manifest.txt");
        await _directories.Create(Path.GetDirectoryName(packageManifest)!, cancellationToken: cancellationToken);
        var services = new ServiceCollection();
        services.AddLogging();
        Startup.ConfigureServices(services);
        await using ServiceProvider provider = services.BuildServiceProvider();
        try
        {
            await _files.Write(Path.Combine(root, "App.csproj"), $$"""
                <Project><ItemGroup>
                  <ProjectReference Include="{{include}}" />
                </ItemGroup></Project>
                """, cancellationToken: cancellationToken);
            await _files.Write(Path.Combine(root, "tailwind", "quark-suite-tailwind-manifest.txt"), "stale", cancellationToken: cancellationToken);
            await _files.Write(packageManifest, "md:w-[2.5rem]\nw-[calc(100%-2rem)]\nwhitespace-pre-line", cancellationToken: cancellationToken);
            string expected = packageManifest;
            if (localProjectExists)
            {
                string localDirectory = Path.Combine(root, "LocalSuite");
                await _directories.Create(Path.Combine(localDirectory, "tailwind"), cancellationToken: cancellationToken);
                await _files.Write(Path.Combine(localDirectory, "Quark.csproj"), "<Project />", cancellationToken: cancellationToken);
                expected = Path.Combine(localDirectory, "tailwind", "quark-suite-tailwind-manifest.txt");
                await _files.Write(expected, "local-suite", cancellationToken: cancellationToken);
            }
            string assets = JsonSerializer.Serialize(new
            {
                libraries = new Dictionary<string, object> { ["Soenneker.Quark.Suite/4.0.1"] = new { } },
                packageFolders = new Dictionary<string, object> { [packages] = new { } }
            });
            await _files.Write(Path.Combine(root, "obj", "project.assets.json"), assets, cancellationToken: cancellationToken);
            var runner = ActivatorUtilities.CreateInstance<TailwindGeneratorRunner>(provider);
            MethodInfo resolve = typeof(TailwindGeneratorRunner).GetMethod("ResolveManifestPath", BindingFlags.NonPublic | BindingFlags.Instance)!;
            string? result = await (Task<string?>)resolve.Invoke(runner, [root, new Dictionary<string, string>(), cancellationToken])!;
            if (result != expected)
                throw new InvalidOperationException($"Expected {expected}, received {result}.");
        }
        finally
        {
            await _directories.Delete(root);
        }
    }
}
