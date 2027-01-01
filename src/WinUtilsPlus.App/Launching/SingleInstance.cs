using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace WinUtilsPlus.App.Launching;

/// <summary>Keeps one window open for each user, and hands it the files that later starts bring.</summary>
internal static partial class SingleInstance
{
    private const string Name = "WinUtilsPlus.App";
    private const int AnyProgram = -1;
    private const int PatienceInMilliseconds = 10_000;

    private static Mutex? _mutex;

    public static bool TryBeFirst()
    {
        _mutex = new Mutex(initiallyOwned: false, $@"Local\{Name}", out bool isFirst);
        return isFirst;
    }

    /// <returns>False when the other window doesn't answer, such as while it closes.</returns>
    public static bool Send(string[] arguments)
    {
        try
        {
            // Windows lets only the program in use bring a window to the front, so pass that right on.
            _ = AllowSetForegroundWindow(AnyProgram);
            using NamedPipeClientStream pipe = new(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(PatienceInMilliseconds);
            JsonSerializer.Serialize(pipe, arguments);
            return true;
        }
        catch (Exception error) when (error is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Waits for later starts until the app closes. Calls back on a background thread.</summary>
    public static void Listen(Action<string[]> received)
    {
        _ = Task.Run(async () =>
        {
            while (true)
            {
                try
                {
                    using NamedPipeServerStream pipe = new(
                        PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
                    await pipe.WaitForConnectionAsync();
                    if (await JsonSerializer.DeserializeAsync<string[]>(pipe) is string[] arguments)
                    {
                        received(arguments);
                    }
                }
                catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
                {
                    // One start that went wrong must not stop the next ones. The pause keeps this from spinning.
                    await Task.Delay(100);
                }
            }
        });
    }

    public static void BringToFront(nint window)
    {
        _ = SetForegroundWindow(window);
    }

    // Pipes are shared by everyone on the PC, so each sign-in needs its own.
    private static string PipeName => $"{Name}.{Environment.UserName}.{System.Diagnostics.Process.GetCurrentProcess().SessionId}";

    [LibraryImport("user32.dll")]
    private static partial int AllowSetForegroundWindow(int process);

    [LibraryImport("user32.dll")]
    private static partial int SetForegroundWindow(nint window);
}
