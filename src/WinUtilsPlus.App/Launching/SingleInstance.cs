using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace WinUtilsPlus.App.Launching;

/// <summary>Keeps one window open for each user, and hands it the files that later starts bring.</summary>
internal static partial class SingleInstance
{
    private const string Name = "WinUtilsPlus.App";
    private const int AnyProgram = -1;
    private const int PatienceInMilliseconds = 1_000;
    private const int Received = 1;

    private static Mutex? _mutex;
    private static CancellationTokenSource? _stop;
    private static Task _listening = Task.CompletedTask;

    public static bool TryBeFirst()
    {
        Mutex mutex = new(initiallyOwned: false, $@"Local\{Name}", out bool isFirst);
        if (isFirst)
        {
            _mutex = mutex;
        }
        else
        {
            // Holding on to it would keep every later start from being the first.
            mutex.Dispose();
        }

        return isFirst;
    }

    /// <summary>Lets the next start be the first. Call this last.</summary>
    public static void Release()
    {
        _mutex?.Dispose();
        _mutex = null;
    }

    /// <returns>False when the other one doesn't answer, such as while it closes.</returns>
    public static bool Send(string[] arguments)
    {
        try
        {
            // Windows lets only the program in use bring a window to the front, so pass that right on.
            _ = AllowSetForegroundWindow(AnyProgram);
            using NamedPipeClientStream pipe = new(".", PipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            pipe.Connect(PatienceInMilliseconds);
            using StreamWriter writer = new(pipe, leaveOpen: true);
            writer.WriteLine(JsonSerializer.Serialize(arguments));
            writer.Flush();
            return pipe.ReadByte() == Received;
        }
        catch (Exception error) when (error is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Waits for later starts. Calls back on a background thread.</summary>
    public static void Listen(Action<string[]> received)
    {
        _stop = new CancellationTokenSource();
        CancellationToken stop = _stop.Token;
        _listening = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    using NamedPipeServerStream pipe = new(
                        PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
                    await pipe.WaitForConnectionAsync(stop);
                    using StreamReader reader = new(pipe, leaveOpen: true);
                    if (await reader.ReadLineAsync(CancellationToken.None) is string line
                        && JsonSerializer.Deserialize<string[]>(line) is string[] arguments)
                    {
                        received(arguments);
                        pipe.WriteByte(Received);
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
                {
                    // One start that went wrong must not stop the next ones. The pause keeps this from spinning.
                    await Task.Delay(100, CancellationToken.None);
                }
            }
        });
    }

    /// <summary>Takes in a start that is already talking, and then no more.</summary>
    public static async Task StopListeningAsync()
    {
        _stop?.Cancel();
        await _listening;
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
