using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using WinUtilsPlus.App.Tools;

namespace WinUtilsPlus.App.Pages;

public sealed partial class HomePage : Page
{
    private const int MaxListed = 5;

    public HomePage()
    {
        InitializeComponent();
        Tools.Show(ToolCatalog.Popular);
    }

    private async void OnChooseFiles(object sender, RoutedEventArgs args)
    {
        DropArea.IsEnabled = false;
        try
        {
            FileOpenPicker picker = new(XamlRoot.ContentIslandEnvironment.AppWindowId);
            picker.FileTypeFilter.Add("*");
            ShowChosen([.. (await picker.PickMultipleFilesAsync()).Select(file => file.Path)]);
        }
        finally
        {
            DropArea.IsEnabled = true;
            DropArea.Focus(FocusState.Programmatic);
        }
    }

    private void OnDragOver(object sender, DragEventArgs args)
    {
        args.AcceptedOperation = args.DataView.Contains(StandardDataFormats.StorageItems)
            ? DataPackageOperation.Copy
            : DataPackageOperation.None;
    }

    private async void OnDrop(object sender, DragEventArgs args)
    {
        if (args.DataView.Contains(StandardDataFormats.StorageItems))
        {
            ShowChosen([.. (await args.DataView.GetStorageItemsAsync()).Select(item => item.Path).Where(path => path.Length > 0)]);
        }
    }

    private void ShowChosen(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return;
        }

        ChosenTitle.Text = paths.Count == 1 ? Text.Get("ChosenTitleOne") : Text.Format("ChosenTitleMany", paths.Count);
        ChosenList.ItemsSource = paths.Take(MaxListed).Select(ChosenFile.From).ToList();
        int more = paths.Count - MaxListed;
        ChosenNote.Text = more > 0 ? Text.Format("ChosenNoteMore", more) : Text.Get("ChosenNote");
        ChosenFiles.Visibility = Visibility.Visible;
    }
}
