using static BookWarehouse.Design;

namespace BookWarehouse;

internal sealed class LoginForm : WarehouseForm
{
    private readonly Db db;
    private readonly LoginService auth;
    private readonly TextBox login = Input(30), password = Input(128);
    private readonly Label status = Label("Проверка соединения…", 10, true);
    private readonly Label error = Label("", 9.5f, false, Alert);
    private readonly Button enter;
    public AppUser? User { get; private set; }

    internal LoginForm(Db database) : base("Вход в систему", 450, 395,
        [54, 28, 29, 42, 29, 42, 42, 51, -100], true)
    {
        db = database;
        auth = new LoginService(db);
        Row(0, Label("Складской учёт книг", 20, true));
        Row(1, Label("Введите данные сотрудника", 11, false, Muted));
        Row(2, Label("Логин", 10, true));
        Row(3, login);
        Row(4, Label("Пароль", 10, true));
        password.UseSystemPasswordChar = true;
        Row(5, password);
        Row(6, error);
        enter = ActionButton("Войти", EnterAsync, true);
        enter.Enabled = false;
        AcceptButton = enter;
        Row(7, Line([-60, -40], enter, Dismiss("Выход")));
        Row(8, Line([-60, -40], status, ActionButton("Проверить БД", LoginForm_Load)));
    }

    protected override Task LoadDataAsync() => LoginForm_Load();

    private async Task LoginForm_Load()
    {
        bool open = await db.CheckAsync();
        status.Text = open ? "БД: Open" : "БД: Closed";
        status.ForeColor = open ? Accent : Alert;
        enter.Enabled = open;
        login.Focus();
    }

    private async Task EnterAsync()
    {
        if (string.IsNullOrWhiteSpace(login.Text) || string.IsNullOrWhiteSpace(password.Text))
        {
            error.Text = "Введите логин и пароль.";
            return;
        }
        try { User = await auth.AuthenticateAsync(login.Text, password.Text); }
        catch { await LoginForm_Load(); throw; }
        if (User != null)
        {
            DialogResult = DialogResult.OK;
            return;
        }
        password.Clear();
        password.Focus();
        error.Text = $"Неверный логин или пароль. Осталось попыток: {auth.Remaining}";
        if (auth.Remaining == 0)
        {
            MessageBox.Show(this, "Превышено число попыток входа.", "Вход", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.Abort;
        }
    }
}
