using System.Diagnostics;
using Spectre.Console;
using SMEH;
using SMEH.Helpers;

namespace SMEH.Services;

/// <summary>Opens the project's FactoryGame.uproject in the default application.</summary>
public class OpenEditorService
{
    private readonly WwiseCliOptions _wwiseCliOptions;

    public OpenEditorService(WwiseCliOptions wwiseCliOptions)
    {
        _wwiseCliOptions = wwiseCliOptions;
    }

    public Task<bool> RunAsync()
    {
        var projectDir = ProjectPathHelper.ResolveStarterProjectPath(_wwiseCliOptions);
        if (string.IsNullOrEmpty(projectDir))
        {
            return Task.FromResult(false);
        }

        var fullUprojectPath = Path.Combine(projectDir, AppDefaults.StarterProjectFileName);
        AnsiConsole.MarkupLineInterpolated($"[dim]Opening project: {Markup.Escape(fullUprojectPath)}[/]");
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = fullUprojectPath,
                UseShellExecute = true
            });
            if (process != null)
            {
                AnsiConsole.MarkupLine("[green]Project is opening. You can return to the menu.[/]");
                return Task.FromResult(true);
            }
            AnsiConsole.MarkupLine("[red]Failed to open project.[/]");
            return Task.FromResult(false);
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Failed to open project: {Markup.Escape(ex.Message)}[/]");
            return Task.FromResult(false);
        }
    }

}
