using System.Windows;
using MicroLab.App;

namespace MicroLab.App;

public partial class LoginWindow : Window
{
    private readonly AccessControlStore _store;

    public LoginWindow(AccessControlStore store, string? defaultAccountId = null)
    {
        InitializeComponent();
        _store = store;
        var accounts = store.GetAccounts();
        AccountComboBox.ItemsSource = accounts;
        AccountComboBox.SelectedItem = accounts.FirstOrDefault(account => account.Id == defaultAccountId)
            ?? accounts.FirstOrDefault(account => account.Role == AccessRole.Demo)
            ?? accounts.FirstOrDefault(account => account.UserName == "Admin");
        Loaded += (_, _) => PasswordInput.Focus();
    }

    public AuthenticatedIdentity? Identity { get; private set; }

    private void AccountSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        bool passwordRequired = AccountComboBox.SelectedItem is AccountSummary { Role: not AccessRole.Demo };
        PasswordInput.IsEnabled = passwordRequired;
        if (!passwordRequired) PasswordInput.Clear();
        HintText.Text = AccountComboBox.SelectedItem is AccountSummary { Role: AccessRole.Demo }
            ? "Демо-вход не требует пароля и не открывает раздел «Методики»."
            : "Введите пароль учётной записи.";
    }

    private void PasswordChanged(object sender, RoutedEventArgs e) => LoginButton.IsEnabled = AccountComboBox.SelectedItem is not null;

    private void Login_Click(object sender, RoutedEventArgs e)
    {
        if (AccountComboBox.SelectedValue is not string accountId) return;
        Identity = _store.Authenticate(accountId, PasswordInput.Password);
        if (Identity is null)
        {
            MessageBox.Show(this, "Неверный пользователь или пароль.", "Вход", MessageBoxButton.OK, MessageBoxImage.Warning);
            PasswordInput.Clear();
            PasswordInput.Focus();
            return;
        }
        DialogResult = true;
    }
}
