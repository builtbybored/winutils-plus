namespace WinUtilsPlus.Core.Compressing;

/// <summary>How hard to compress. Quality goes down first, and the number of pixels only after that.</summary>
internal readonly record struct Strength(int Step)
{
    public const int Strongest = 40;

    private const int LastQualityStep = 12;

    /// <summary>From 90 down to 42.</summary>
    public uint Quality => 90 - (4 * (uint)Math.Min(Step, LastQualityStep));

    /// <summary>For formats with a fixed list of colors: from 256 down to 32, then 64 once there are fewer pixels.</summary>
    public uint Colors => Step > LastQualityStep ? 64 : 256u >> (Step / 4);

    /// <summary>How wide and high the picture stays, from 1 down to about a twentieth.</summary>
    public double Scale => Math.Pow(0.9, Math.Max(0, Step - LastQualityStep));
}

/// <summary>Finds the gentlest strength that gets a file under a size.</summary>
internal static class SizeSearch
{
    public static void Write(long largest, Action<Strength, Stream> compress, Stream result, CancellationToken cancel)
    {
        MemoryStream? best = null;
        int low = 0;
        int high = Strength.Strongest;
        while (low <= high)
        {
            cancel.ThrowIfCancellationRequested();
            int step = (low + high) / 2;
            MemoryStream attempt = new();
            compress(new Strength(step), attempt);
            if (attempt.Length <= largest)
            {
                best = attempt;
                high = step - 1;
            }
            else
            {
                low = step + 1;
            }
        }

        if (best is null)
        {
            throw new JobException(JobProblem.CannotReachSize);
        }

        best.WriteTo(result);
    }
}
