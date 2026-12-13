using System.Collections.ObjectModel;
using System.Windows;
using MicroLab.Methods.Abstractions;

namespace MicroLab.App;

public partial class UserManagementWindow : Window
{
    private readonly AccessControlStore _store;
    private readonly IReadOnlyList<IMicroscopeMethod> _methods;
    private bool _updatingSelection;

    public UserManagementWindow(AccessControlStore store, IReadOnlyList<IMicroscopeMethod> methods)
    {
        InitializeComponent();
        _store = store;
        _methods = methods;
        DataContext = this;
        RefreshAccounts();
    }

    public ObservableCollection<AccountSummary> Accounts { get; } = [];
    public AccountSummary? SelectedEnvironmentAccount { get; private set; }

    private AccountSummary? SelectedAccount => AccountsGrid.SelectedItem as AccountSummary;

    private void RefreshAccounts(string? selectId = null)
    {
        _updatingSelection = true;
        Accounts.Clear();
        foreach (var account in _store.GetAccounts()) Accounts.Add(account);
        AccountsGrid.SelectedItem = selectId is null
            ? null
            : Accounts.FirstOrDefault(account => account.Id == selectId);
        _updatingSelection = false;
        UpdateSelectionDetails();
    }

    private void AccountsGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_updatingSelection) UpdateSelectionDetails();
    }

    private void UpdateSelectionDetails()
    {
        var account = SelectedAccount;
        bool hasSelection = account is not null;
        DeleteButton.IsEnabled = account?.Role == AccessRole.User;
        EditButton.IsEnabled = hasSelection;
        if (account is null)
        {
            SelectedNameText.Text = "Выберите пользователя в списке.";
            SelectedPasswordText.Text = string.Empty;
            SelectedMethodsText.Text = string.Empty;
            return;
        }

        SelectedNameText.Text = $"ФИО / пользователь: {account.UserName} · Роль: {RoleText(account.Role)}";
        SelectedPasswordText.Text = account.Role == AccessRole.Demo
            ? "Пароль: не требуется"
            : "Пароль: •••••••• (сохранён в защищённом виде; значение скрыто)";
        string methodText = account.Role switch
        {
            AccessRole.Admin => "Все методики (права администратора)",
            AccessRole.Demo => "Нет доступа к методикам",
            _ => FormatMethods(account.AllowedMethodIds),
        };
        SelectedMethodsText.Text = "Методики: " + methodText;
    }

    private string FormatMethods(IReadOnlyList<string> ids)
    {
        if (ids.Count == 0) return "не назначены";
        var names = ids.Select(id => _methods.FirstOrDefault(method =>
                string.Equals(method.Id, id, StringComparison.OrdinalIgnoreCase))?.Name ?? id)
            .ToArray();
        return string.Join("; ", names);
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new UserEditorWindow(_store, _methods, account: null) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.SavedAccount is { } added)
            RefreshAccounts(added.Id);
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedAccount is not { } selected) return;
        var dialog = new UserEditorWindow(_store, _methods, selected) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        if (dialog.SelectedEnvironmentAccount is { } environmentAccount)
        {
            SelectedEnvironmentAccount = environmentAccount;
            DialogResult = true;
            return;
        }
        RefreshAccounts(dialog.SavedAccount?.Id ?? selected.Id);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedAccount is not { Role: AccessRole.User } account) return;
        if (MessageBox.Show(this, $"Удалить пользователя «{account.UserName}»? Сохранённое окружение не удаляется.",
                "Удаление пользователя", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        try
        {
            _store.DeleteUser(account.Id);
            RefreshAccounts();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Права доступа", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static string RoleText(AccessRole role) => role switch
    {
        AccessRole.Admin => "Admin",
        AccessRole.Demo => "Demo",
        _ => "User",
    };
}
