using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace MicroLab.App;

public partial class SessionSetupWindow : Window
{
    public SessionSetupWindow()
    {
        InitializeComponent();
        FolderBox.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MicroLabSessions");
        Loaded += (_, _) => SampleBox.Focus();
    }

    public string Sample => SampleBox.Text.Trim();
    public string OperatorName => OperatorBox.Text.Trim();
    public string ParentFolder => FolderBox.Text.Trim();

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Выберите родительскую папку сеансов",
            InitialDirectory = Directory.Exists(FolderBox.Text)
                ? FolderBox.Text
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dialog.ShowDialog(this) == true) FolderBox.Text = dialog.FolderName;
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Sample) || string.IsNullOrWhiteSpace(OperatorName) || string.IsNullOrWhiteSpace(ParentFolder))
        {
            MessageBox.Show(this, "Заполните образец, оператора и папку сеансов.", "Новый сеанс",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        DialogResult = true;
    }
}
