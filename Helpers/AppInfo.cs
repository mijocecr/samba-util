using System;
using System.Reflection;

namespace SAMBA_Util.Helpers;

/// <summary>Basic application metadata shown in the About dialog.</summary>
public static class AppInfo
{
    public static string Version
    {
        get
        {
            var assembly = typeof(AppInfo).Assembly;
            string? informational = assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion;

            if (!string.IsNullOrWhiteSpace(informational))
            {
                int plus = informational.IndexOf('+');
                return plus > 0 ? informational[..plus] : informational;
            }

            return assembly.GetName().Version?.ToString(3) ?? "unknown";
        }
    }
}
