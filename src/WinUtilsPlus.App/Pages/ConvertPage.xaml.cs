using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinUtilsPlus.App.Controls;
using WinUtilsPlus.App.Tools;
using WinUtilsPlus.Core;
using WinUtilsPlus.Core.Converting;

namespace WinUtilsPlus.App.Pages;

/// <summary>Offers only the formats that the files in the list can become.</summary>
public sealed partial class ConvertPage : Page, IQuickTool
{
    private FileFormat _target = Formats.Jpg;
    private bool _isArranging;

    // The best format for the files someone picked a format for. Other kinds of file start with their own best one.
    private FileFormat? _pickedFor;

    public ConvertPage()
    {
        InitializeComponent();
        View.Target = () => _target.Name;
        View.FolderName = () => Text.Format("ResultFolderName", _target.Name);
        View.Work = (file, folder, _) =>
        {
            FileFormat target = _target;
            PartNames parts = new(Workspace.Settings.GroupResults ? View.FolderName() : null, Text.Get("PageWord"));
            return cancel => FileConverter.Default.Convert(file.FullPath, target, cancel, folder, parts);
        };
        Arrange();
    }

    private static IReadOnlyList<SelectedFile> Files => Workspace.FilesOf("Convert").Items;

    private static RouteMap Map => FileConverter.Default.Map;

    private static FileFormat Best => Formats.EverydayFor(FirstFormat)[0];

    private static FileFormat? FirstFormat => Files.Select(file => Formats.FromName(file.Name)).FirstOrDefault(format => format is not null);

    private RadioButton[] Everyday => [FirstChoice, SecondChoice, ThirdChoice, FourthChoice];

    public void Use(string? choice, bool startsNow)
    {
        Arrange();
        if (Formats.All.FirstOrDefault(format => format.Id == choice) is FileFormat format && Map.TargetsFor(Files).Contains(format))
        {
            _pickedFor = Best;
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

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        ((INotifyCollectionChanged)Files).CollectionChanged += OnFilesChanged;
        Arrange();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        ((INotifyCollectionChanged)Files).CollectionChanged -= OnFilesChanged;
    }

    private void OnFilesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        Arrange();
    }

    /// <summary>Puts the formats that fit on the buttons. What someone picked stays while it still fits.</summary>
    private void Arrange()
    {
        IReadOnlyList<FileFormat> targets = Map.TargetsFor(Files);
        FileFormat[] everyday = [.. Formats.EverydayFor(FirstFormat).Where(targets.Contains).Take(Everyday.Length)];
        if (everyday.Length == 0)
        {
            everyday = [.. targets.Take(Everyday.Length)];
        }

        _isArranging = true;
        for (int i = 0; i < Everyday.Length; i++)
        {
            Everyday[i].Visibility = i < everyday.Length ? Visibility.Visible : Visibility.Collapsed;
            if (i < everyday.Length)
            {
                Show(Everyday[i], everyday[i]);
            }
        }

        OtherChoice.Visibility = Visibility.Collapsed;
        MoreButton.Visibility = targets.Except(everyday).Any(format => Map.IsAvailable(Files, format)) ? Visibility.Visible : Visibility.Collapsed;
        _isArranging = false;
        if (_pickedFor == Best && targets.Contains(_target))
        {
            Choose(_target);
            return;
        }

        _pickedFor = null;
        Choose(everyday.FirstOrDefault(format => Map.IsAvailable(Files, format)) ?? everyday.FirstOrDefault() ?? _target);
    }

    private static void Show(RadioButton choice, FileFormat format)
    {
        choice.Content = format;
        choice.IsEnabled = Map.IsAvailable(Files, format);
        AutomationProperties.SetName(choice, format.Name);
    }

    private void OnMoreOpening(object? sender, object args)
    {
        Picker.Show([.. Map.TargetsFor(Files).Where(format => Map.IsAvailable(Files, format))]);
    }

    private void OnFormatPicked(object? sender, FileFormat format)
    {
        MoreFlyout.Hide();
        _pickedFor = Best;
        Choose(format);
    }

    private void Choose(FileFormat format)
    {
        RadioButton? choice = Everyday.FirstOrDefault(choice => choice.Visibility == Visibility.Visible && format.Equals(choice.Content));
        if (choice is null)
        {
            // Formats from the list get a button of their own beside the everyday ones.
            choice = OtherChoice;
            Show(OtherChoice, format);
            OtherChoice.Visibility = Visibility.Visible;
        }

        _target = format;
        _isArranging = true;
        choice.IsChecked = true;
        _isArranging = false;
        Refresh();
    }

    private void OnFormatChecked(object sender, RoutedEventArgs args)
    {
        if (!_isArranging)
        {
            _pickedFor = Best;
            _target = (FileFormat)((RadioButton)sender).Content;
            Refresh();
        }
    }

    private void Refresh()
    {
        bool isMissingOffice = Choices.Children.OfType<RadioButton>().Any(choice => choice.Visibility == Visibility.Visible && !choice.IsEnabled);
        Hint.Text = isMissingOffice ? Text.Get("HintNeedsOffice")
            : _target == Formats.Gif ? Text.Get("HintGif")
            : _target == Formats.Ico ? Text.Get("HintIco")
            : _target == Formats.Docx && Files.Any(file => file.Kind == FileKind.Pdf) ? Text.Get("HintPdfToWord")
            : "";
        View.Refresh();
    }
}
