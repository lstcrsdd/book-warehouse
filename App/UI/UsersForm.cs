using static BookWarehouse.Design;

namespace BookWarehouse;

internal sealed class UsersForm : WarehouseForm
{
    private readonly Warehouse service;
    private readonly DataGridView users = Grid(("Login", "Логин", 150, ""), ("FullName", "Сотрудник", 270, ""),
        ("Role", "Роль", 185, ""), ("IsActive", "Активен", 105, ""));
    private readonly ComboBox roles = Design.Select();
    private readonly TextBox login = Input(30), name = Input(100), password = Input(128);

    internal UsersForm(Warehouse warehouse) : base("Пользователи", 945, 535, [57, -100, 48, 30, 44, 55])
    {
        service = warehouse;
        AccessGuard.Require(service.User, Permission.Users);
        Row(0, Line([-100, 272, 130], Label("Пользователи", 18, true),
            ActionButton("Включить / отключить запись", ToggleAsync), Dismiss()));
        users.CellFormatting += (_, e) =>
        {
            if (e.Value is bool active) e.Value = active ? "Да" : "Нет";
        };
        Row(1, users);
        Row(2, Label("Новый сотрудник", 14, true));
        int[] widths = [-20, -30, -24, -26];
        Row(3, Line(widths, Label("Логин"), Label("ФИО"), Label("Пароль"), Label("Роль")));
        password.UseSystemPasswordChar = true;
        Row(4, Line(widths, login, name, password, roles));
        Row(5, Line([-100, 225], Label("Логин от 3 символов, пароль от 6 символов", 10, false, Muted),
            ActionButton("Добавить сотрудника", AddAsync, true)));
    }

    protected override async Task LoadDataAsync()
    {
        users.DataSource = await service.UsersAsync();
        var options = await service.RolesAsync();
        Fill(roles, options, options.FirstOrDefault(c => c.Name == "Менеджер")?.Id);
    }

    private async Task AddAsync()
    {
        await service.AddUserAsync(login.Text, name.Text, password.Text, SelectedId(roles));
        login.Clear();
        name.Clear();
        password.Clear();
        await LoadDataAsync();
    }

    private async Task ToggleAsync()
    {
        if (users.CurrentRow?.DataBoundItem is not UserRow selected) return;
        await service.SetActiveAsync(selected.Id, !selected.IsActive);
        await LoadDataAsync();
    }
}
