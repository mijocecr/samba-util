using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using SAMBA_Util.Helpers;

namespace SAMBA_Util.Views;

public partial class AboutDialog : Window
{
    public AboutDialog()
    {
        InitializeComponent();
        LoadInfo();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private void LoadInfo()
    {
        this.FindControl<TextBlock>("NameText")!.Text = AppInfo.Name;
        this.FindControl<TextBlock>("VersionText")!.Text = $"Version {AppInfo.Version}";
        this.FindControl<TextBlock>("DescriptionText")!.Text = AppInfo.Description;
        this.FindControl<TextBlock>("AuthorText")!.Text = $"Author: {AppInfo.Author} <{AppInfo.AuthorEmail}>";
        this.FindControl<TextBlock>("LicenseText")!.Text = $"License: {AppInfo.License}";
        this.FindControl<TextBlock>("CopyrightText")!.Text = AppInfo.Copyright;
        this.FindControl<SelectableTextBlock>("ProjectUrlText")!.Text = AppInfo.ProjectUrl;
        this.FindControl<SelectableTextBlock>("SupportEmailText")!.Text = AppInfo.SupportEmail;
        this.FindControl<SelectableTextBlock>("BugReportText")!.Text = AppInfo.BugReportUrl;
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
