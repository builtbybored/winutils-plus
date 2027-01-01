using System.Runtime.Versioning;

namespace WinUtilsPlus.Core.Converting.Office;

/// <summary>Converts with the Microsoft Office that is on this PC.</summary>
public abstract class OfficeConverter : Converter
{
    private protected const int Yes = -1;
    private protected const int No = 0;

    /// <summary>Given for files without one too, so Office reports a problem instead of asking.</summary>
    private protected const string NotThePassword = "WinUtils Plus";

    public override bool IsAvailable => OperatingSystem.IsWindows() && App.IsInstalled;

    [SupportedOSPlatform("windows")]
    private protected abstract OfficeApp App { get; }

    public override bool CanFollow(Converter before)
    {
        // Every pass through Office moves things around, so it only takes files as people made them.
        return false;
    }

    internal override JobNote Convert(string source, FileFormat from, FileFormat to, Stream result, CancellationToken cancel)
    {
        WorkFolder.Use(folder =>
        {
            using FileStream made = File.OpenRead(Make(source, from, to, folder, cancel)[0].Path);
            made.CopyTo(result);
        });
        return JobNote.None;
    }

    internal override IReadOnlyList<ResultPart> ConvertToParts(string source, FileFormat from, FileFormat to, string folder, CancellationToken cancel)
    {
        return Make(source, from, to, folder, cancel);
    }

    /// <summary>Opens the copy and saves it in the folder.</summary>
    [SupportedOSPlatform("windows")]
    private protected abstract IReadOnlyList<ResultPart> Save(dynamic app, string copy, FileFormat from, FileFormat to, string folder);

    private protected virtual string MakeCopy(string source, FileFormat from, string folder)
    {
        return SafeCopy.Make(source, from, folder);
    }

    private IReadOnlyList<ResultPart> Make(string source, FileFormat from, FileFormat to, string folder, CancellationToken cancel)
    {
        if (!OperatingSystem.IsWindows() || !App.IsInstalled)
        {
            throw new JobException(JobProblem.NeedsOffice);
        }

        string copy = MakeCopy(source, from, folder);
        IReadOnlyList<ResultPart> parts = [];
        App.Use(app => parts = Save(app, copy, from, to, folder), cancel);
        return parts.Count > 0 ? parts : throw new JobException(JobProblem.OfficeFailed);
    }
}
