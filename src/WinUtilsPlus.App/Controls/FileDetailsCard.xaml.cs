using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinUtilsPlus.Core;

namespace WinUtilsPlus.App.Controls;

/// <summary>The large picture and details shown when someone points at a file.</summary>
public sealed partial class FileDetailsCard : UserControl
{
    private const double PictureSize = 340;

    public static readonly DependencyProperty FileProperty = DependencyProperty.Register(
        nameof(File), typeof(SelectedFile), typeof(FileDetailsCard), new PropertyMetadata(null));

    public FileDetailsCard()
    {
        InitializeComponent();
    }

    public SelectedFile? File
    {
        get => (SelectedFile?)GetValue(FileProperty);
        set => SetValue(FileProperty, value);
    }

    /// <summary>Runs each time the card opens, so nothing is read until someone asks for it.</summary>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (File is not SelectedFile file)
        {
            return;
        }

        FileName.Text = file.Name;
        Picture.Source = null;
        Details.ItemsSource = null;

        // Keep the space free from the start, so the card doesn't jump when the picture arrives.
        PictureFrame.Visibility = FilePreview.CanHavePicture(file.Kind) ? Visibility.Visible : Visibility.Collapsed;

        Task<ImageSource?> picture = FilePreview.LoadPictureAsync(file, PictureSize * XamlRoot.RasterizationScale);
        IReadOnlyList<FileDetail> details = await FilePreview.LoadDetailsAsync(file);
        if (file == File)
        {
            Details.ItemsSource = details;
        }

        ImageSource? loaded = await picture;
        if (file == File)
        {
            Picture.Source = loaded;
            PictureFrame.Visibility = loaded is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
