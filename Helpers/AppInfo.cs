using System;

namespace SAMBA_Util.Helpers;

public static class AppInfo
{
    public const string Name = "SAMBA-Util";
    public const string Description = "A simple and modern GUI for managing Samba.";
    public const string License = "MIT";
    public const string Author = "Miguel Cerrato";
    public const string AuthorEmail = "miguel.cerrato@proton.me";
    public const string ProjectUrl = "https://github.com/mijocecr/samba-util";
    public const string SupportEmail = "mijocecr@protonmail.com";
    public const string BugReportUrl = "https://github.com/mijocecr/samba-util/issues";

    public static string Version =>
        typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "unknown";

    public static string Copyright =>
        $"© {DateTime.Now.Year} {Author}";
}
