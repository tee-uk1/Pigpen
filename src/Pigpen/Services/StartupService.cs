using Windows.ApplicationModel;

namespace Pigpen.Services;

public enum StartupState { Unavailable, Off, On, DisabledByUser, DisabledByPolicy }

/// <summary>
/// "Start with Windows" via the MSIX startupTask declared in Package.appxmanifest (TaskId "PigpenStartup").
/// Unpackaged dev builds report <see cref="StartupState.Unavailable"/>: no registry Run key, ever.
/// </summary>
public static class StartupService
{
    public const string TaskId = "PigpenStartup";

    public static async Task<StartupState> GetStateAsync()
    {
        if (!AppPaths.IsPackaged) return StartupState.Unavailable;
        try
        {
            var task = await StartupTask.GetAsync(TaskId);
            return Map(task.State);
        }
        catch (Exception)
        {
            return StartupState.Unavailable;
        }
    }

    public static async Task<StartupState> SetEnabledAsync(bool enabled)
    {
        if (!AppPaths.IsPackaged) return StartupState.Unavailable;
        try
        {
            var task = await StartupTask.GetAsync(TaskId);
            if (enabled)
                return Map(await task.RequestEnableAsync());
            task.Disable();
            return Map(task.State);
        }
        catch (Exception)
        {
            return StartupState.Unavailable;
        }
    }

    private static StartupState Map(StartupTaskState state) => state switch
    {
        StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy => StartupState.On,
        StartupTaskState.DisabledByUser => StartupState.DisabledByUser,
        StartupTaskState.DisabledByPolicy => StartupState.DisabledByPolicy,
        _ => StartupState.Off,
    };
}
