using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace MPTagThat
{
  /// <summary>
  /// Replaces the old App.config probing path. .NET (Core) no longer supports
  /// "probing privatePath", so managed assemblies are resolved from the
  /// Bin/Localization sub folders through the default load context.
  /// The module initializer ensures this is active before any application code runs.
  /// </summary>
  internal static class AssemblyResolver
  {
    private static bool _initialized;
    private static readonly string[] ManagedProbeFolders = { "Bin", "Localization" };
    private static readonly string[] NativeProbeFolders = { "Bin", @"Bin\x64", @"Bin\x64\Plugins" };

    [ModuleInitializer]
    internal static void Initialize()
    {
      if (_initialized)
      {
        return;
      }

      _initialized = true;
      AssemblyLoadContext.Default.Resolving += ResolveManagedAssembly;
      AddNativeProbePaths();
    }

    private static Assembly ResolveManagedAssembly(AssemblyLoadContext context, AssemblyName assemblyName)
    {
      var baseDirectory = AppContext.BaseDirectory;
      var fileName = assemblyName.Name + ".dll";

      var candidates = new List<string>();

      // Satellite assemblies: Localization\<culture> and Bin\<culture>
      if (!string.IsNullOrEmpty(assemblyName.CultureName))
      {
        candidates.Add(Path.Combine(baseDirectory, "Localization", assemblyName.CultureName, fileName));
        candidates.Add(Path.Combine(baseDirectory, "Bin", assemblyName.CultureName, fileName));
      }

      foreach (var folder in ManagedProbeFolders)
      {
        candidates.Add(Path.Combine(baseDirectory, folder, fileName));
      }

      foreach (var candidate in candidates)
      {
        if (!File.Exists(candidate))
        {
          continue;
        }

        try
        {
          return context.LoadFromAssemblyPath(candidate);
        }
        catch
        {
          // Try the next probe location.
        }
      }

      return null;
    }

    private static void AddNativeProbePaths()
    {
      var baseDirectory = AppContext.BaseDirectory;
      var path = Environment.GetEnvironmentVariable("Path") ?? string.Empty;

      foreach (var folder in NativeProbeFolders)
      {
        var probePath = Path.Combine(baseDirectory, folder);
        if (Directory.Exists(probePath))
        {
          path = path + ";" + probePath;
        }
      }

      Environment.SetEnvironmentVariable("Path", path);
    }
  }
}
