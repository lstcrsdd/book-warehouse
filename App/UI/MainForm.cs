using static BookWarehouse.Design;

namespace BookWarehouse;

internal sealed class MainForm : WarehouseForm
{
    private readonly Db db;
    private readonly Warehouse service;
    private readonly TextBox search = Input();
    private readonly ComboBox category = Design.Select();
    private readonly Label status = Label("Проверка соединения…", 10, true, Accent);
    private readonly Label summary = Label("", 10, true);
    private readonly DataGridView grid = Grid(
        ("Title", "Название", 220, ""), ("Author", "Автор", 155, ""), ("Isbn", "ISBN", 155, ""),
        ("Price", "Цена, руб.", 98, "N2"), ("Discount", "Скидка, %", 96, "N2"),
        ("Quantity", "Остаток", 86, "N0"), ("MinQuantity", "Мин.", 64, "N0"), ("Shelf", "Полка", 68, ""));
    private readonly Button add, edit, delete, move, users;
    private Book[] books = [];
    private Lookups? lookups;
    private Book? Current => grid.CurrentRow?.DataBoundItem as Book;

    internal MainForm(Warehouse warehouse, Db database) : base("Складской учёт книг", 1160, 685,
        [56, 49, 48, -100, 50, 37])
    {
        db = database;
        service = warehouse;
        AppUser user = service.User;
        Row(0, Line([230, -100, 184], Label("Каталог книг", 20, true),
            Label($"{user.FullName}  ·  {user.Role}", 11, true, Muted), ActionButton("Сменить сотрудника", LogoutAsync)));
        users = ActionButton("Пользователи", () => Open(new UsersForm(service)));
        Row(1, Line([-18, -15, -17, -24, -20], ActionButton("Сводка", () => Open(new DashboardForm(service)), true),
            ActionButton("Отчёты", () => Open(new ReportForm(service))),
            ActionButton("Журнал", () => Open(new HistoryForm(service))),
            ActionButton("Склады и заказы", () => Open(new ExtrasForm(service, db))), users));
        search.PlaceholderText = "Название, автор или ISBN";
        var find = ActionButton("Найти", ReloadAsync);
        AcceptButton = find;
        Row(2, Line([74, -56, -44, 98, 105, 125], Label("Поиск", 10, true), search, category, find, ActionButton("Сбросить", ResetAsync),
            ActionButton("По цене", SortAsync)));
        Row(3, grid);
        add = ActionButton("Добавить", () => EditAsync(true));
        edit = ActionButton("Изменить", () => EditAsync(false));
        delete = ActionButton("Удалить", DeleteAsync);
        move = ActionButton("Движение товара", MoveAsync, true);
        Row(4, Line([-25, -18, -18, -17, -22], move, add, edit, delete, ActionButton("Обновить", ReloadAsync)));
        Row(5, Line([125, -100], status, summary));
        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && edit.Enabled) await RunAsync(() => EditAsync(false));
        };
        ApplyRoleAccess();
    }

    private void ApplyRoleAccess()
    {
        AppUser user = service.User;
        add.Enabled = edit.Enabled = user.Can(Permission.Edit);
        delete.Enabled = user.Can(Permission.Remove);
        move.Enabled = user.Can(Permission.Move);
        users.Visible = user.Can(Permission.Users);
    }

    protected override async Task LoadDataAsync()
    {
        try
        {
            lookups = await service.LookupsAsync();
            Fill(category, [new Choice(0, "Все категории"), .. lookups.Categories]);
            await ReloadAsync();
        }
        catch { SetStatus(false); throw; }
    }

    private void SetStatus(bool open)
    {
        status.Text = open ? "БД: Open" : "БД: Closed";
        status.ForeColor = open ? Accent : Alert;
    }

    private async Task ReloadAsync()
    {
        if (lookups == null) { await LoadDataAsync(); return; }
        int? currentId = Current?.Id;
        try
        {
            books = await service.SearchAsync(search.Text, SelectedId(category));
            Bind(currentId);
            SetStatus(true);
        }
        catch { SetStatus(false); throw; }
    }

    private void Bind(int? currentId)
    {
        grid.DataSource = null;
        grid.DataSource = books;
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.DataBoundItem is not Book b) continue;
            if (b.Quantity <= b.MinQuantity)
            {
                row.DefaultCellStyle.BackColor = Color.FromArgb(255, 244, 221);
                row.Cells["Quantity"].Style.ForeColor = Alert;
            }
            if (b.Id == currentId) grid.CurrentCell = row.Cells[0];
        }
        int index = Algorithms.FindIndexByIsbn(books, search.Text);
        if (index >= 0) grid.CurrentCell = grid.Rows[index].Cells[0];
        summary.Text = $"Найдено: {books.Length}     Экземпляров: {Algorithms.CountTotalQuantity(books)}     " +
                       $"Стоимость: {Algorithms.CalcStockValue(books):N2} руб.     На минимуме или ниже: {Algorithms.CountLowStock(books)}";
    }

    private Task ResetAsync()
    {
        search.Clear();
        if (category.Items.Count > 0) category.SelectedIndex = 0;
        return ReloadAsync();
    }

    private Task SortAsync()
    {
        Algorithms.SortByPrice(books);
        Bind(null);
        return Task.CompletedTask;
    }

    private Task LogoutAsync()
    {
        DialogResult = DialogResult.Retry;
        return Task.CompletedTask;
    }

    private async Task Open(Form dialog)
    {
        using (dialog) dialog.ShowDialog(this);
        await ReloadAsync();
    }

    private async Task EditAsync(bool create)
    {
        if (!create && Current == null) throw new ArgumentException("Выберите книгу в каталоге.");
        if (lookups == null) await LoadDataAsync();
        using var form = new BookEditForm(service, lookups!, create ? null : Current);
        if (form.ShowDialog(this) != DialogResult.OK) return;
        await ResetAsync();
        foreach (DataGridViewRow row in grid.Rows)
            if ((row.DataBoundItem as Book)?.Id == form.SavedId) grid.CurrentCell = row.Cells[0];
    }

    private async Task MoveAsync()
    {
        if (Current == null) throw new ArgumentException("Выберите книгу в каталоге.");
        await Open(new MovementForm(service, lookups!, Current));
    }

    private async Task DeleteAsync()
    {
        if (Current is not Book book) throw new ArgumentException("Выберите книгу в каталоге.");
        if (MessageBox.Show(this, $"Удалить «{book.Title}»?", "Удаление книги", MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        await service.DeleteAsync(book.Id);
        await ReloadAsync();
    }
}
