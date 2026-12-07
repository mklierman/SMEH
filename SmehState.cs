using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;
using Spectre.Console;

namespace SMEH;

/// <summary>Tracks paths for the current app run and detects installed steps.</summary>
public static class SmehState
{
    /// <summary>When true, run-all flow is active; services should skip interactive prompts and use pre-set paths.</summary>
    public static bool RunAllUnattended { get; set; }

    /// <summary>Folder containing the UE installer files (Manual path), set during run-all so we can offer to delete at the end without asking for path.</summary>
    public static string? LastUnrealEngineInstallerFolder { get; set; }

    /// <summary>Step numbers: 1=VS 2022, 2=Clang, 3=CSS Unreal Engine, 4=Starter Project, 5=Wwise.</summary>
    public const int StepVisualStudio = 1;
    public const int StepClang = 2;
    public const int StepCssUnrealEngine = 3;
    public const int StepStarterProject = 4;
    public const int StepWwise = 5;

    private static string? LastClonePath { get; set; }

    private static string LegacyStateDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SMEH");

    private static string LegacyLastClonePathFile => Path.Combine(LegacyStateDir, "last-clone-path.txt");

    public static void ClearLegacyPersistedState()
    {
        try
        {
            if (File.Exists(LegacyLastClonePathFile))
            {
                File.Delete(LegacyLastClonePathFile);
            }

            if (Directory.Exists(LegacyStateDir) && !Directory.EnumerateFileSystemEntries(LegacyStateDir).Any())
            {
                Directory.Delete(LegacyStateDir);
            }
        }
        catch
        {

        }
    }

