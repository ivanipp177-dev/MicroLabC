using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace MicroLab.App;

public partial class SaveImageWindow : Window
{
    private static readonly SaveFormatOption[] Formats =
    [
        new("PNG (*.png)", ".png"),
        new("JPEG (*.jpg)", ".jpg"),
        new("BMP (*.bmp)", ".bmp"),
        new("TIFF (*.tiff)", ".tiff"),
    ];

    public SaveImageWindow(string initialDirectory, string initialFileName, int initialFormatIndex)
    {
        InitializeComponent();
        FormatComboBox.ItemsSource = Formats;
        FormatComboBox.SelectedIndex = Math.Clamp(initialFormatIndex - 1, 0, Formats.Length - 1);
        DirectoryBox.Text = Directory.Exists(initialDirectory)
            ? initialDirectory
            : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        FileNameBox.Text = Path.GetFileNameWithoutExtension(initialFileName);
        Loaded += (_, _) =>
        {
            FileNameBox.Focus();
            FileNameBox.SelectAll();
        };
    }

    public string TargetPath { get; private set; } = string.Empty;
    public bool OverlayGraphics => OverlayCheckBox.IsChecked == true;

    private void BrowseDirectory_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Выбрать папку для изображения",
            InitialDirectory = Directory.Exists(DirectoryBox.Text)
                ? DirectoryBox.Text
                : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        if (dialog.ShowDialog(this) == true)
            DirectoryBox.Text = dialog.FolderName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        string directory = DirectoryBox.Text.Trim();
        string fileName = FileNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            MessageBox.Show(this, "Выберите существующую папку.", "Сохранение изображения",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (string.IsNullOrWhiteSpace(fileName) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            fileName is "." or "..")
        {
            MessageBox.Show(this, "Введите допустимое имя файла.", "Сохранение изображения",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string stem = Path.GetFileNameWithoutExtension(fileName);
        if (string.IsNullOrWhiteSpace(stem)) stem = fileName;
        if (FormatComboBox.SelectedItem is not SaveFormatOption format)
        {
            MessageBox.Show(this, "Выберите формат изображения.", "Сохранение изображения",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        string path = Path.GetFullPath(Path.Combine(directory, stem + format.Extension));
        if (File.Exists(path) && MessageBox.Show(this,
            $"Файл «{Path.GetFileName(path)}» уже существует. Заменить его?",
            "Подтверждение перезаписи", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        TargetPath = path;
        DialogResult = true;
    }

    public sealed record SaveFormatOption(string DisplayName, string Extension);
}
