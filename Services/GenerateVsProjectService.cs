using Spectre.Console;
using SMEH;
using SMEH.Helpers;

namespace SMEH.Services;

/// <summary>Generates Visual Studio project files for the starter project through the CSS engine build script.</summary>
public class GenerateVsProjectService
{
    private readonly CssUnrealEngineOptions _cssUnrealEngineOptions;
    private readonly WwiseCliOptions _wwiseCliOptions;
    private readonly ProcessRunner _processRunner;

    public GenerateVsProjectService(CssUnrealEngineOptions cssUnrealEngineOptions, WwiseCliOptions wwiseCliOptions, ProcessRunner processRunner)
    {
        _cssUnrealEngineOptions = cssUnrealEngineOptions;
        _wwiseCliOptions = wwiseCliOptions;
        _processRunner = processRunner;
    }

    public async Task<bool> RunAsync()
    {
        var projectDir = ProjectPathHelper.ResolveStarterProjectPath(_wwiseCliOptions);
        if (string.IsNullOrEmpty(projectDir))
        {
            return false;
        }

        if (!SmehState.EnsureStepsCompleted([SmehState.StepVisualStudio, SmehState.StepClang]))
        {
            return false;
        }

        var cssPath = ProjectPathHelper.ResolveCssUnrealEnginePath(_cssUnrealEngineOptions);
        if (cssPath == null)
        {
            return false;
        }

        var buildBat = SmehState.GetCssUnrealEngineBuildScriptPath(cssPath);
        var fullUprojectPath = Path.Combine(projectDir, AppDefaults.StarterProjectFileName);
        var args = $"-projectfiles -project=\"{fullUprojectPath}\" -game -rocket -progress";
        AnsiConsole.MarkupLine($"[{SmehTheme.FicsitOrange}]Generating Visual Studio project files...[/]");
        AnsiConsole.MarkupLineInterpolated($"[dim]{Markup.Escape(fullUprojectPath)}[/]");
        var result = await _processRunner.RunWithConsoleOutputAsync(buildBat, args, Path.GetDirectoryName(buildBat), waitForExit: true);
        if (result.ExitCode != 0)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]UnrealBuildTool failed (exit code {result.ExitCode}).[/]");
            if (!string.IsNullOrEmpty(result.StdError))
            {
                AnsiConsole.WriteLine(result.StdError);
            }

            if (!string.IsNullOrEmpty(result.StdOut))
            {
                AnsiConsole.WriteLine(result.StdOut);
            }

            return false;
        }
        AnsiConsole.MarkupLine("[green]Visual Studio project files generated successfully.[/]");
        AnsiConsole.MarkupLineInterpolated($"[dim]Solution and projects are in: {Markup.Escape(projectDir)}[/]");
        return true;
    }
}
