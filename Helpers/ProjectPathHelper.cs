using Spectre.Console;
using SMEH;

namespace SMEH.Helpers;

/// <summary>
/// Shared logic for resolving and prompting project/engine paths used by Build Editor,
/// Generate VS Project, Wwise CLI, and Open Editor services.
/// </summary>
public static class ProjectPathHelper
{
    /// <summary>
    /// Resolves the SatisfactoryModLoader clone path from options, the current run's clone state, or user prompt.
    /// </summary>
    public static string? ResolveStarterProjectPath(WwiseCliOptions options)
    {
        var path = options.StarterProjectPath?.Trim();
        if (SmehState.HasStarterProject(path))
        {
            return Path.GetFullPath(path!);
        }

        path = SmehState.GetLastClonePath();
        if (SmehState.HasStarterProject(path))
        {
            return path;
        }

        AnsiConsole.MarkupLine("[yellow]Starter project path not found. Run option 5 (Starter Project) first to clone the repo,[/]");
        AnsiConsole.MarkupLine("[yellow]or enter the clone directory when prompted.[/]");
        path = AnsiConsole.Prompt(new TextPrompt<string>("Enter path to project folder or to FactoryGame.uproject (or press Enter to cancel):")
            .AllowEmpty()).Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            AnsiConsole.MarkupLine($"[{SmehTheme.FicsitOrange}]Cancelled.[/]");
            return null;
        }

        var projectDir = Path.GetFullPath(path);
        if (File.Exists(projectDir) && string.Equals(Path.GetFileName(projectDir), AppDefaults.StarterProjectFileName, StringComparison.OrdinalIgnoreCase))
        {
            projectDir = Path.GetDirectoryName(projectDir)!;
        }
        if (!SmehState.HasStarterProject(projectDir))
        {
            AnsiConsole.MarkupLine("[red]FactoryGame.uproject not found at that path.[/]");
            return null;
        }

        SmehState.SetLastClonePath(projectDir);
        return projectDir;
    }

    public static string? ResolveCssUnrealEnginePath(CssUnrealEngineOptions options)
    {
        var detectedPath = SmehState.FindCssUnrealEnginePath(options.EffectiveInstallPath);
        if (detectedPath != null)
        {
            options.InstallPath = detectedPath;
            return detectedPath;
        }

        AnsiConsole.MarkupLine("[yellow]CSS Unreal Engine installation could not be located.[/]");
        var path = AnsiConsole.Prompt(new TextPrompt<string>("Enter path to CSS Unreal Engine installation (or press Enter to cancel):")
            .AllowEmpty()).Trim();
        if (path.Length == 0)
        {
            AnsiConsole.MarkupLine($"[{SmehTheme.FicsitOrange}]Cancelled.[/]");
            return null;
        }
        if (!SmehState.IsCssUnrealEngineAtPath(path))
        {
            AnsiConsole.MarkupLineInterpolated($"[red]No valid CSS Unreal Engine build found at {Markup.Escape(path)}.[/]");
            return null;
        }

        options.InstallPath = Path.GetFullPath(path);
        return options.InstallPath;
    }
}
