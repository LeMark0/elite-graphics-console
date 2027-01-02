using System.Reflection;

namespace EliteGraphics.App;

/// <summary>The version of the running program, with a prerelease suffix when it has one. Elite Console 2.0.0-rc.1 is not 2.0.0.</summary>
internal static class AppVersion
{
    public static string Of(Assembly assembly)=>Text(assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,assembly.GetName().Version);
    /// <summary>Build metadata, which starts at the plus sign, says nothing to a pilot. Without a product version the three numbers of the assembly are what is known.</summary>
    internal static string Text(string? product,Version? assembly)=>product?.Split('+')[0].Trim() is {Length:>0} version?version:assembly?.ToString(3)??"unknown version";
}
