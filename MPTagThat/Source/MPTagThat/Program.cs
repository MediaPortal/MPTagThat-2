using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace MPTagThat
{
  /// <summary>
  /// Custom entry point. It registers the assembly resolver before any type
  /// that depends on assemblies in the Bin sub folder is JIT-compiled.
  /// </summary>
  internal static class Program
  {
    [STAThread]
    internal static void Main()
    {
      // LicenseManager resolves its helper assemblies relative to <cwd>\bin.
      Directory.SetCurrentDirectory(AppContext.BaseDirectory);
      AssemblyResolver.Initialize();
      RunApplication();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RunApplication()
    {
      var app = new App();
      app.Run();
    }
  }
}
