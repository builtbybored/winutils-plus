using System.Diagnostics;
using WinUtilsPlus.App.Launching;

namespace WinUtilsPlus.App;

public static class Program
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    [STAThread]
    public static void Main(string[] arguments)
    {
        // The right-click menu starts the app once for each file. The first start does the work for all of them.
        // If that one is just closing, this one takes over.
        Stopwatch waited = Stopwatch.StartNew();
        while (!SingleInstance.TryBeFirst() && waited.Elapsed < Patience)
        {
            if (SingleInstance.Send(arguments))
            {
                return;
            }
        }

        XamlGeneratedProgram.XamlGeneratedMain();
    }
}
