using System.Text.RegularExpressions;
using Spectre.Console;
using SMEH;
using SMEH.Helpers;

namespace SMEH.Services;

/// <summary>Builds the FactoryEditor (Development Editor, Win64) via the CSS Unreal Engine Build.bat</summary>
public class BuildEditorService
{
    private readonly CssUnrealEngineOptions _cssUnrealEngineOptions;
    private readonly WwiseCliOptions _wwiseCliOptions;
    private readonly ProcessRunner _processRunner;

    public BuildEditorService(CssUnrealEngineOptions cssUnrealEngineOptions, WwiseCliOptions wwiseCliOptions, ProcessRunner processRunner)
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

        var cssPath = ProjectPathHelper.ResolveCssUnrealEnginePath(_cssUnrealEngineOptions);
        if (cssPath == null)
        {
            return false;
        }

        var buildBat = SmehState.GetCssUnrealEngineBuildScriptPath(cssPath);
        var batchDir = Path.GetDirectoryName(buildBat);
        var fullUprojectPath = Path.Combine(projectDir, AppDefaults.StarterProjectFileName);
        var args = $"FactoryEditor Win64 Development -Project=\"{fullUprojectPath}\" -WaitMutex -FromMsBuild";
        AnsiConsole.MarkupLine($"[{SmehTheme.FicsitOrange}]Building FactoryEditor (Development Editor, Win64)...[/]");
        AnsiConsole.MarkupLineInterpolated($"[dim]Project: {Markup.Escape(fullUprojectPath)}[/]");
        var result = await _processRunner.RunWithProgressAsync(buildBat, args, batchDir, waitForExit: true, progressParser: ParseBuildProgress, progressTaskName: "FactoryEditor");
        if (result.ExitCode != 0)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Build failed (exit code {result.ExitCode}).[/]");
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
        AnsiConsole.MarkupLine("[green]Build completed successfully.[/]");
        return true;
    }

    /// <summary>Parses Unreal Build Tool progress from lines like "Building 319 action(s) started" and "[5/319] Compile ...".</summary>
    private static (int current, int total)? ParseBuildProgress(string line)
    {
        var buildingMatch = Regex.Match(line, @"Building\s+(\d+)\s+action");
        if (buildingMatch.Success)
        {
            return (0, int.Parse(buildingMatch.Groups[1].Value));
        }

        var stepMatch = Regex.Match(line, @"\[(\d+)/(\d+)\]");
        if (stepMatch.Success)
        {
            return (int.Parse(stepMatch.Groups[1].Value), int.Parse(stepMatch.Groups[2].Value));
        }

        return null;
    }
}
