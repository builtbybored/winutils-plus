namespace WinUtilsPlus.Core.Converting;

/// <summary>A folder for files in between, which is gone afterwards.</summary>
internal static class WorkFolder
{
    private const int Tries = 10;
    private const int WaitInMilliseconds = 200;

    public static void Use(Action<string> work)
    {
        string folder = Path.Combine(Path.GetTempPath(), $"winutils-plus-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            work(folder);
        }
        finally
        {
            Remove(folder);
        }
    }

    private static void Remove(string folder)
    {
        for (int i = 0; i < Tries; i++)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // A program that was just stopped can hold on to its files a moment longer.
                Thread.Sleep(WaitInMilliseconds);
            }
        }
    }
}
