using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.App.Pages;

public sealed partial class ConvertPage : Page, IQuickTool
{
    public ConvertPage()
    {
        InitializeComponent();
        JpgChoice.Content = Formats.Jpg;
        PngChoice.Content = Formats.Png;
        WebPChoice.Content = Formats.WebP;
        PdfChoice.Content = Formats.Pdf;
        JpgChoice.IsChecked = true;
        View.Target = () => Target.Name;
        View.FolderName = () => Text.Format("ResultFolderName", Target.Name);
        View.Work = (file, folder, _) =>
        {
            FileFormat target = Target;
            return cancel => FileConverter.Default.Convert(file.FullPath, target, cancel, folder);
        };
    }

    private FileFormat Target => (FileFormat)Choices.Children.OfType<RadioButton>().First(choice => choice.IsChecked == true).Content;

    public void Use(string? choice, bool startsNow)
    {
        if (Formats.All.FirstOrDefault(format => format.Id == choice) is FileFormat format
            && FileConverter.Default.Map.TargetsFor(Workspace.FilesOf("Convert").Items).Contains(format))
        {
            Choose(format);
        }

        if (startsNow)
        {
            View.Start();
        }
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        View.Show((ToolInfo)e.Parameter);
    }

    private void OnMoreOpening(object? sender, object args)
    {
        Picker.Show(FileConverter.Default.Map.TargetsFor(Workspace.FilesOf("Convert").Items));
    }

    private void OnFormatPicked(object? sender, FileFormat format)
    {
        MoreFlyout.Hide();
        Choose(format);
    }

    private void Choose(FileFormat format)
    {
        RadioButton? choice = Choices.Children.OfType<RadioButton>()
            .FirstOrDefault(choice => choice != OtherChoice && format.Equals(choice.Content));
        if (choice is null)
        {
            // Formats from the list get a button of their own beside the everyday ones.
            choice = OtherChoice;
            OtherChoice.Content = format;
            OtherChoice.Visibility = Visibility.Visible;
        }

        choice.IsChecked = true;
        Refresh();
    }

    private void OnFormatChecked(object sender, RoutedEventArgs args)
    {
        if (IsLoaded)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        Hint.Text = Target == Formats.Gif ? Text.Get("HintGif") : Target == Formats.Ico ? Text.Get("HintIco") : "";
        View.Refresh();
    }
}
