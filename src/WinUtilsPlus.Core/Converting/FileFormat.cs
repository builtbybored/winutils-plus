namespace WinUtilsPlus.Core.Converting;

public enum FormatGroup
{
    Pictures,
    Documents,
    Editing,
    Games,
}

/// <summary>A kind of file the app can read or write.</summary>
/// <param name="Id">Also the key for its longer name in the app's words.</param>
/// <param name="Name">What people call it, such as "JPG".</param>
/// <param name="Extensions">The first one is used for new files.</param>
public sealed record FileFormat(string Id, string Name, FormatGroup Group, params string[] Extensions)
{
    public string Extension => Extensions[0];

    public bool Equals(FileFormat? other)
    {
        return Id == other?.Id;
    }

    public override int GetHashCode()
    {
        return Id.GetHashCode(StringComparison.Ordinal);
    }

    public override string ToString()
    {
        return Name;
    }
}
