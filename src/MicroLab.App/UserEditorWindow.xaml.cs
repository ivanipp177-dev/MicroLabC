using System.Collections.ObjectModel;
using System.Windows;
using MicroLab.Methods.Abstractions;

namespace MicroLab.App;

public partial class UserEditorWindow : Window
{
    private readonly AccessControlStore _store;
    private readonly AccountSummary? _account;

    public UserEditorWindow(AccessControlStore store, IReadOnlyList<IMicroscopeMethod> methods, AccountSummary? account)
    {
        InitializeComponent();
        _store = store;
        _account = account;
        DataContext = this;
        MethodPermissions = new ObservableCollection<MethodPermissionItem>(
            methods.Select(method => new MethodPermissionItem(method.Id, method.Name)));
        InitializeEditor();
    }

    public ObservableCollection<MethodPermissionItem> MethodPermissions { get; }
    public AccountSummary? SavedAccount { get; private set; }
    public AccountSummary? SelectedEnvironmentAccount { get; private set; }

    private void InitializeEditor()
    {
        if (_account is null)
        {
            Title = "Добавить пользователя";
            TitleText.Text = "Новый пользователь";
            UserNameBox.IsEnabled = true;
            PasswordBox.IsEnabled = true;
            MethodList.IsEnabled = true;
            SaveButton.IsEnabled = true;
            PasswordHint.Text = "Для новой учётной записи задайте пароль. Допустим любой непустой пароль.";
            IdentityHint.Text = "Введите фамилию и инициалы в формате «Фамилия И.О.», например «Иванов И.И.».";
            return;
        }

        Title = "Редактировать пользователя";
        UserNameBox.Text = _account.UserName;
        bool isUser = _account.Role == AccessRole.User;
        bool isAdmin = _account.Role == AccessRole.Admin;
        UserNameBox.IsEnabled = isUser;
        PasswordBox.IsEnabled = isUser || isAdmin;
        MethodList.IsEnabled = isUser;
        SaveButton.IsEnabled = isUser || isAdmin;
        foreach (var item in MethodPermissions)
            item.IsAllowed = isUser && _account.AllowedMethodIds.Contains(item.Id, StringComparer.OrdinalIgnoreCase);

        TitleText.Text = _account.Role switch
        {
            AccessRole.Admin => "Учётная запись Admin",
            AccessRole.Demo => "Учётная запись Demo",
            _ => "Пользователь",
        };
        PasswordHint.Text = _account.Role switch
        {
            AccessRole.Admin => "Введите новый пароль, чтобы изменить его; пустое поле оставит пароль без изменений.",
            AccessRole.Demo => "Для Demo пароль не используется.",
            _ => "Оставьте поле пустым, чтобы не менять текущий пароль.",
        };
        IdentityHint.Text = _account.Role switch
        {
            AccessRole.Admin => "Имя Admin и набор прав администратора изменить нельзя.",
            AccessRole.Demo => "Demo работает без пароля и не имеет доступа к методикам.",
            _ => "Отметьте методики, которые будут доступны этому пользователю.",
        };
        if (_account.Role is AccessRole.User or AccessRole.Demo)
            EnvironmentButton.Visibility = Visibility.Visible;
        if (_account.Role == AccessRole.Demo)
            SaveButton.Visibility = Visibility.Collapsed;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_account is null || _account.Role == AccessRole.User)
            {
                SavedAccount = _store.SaveUser(_account?.Id, UserNameBox.Text, PasswordBox.Password,
                    MethodPermissions.Where(item => item.IsAllowed).Select(item => item.Id));
            }
            else if (_account.Role == AccessRole.Admin)
            {
                if (string.IsNullOrWhiteSpace(PasswordBox.Password))
                {
                    MessageBox.Show(this, "Введите новый пароль либо нажмите «Отмена», чтобы ничего не менять.",
                        "Права доступа", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                _store.ChangePassword(_account.Id, PasswordBox.Password);
                SavedAccount = _account;
            }
            else
            {
                return;
            }
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Права доступа", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Environment_Click(object sender, RoutedEventArgs e)
    {
        if (_account is not { Role: AccessRole.User or AccessRole.Demo }) return;
        SelectedEnvironmentAccount = _account;
        DialogResult = true;
    }
}
