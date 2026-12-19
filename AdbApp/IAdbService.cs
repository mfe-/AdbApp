namespace AdbApp.Maui;

public interface IAdbService
{
    // Returns the exit code, or null if output was stopped.
    Task<int?> GetAdbOutputAsync(string param, Action<string>? callback = null);

    void StopAdbOutputAsync();
}
