using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace WinUtilsPlus.Core.Converting.Office;

/// <summary>Runs Word, Excel or PowerPoint out of sight, and closes only what it started.</summary>
/// <param name="name">Such as "Word".</param>
/// <param name="process">The name of its process.</param>
/// <param name="window">The kind of window it shows files in.</param>
/// <param name="list">The property that holds its open files.</param>
[SupportedOSPlatform("windows")]
internal sealed partial class OfficeApp(string name, string process, string window, Func<dynamic, dynamic> list)
{
    private const int NoMacros = 3;
    private const uint CloseWindow = 0x0010;
    private static readonly TimeSpan TimeToClose = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan TimeToNextFile = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan TimeBetweenLooks = TimeSpan.FromSeconds(1);

    /// <summary>The kinds of window Office asks questions in.</summary>
    private static readonly string[] Questions = ["NUIDialog", "#32770"];

    private readonly Lock _gate = new();
    private readonly BlockingCollection<Request> _requests = [];
    private readonly Lazy<bool> _isInstalled = new(() => Type.GetTypeFromProgID($"{name}.Application") is not null);
    private bool _isOpen;

    public bool IsInstalled => _isInstalled.Value;

    /// <summary>
    /// Hands the program over, and waits until the work is done. Starting it takes seconds, so it stays open for the
    /// next file and closes when none comes. Everything happens on a thread of its own, as Office expects.
    /// </summary>
    /// <exception cref="JobException">Office is missing, or it can't handle the file.</exception>
    public void Use(Action<dynamic> work, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        Request request = new(work, cancel);
        lock (_gate)
        {
            _requests.Add(request);
            if (!_isOpen)
            {
                _isOpen = true;
                Thread thread = new(Work) { IsBackground = true, Name = name };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
            }
        }

        request.Done.Task.Wait(CancellationToken.None);
        if (request.Error is ExceptionDispatchInfo error)
        {
            // Stopping the program is how a job is cancelled, so that looks like an error too.
            cancel.ThrowIfCancellationRequested();
            if (error.SourceException is COMException or InvalidCastException)
            {
                throw new JobException(JobProblem.OfficeFailed, error.SourceException);
            }

            error.Throw();
        }
    }

    private void Work()
    {
        // Excel mixes up numbers when this differs from the language Office is in.
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        _ = CoRegisterMessageFilter(new PatientCaller(), out _);
        Session? session = null;
        while (true)
        {
            if (!_requests.TryTake(out Request? request, TimeToNextFile))
            {
                Close(session);
                session = null;
                lock (_gate)
                {
                    if (_requests.Count == 0)
                    {
                        _isOpen = false;
                        return;
                    }
                }

                continue;
            }

            try
            {
                session ??= Open();
                using CancellationTokenRegistration stop = request.Cancel.Register(() => Stop(session.Ours));
                using Timer look = new(_ => Decline(session.Ours), null, TimeBetweenLooks, TimeBetweenLooks);
                request.Work(session.App);
            }
            catch (Exception error)
            {
                // It may be stuck or gone, so the next file gets a fresh one.
                request.Error = ExceptionDispatchInfo.Capture(error);
                Close(session);
                session = null;
            }

            request.Done.SetResult();
        }
    }

    private Session Open()
    {
        Type type = Type.GetTypeFromProgID($"{name}.Application") ?? throw new JobException(JobProblem.NeedsOffice);
        HashSet<int> before = [.. Process.GetProcessesByName(process).Select(running => running.Id)];
        dynamic app;
        try
        {
            app = Activator.CreateInstance(type)!;
        }
        catch (COMException error)
        {
            throw new JobException(JobProblem.NeedsOffice, error);
        }

        // PowerPoint shares one process with whatever the person has open. That one is never closed.
        Process[] started = [.. Process.GetProcessesByName(process).Where(running => !before.Contains(running.Id))];
        Session session = new(app, started.Length == 1 ? started[0] : null, (int)app.AutomationSecurity, app.DisplayAlerts);
        session.WhenAppCloses = (_, _) => Stop(session.Ours);
        AppDomain.CurrentDomain.ProcessExit += session.WhenAppCloses;
        app.AutomationSecurity = NoMacros;
        return session;
    }