    public static void SetLastClonePath(string cloneDirectory)
    {
        LastClonePath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(cloneDirectory));
    }

    public static string? GetLastClonePath()
    {
        var path = LastClonePath?.Trim();
        return string.IsNullOrEmpty(path) ? null : path;
    }

    /// <summary>Returns true if the given step is detected as installed.</summary>
    public static bool IsStepCompleted(int step, string? starterProjectPath = null, string? cssUnrealEnginePath = null)
    {
        try
        {
            return step switch
            {
                StepVisualStudio => IsVisualStudio2022Installed(),
                StepClang => IsClangToolchainInstalled(),
                StepCssUnrealEngine => FindCssUnrealEnginePath(cssUnrealEnginePath) != null,
                StepStarterProject => HasStarterProject(starterProjectPath ?? GetLastClonePath()),
                StepWwise => IsWwiseIntegrated(starterProjectPath ?? GetLastClonePath()),
                _ => false
            };
        }
        catch
        {
            return false;
        }
    }

    public static bool TryGetVisualStudio2022InstallPath(out string? installationPath)
    {
        installationPath = null;
        var vswhere = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "Microsoft Visual Studio", "Installer", "vswhere.exe");
        if (!File.Exists(vswhere))
        {
            return false;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = vswhere,
                Arguments = "-latest -version [17.0,18.0) -products * -property installationPath",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            });
            if (process == null)
            {
                return false;
            }

            var path = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit(5000);
            if (process.ExitCode != 0 || string.IsNullOrEmpty(path))
            {
                return false;
            }

            if (!Directory.Exists(path))
            {
                return false;
            }

            installationPath = path;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsVisualStudio2022Installed() => TryGetVisualStudio2022InstallPath(out _);

    private static bool IsClangToolchainInstalled()
    {
        var root = Environment.GetEnvironmentVariable("LINUX_MULTIARCH_ROOT");
        if (!string.IsNullOrWhiteSpace(root) && Directory.Exists(root) && HasValidClangToolchainAt(root))
        {
            return true;
        }

        var defaultPath = Path.Combine(AppDefaults.ClangToolchainsPath, AppDefaults.ClangToolchainSubdir);
        if (Directory.Exists(defaultPath) && HasValidClangToolchainAt(defaultPath))
        {
            return true;
        }

        if (!Directory.Exists(AppDefaults.ClangToolchainsPath))
        {
            return false;
        }

        foreach (var subDir in Directory.EnumerateDirectories(AppDefaults.ClangToolchainsPath))
        {
            if (Path.GetFileName(subDir).StartsWith("v25_clang-", StringComparison.OrdinalIgnoreCase) && HasValidClangToolchainAt(subDir))
            {
                return true;
            }
        }
        return false;
    }

    private static bool HasValidClangToolchainAt(string root)
    {
        var multiArch = Path.Combine(root, "x86_64-unknown-linux-gnu");
        if (Directory.Exists(multiArch))
        {
            return true;
        }

        var clang = Path.Combine(root, "bin", "clang++.exe");
        return File.Exists(clang);
    }

    private const string UnrealBuildsRegPath = @"Software\Epic Games\Unreal Engine\Builds";

    internal static string? FindCssUnrealEnginePath(string? configPath = null)
    {
        configPath = configPath?.Trim();
        if (IsCssUnrealEngineAtPath(configPath))
        {
            return Path.GetFullPath(configPath!);
        }

        foreach (var path in GetUnrealEnginePathsFromRegistry().Append(AppDefaults.CssUnrealEngineInstallPath))
        {
            if (IsCssUnrealEngineAtPath(path))
            {
                return Path.GetFullPath(path);
            }
        }

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        foreach (var baseDir in new[] { programFiles, programFilesX86 })
        {
            var epicDir = Path.Combine(baseDir, "Epic Games");
            if (!Directory.Exists(epicDir))
            {
                continue;
            }

            foreach (var dir in Directory.EnumerateDirectories(epicDir))
            {
                if (IsCssUnrealEngineAtPath(dir))
                {
                    return dir;
                }
            }
        }
        return null;
    }

    internal static bool IsCssUnrealEngineAtPath(string? dir)
    {
        if (string.IsNullOrEmpty(dir) || !File.Exists(GetCssUnrealEngineBuildScriptPath(dir)))
        {
            return false;
        }

        // The CSS installer records its branch in Build.version, even before registration.
        try
        {
            var versionInfo = File.ReadAllText(Path.Combine(dir, "Engine", "Build", "Build.version"));
            using var version = JsonDocument.Parse(versionInfo);
            return version.RootElement.ValueKind == JsonValueKind.Object
                && version.RootElement.TryGetProperty("BranchName", out var branch)
                && branch.ValueKind == JsonValueKind.String
                && branch.GetString()?.EndsWith("-CSS", StringComparison.OrdinalIgnoreCase) == true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    internal static string GetCssUnrealEngineBuildScriptPath(string installPath) =>
        Path.Combine(installPath, "Engine", "Build", "BatchFiles", "Build.bat");

    private static IEnumerable<string> GetUnrealEnginePathsFromRegistry()
    {
        if (!OperatingSystem.IsWindows())
        {
            return [];
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(UnrealBuildsRegPath);
            if (key == null)
            {
                return [];
            }

            var cssBuilds = new List<(Version Version, string Path)>();
            foreach (var name in key.GetValueNames().Concat(key.GetSubKeyNames()).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!name.EndsWith("CSS", StringComparison.OrdinalIgnoreCase)
                    || !Version.TryParse(name[..^3].TrimEnd('-', ' '), out var version))
                {
                    continue;
                }

                var path = key.GetValue(name) as string;
                if (string.IsNullOrWhiteSpace(path))
                {
                    using var subKey = key.OpenSubKey(name);
                    path = subKey?.GetValue(null) as string;
                }

                if (!string.IsNullOrWhiteSpace(path))
                {
                    cssBuilds.Add((version, path.Trim()));
                }
            }

            return cssBuilds.OrderByDescending(build => build.Version).Select(build => build.Path).ToArray();
        }
        catch
        {
            return [];
        }
    }

    internal static bool HasStarterProject(string? projectDir) =>
        !string.IsNullOrWhiteSpace(projectDir) && File.Exists(Path.Combine(projectDir, AppDefaults.StarterProjectFileName));

    private static bool IsWwiseIntegrated(string? projectDir)
    {
        if (string.IsNullOrEmpty(projectDir) || !Directory.Exists(projectDir))
        {
            return false;
        }

        var wwisePlugin = Path.Combine(projectDir, "Plugins", "Wwise");
        return Directory.Exists(wwisePlugin);
    }

    /// <summary>Returns the first required step that is not detected as installed, or null if all are done.</summary>
    public static int? GetFirstMissingStep(IReadOnlyList<int> requiredSteps, string? starterProjectPath = null, string? cssUnrealEnginePath = null)
    {
        foreach (var step in requiredSteps)
        {
            if (!IsStepCompleted(step, starterProjectPath, cssUnrealEnginePath))
            {
                return step;
            }
        }

        return null;
    }

    public static string GetStepName(int step) => step switch
    {
        StepVisualStudio => "1. Visual Studio 2022",
        StepClang => "2. Clang",
        StepCssUnrealEngine => "3. CSS Unreal Engine",
        StepStarterProject => "4. Starter Project",
        StepWwise => "5. Wwise",
        _ => $"Step {step}"
    };

    /// <summary>Returns true if all required steps are detected as installed; otherwise prints a message and returns false.</summary>
    public static bool EnsureStepsCompleted(IReadOnlyList<int> requiredSteps, string? starterProjectPath = null, string? cssUnrealEnginePath = null)
    {
        var missing = GetFirstMissingStep(requiredSteps, starterProjectPath, cssUnrealEnginePath);
        if (missing == null)
        {
            return true;
        }

        AnsiConsole.MarkupLineInterpolated($"[yellow]Please complete the previous step first: {GetStepName(missing.Value)}[/]");
        return false;
    }

}
