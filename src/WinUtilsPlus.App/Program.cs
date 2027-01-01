using WinUtilsPlus.App.Launching;

namespace WinUtilsPlus.App;

public static class Program
{
    [STAThread]
    public static void Main(string[] arguments)
    {
        // The right-click menu starts the app once for each file. Only the first start opens a window.
        if (SingleInstance.TryBeFirst() || !SingleInstance.Send(arguments))
        {
            XamlGeneratedProgram.XamlGeneratedMain();
        }
    }
}
