using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Controls;

/// <summary>A small picture of a file, or an icon when there is no picture.</summary>
public sealed partial class FileThumbnail : UserControl
{
    // Larger than the tile, so a wide photo still looks sharp after it is cropped to a square.
    private const double PictureSize = 96;

    public static readonly DependencyProperty FileProperty = DependencyProperty.Register(
        nameof(File), typeof(SelectedFile), typeof(FileThumbnail), new PropertyMetadata(null, OnFileChanged));

    public FileThumbnail()
    {
        InitializeComponent();
    }

    public SelectedFile? File
    {
        get => (SelectedFile?)GetValue(FileProperty);
        set => SetValue(FileProperty, value);
    }

    private static void OnFileChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        FileThumbnail thumbnail = (FileThumbnail)sender;
        if (thumbnail.IsLoaded)
        {
            _ = thumbnail.ShowAsync();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _ = ShowAsync();
    }

    private async Task ShowAsync()
    {
        SelectedFile? file = File;
        Picture.ImageSource = null;
        KindIcon.Visibility = Visibility.Visible;
        if (file is null)
        {
            return;
        }

        KindIcon.Glyph = FileTray.GlyphFor(file.Kind);
        ImageSource? picture = await FilePreview.LoadPictureAsync(file, PictureSize * (XamlRoot?.RasterizationScale ?? 1));

        // Rows are reused while scrolling, so this one may show another file by now.
        if (picture is not null && file == File)
        {
            Picture.ImageSource = picture;
            KindIcon.Visibility = Visibility.Collapsed;
        }
    }
}