    private void Close(Session? session)
    {
        if (session is null)
        {
            return;
        }

        AppDomain.CurrentDomain.ProcessExit -= session.WhenAppCloses;
        dynamic app = session.App;
        Process? ours = session.Ours;
        try
        {
            app.AutomationSecurity = session.Macros;
            app.DisplayAlerts = session.Alerts;
            if (ours is not null)
            {
                // Windows can open a file the person double-clicks in this hidden program. Show it instead of closing it.
                if ((int)list(app).Count == 0)
                {
                    app.Quit();
                }
                else
                {
                    app.Visible = true;
                    ours = null;
                }
            }
        }
        catch (COMException)
        {
            // It is gone already, or stuck, and then it is stopped below.
        }

        Marshal.FinalReleaseComObject(app);
        if (ours is not null)
        {
            _ = Task.Run(() =>
            {
                // It stays open until nothing here refers to its files any more.
                GC.Collect();
                GC.WaitForPendingFinalizers();
                if (!ours.WaitForExit(TimeToClose))
                {
                    Stop(ours);
                }
            });
        }
    }

    private void Stop(Process? ours)
    {
        if (ours is null || ShowsFiles(ours.Id))
        {
            return;
        }

        try
        {
            ours.Kill();
        }
        catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // It closed by itself.
        }
    }

    /// <summary>
    /// Some questions come up even with alerts off, such as whether a file may fetch data from elsewhere. Nobody can
    /// see them, so Office would wait forever. Closing one means no.
    /// </summary>
    private void Decline(Process? ours)
    {
        if (ours is null || ShowsFiles(ours.Id))
        {
            return;
        }

        foreach (string kind in Questions)
        {
            for (nint found = FindWindowEx(0, 0, kind, null); found != 0; found = FindWindowEx(0, found, kind, null))
            {
                _ = GetWindowThreadProcessId(found, out int owner);
                if (owner == ours.Id && IsWindowVisible(found) != 0)
                {
                    _ = PostMessage(found, CloseWindow, 0, 0);
                }
            }
        }
    }

    /// <summary>Whether the person can see it, which means that they are using it.</summary>
    private bool ShowsFiles(int id)
    {
        for (nint found = FindWindowEx(0, 0, window, null); found != 0; found = FindWindowEx(0, found, window, null))
        {
            _ = GetWindowThreadProcessId(found, out int owner);
            if (owner == id && IsWindowVisible(found) != 0)
            {
                return true;
            }
        }

        return false;
    }

    [DllImport("ole32.dll")]
    private static extern int CoRegisterMessageFilter(IMessageFilter? filter, out IMessageFilter? before);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowEx(nint parent, nint after, string? kind, string? title);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out int process);

    [LibraryImport("user32.dll")]
    private static partial int IsWindowVisible(nint window);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    private static partial int PostMessage(nint window, uint message, nint first, nint second);

    private sealed class Request(Action<dynamic> work, CancellationToken cancel)
    {
        public Action<dynamic> Work { get; } = work;

        public CancellationToken Cancel { get; } = cancel;

        public TaskCompletionSource Done { get; } = new();

        public ExceptionDispatchInfo? Error { get; set; }
    }

    /// <param name="Ours">The process, unless the person had it open already.</param>
    /// <param name="Macros">This and the alerts are put back at the end.</param>
    private sealed record Session(dynamic App, Process? Ours, int Macros, dynamic Alerts)
    {
        public EventHandler? WhenAppCloses { get; set; }
    }

    [ComImport]
    [Guid("00000016-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMessageFilter
    {
        [PreserveSig]
        int HandleInComingCall(int type, nint task, int time, nint info);

        [PreserveSig]
        int RetryRejectedCall(nint task, int time, int type);

        [PreserveSig]
        int MessagePending(nint task, int time, int type);
    }

    /// <summary>Office turns calls away while it is busy. This tries again for a while.</summary>
    private sealed class PatientCaller : IMessageFilter
    {
        private const int WaitInMilliseconds = 150;
        private const int LongestInMilliseconds = 60_000;

        public int HandleInComingCall(int type, nint task, int time, nint info)
        {
            return 0;
        }

        public int RetryRejectedCall(nint task, int time, int type)
        {
            return time < LongestInMilliseconds ? WaitInMilliseconds : -1;
        }

        public int MessagePending(nint task, int time, int type)
        {
            return 2;
        }
    }
}
