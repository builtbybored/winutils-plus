using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using WinUtilsPlus.Core.Pdf;

namespace WinUtilsPlus.App.Controls;

/// <summary>A page in the grid, with its small picture while it is on screen.</summary>
public sealed partial class PdfPageItem(PdfPage page, string file) : INotifyPropertyChanged
{
    private const int SmallestPicture = 340;
    private const int LargestPicture = 1600;
    private const double Shape = 1.45;

    private object? _place;
    private int _number;

    public event PropertyChangedEventHandler? PropertyChanged;

    public PdfPage Page { get; private set; } = page;

    public string File { get; } = file;

    public ImageSource? Picture { get; private set; }

    public int Number
    {
        get => _number;
        set
        {
            if (_number != value)
            {
                _number = value;
                Raise();
            }
        }
    }

    public double Width
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Raise();
                if (_place is not null)
                {
                    _ = DrawAsync();
                }
            }
        }
    } = 156;

    public double Height => Width * Shape;

    public string Name => Text.Format("PageName", Number, File);

    public void Change(PdfPage page)
    {
        Page = page;
        _ = DrawAsync();
    }

    /// <param name="place">The slot in the grid that shows this page.</param>
    public void Enter(object place)
    {
        bool isNew = _place is null;
        _place = place;
        if (isNew)
        {
            _ = DrawAsync();
        }
    }

    /// <summary>A page that moves gets its new slot before it leaves the old one, so only the current slot counts.</summary>
    public void Leave(object place)
    {
        if (_place == place)
        {
            Leave();
        }
    }

    /// <summary>Lets go of the picture, so a PDF with a thousand pages doesn't fill the memory.</summary>
    public void Leave()
    {
        _place = null;
        Picture = null;
        Raise();
    }

    /// <summary>Screen readers use this as the name of the page.</summary>
    public override string ToString()
    {
        return Name;
    }

    private async Task DrawAsync()
    {
        PdfPage page = Page;

        // Twice as many dots as the tile is high stays sharp on a scaled screen.
        int side = (int)Math.Clamp(Height * 2, SmallestPicture, LargestPicture);
        try
        {
            PdfPicture? drawn = await Task.Run(() => _place is not null && Page == page ? PdfDrawing.Draw(page, side, side) : null);
            if (drawn is not null && _place is not null && Page == page)
            {
                Picture = PdfPictures.Show(drawn);
                Raise();
            }
        }
        catch (Exception error) when (error is Core.JobException or ObjectDisposedException)
        {
            // The page stays blank. Its file was closed, or this page is damaged.
        }
    }

    private void Raise()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
