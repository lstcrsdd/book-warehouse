using static BookWarehouse.Design;

namespace BookWarehouse;

internal sealed class ExtrasForm : WarehouseForm
{
    private readonly Warehouse service;
    private readonly Db db;
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill, Padding = new Point(14, 9) };
    private readonly ComboBox publishers = Design.Select(), books = Design.Select(), authors = Design.Select();
    private readonly DataGridView stock = Grid(("Title", "Книга", 300, ""), ("Location", "Склад", 160, ""),
        ("Shelf", "Полка", 85, ""), ("Units", "Здесь, шт.", 110, "N0"), ("Total", "Всего, шт.", 110, "N0"));
    private readonly DataGridView writers = Grid(("Title", "Книга", 290, ""), ("Principal", "Основной автор", 230, ""),
        ("Writer", "Соавтор", 230, ""));
    private readonly DataGridView need = Grid(("Publisher", "Издательство", 150, ""), ("Title", "Книга", 300, ""),
        ("Units", "Есть", 90, "N0"), ("Minimum", "Минимум", 105, "N0"), ("Needed", "К заказу", 110, "N0"));
    private readonly DataGridView orders = Grid(("Id", "№", 65, ""), ("Publisher", "Издательство", 140, ""),
        ("Title", "Книга", 280, ""), ("Units", "Шт.", 75, "N0"), ("Status", "Состояние", 135, ""), ("Date", "Дата", 125, "dd.MM.yyyy"));
    private readonly DataGridView audit = Grid(("At", "Время", 220, "dd.MM.yyyy HH:mm:ss"), ("Login", "Логин", 210, ""),
        ("Outcome", "Результат", 280, ""));
    private record Pair(int BookId, int AuthorId, string Title, string Principal, string Writer);
    private record LineItem(int Id, string Publisher, string Title, int Units, string Status, DateTime Date);

    public ExtrasForm(Warehouse service, Db db) : base("Склады и заказы", 1040, 650, [52, -100, 54])
    {
        this.service = service;
        this.db = db;
        Row(0, Design.Label("Складской учёт   /   Склады и заказы", 17, true));
        Row(1, tabs);
        bool edit = service.User.Can(Permission.Edit);
        void Page(string name, string hint, DataGridView data, Control? actions = null)
        {
            TabPage tab = new(name) { BackColor = Paper, Padding = new Padding(8) };
            var panel = Design.Layout([-100], actions == null ? [42, -100] : [42, -100, 54]);
            panel.Controls.Add(Design.Label(hint, 10, true, Muted), 0, 0);
            panel.Controls.Add(data, 0, 1);
            if (actions != null) { panel.Controls.Add(actions, 0, 2); actions.Enabled = edit; }
            tab.Controls.Add(panel);
            tabs.TabPages.Add(tab);
        }
        Page("Склады", "Количество в выбранном месте хранения и суммарный остаток книги", stock);
        Page("Соавторы", "Выберите книгу и автора для добавления. Для удаления выделите строку в таблице.", writers,
            Line([-45, -30, 125, 155], books, authors, ActionButton("Добавить", AddWriter, true), ActionButton("Удалить связь", RemoveWriter)));
        Page("Пополнение", "Заказ по издательству пополнит запас до уровня выше минимума на один экземпляр.", need,
            Line([150, -100, 235], Design.Label("Издательство"), publishers, ActionButton("Сформировать заказ", PlaceOrder, true)));
        Page("Заказы", "Закрывайте заказ после оформления прихода. Отмена не меняет остатки.", orders,
            Line([-100, 200, 200], new Panel(), ActionButton("Закрыть заказ", () => SetStatus("CLOSED")), ActionButton("Отменить заказ", () => SetStatus("CANCELLED"))));
        if (service.User.Can(Permission.Users))
            Page("Журнал входов", "Последние 100 попыток входа, начиная с самой новой", audit);
        Row(2, Line([-100, 145, 145], Design.Label(service.User.FullName + "   /   " + service.User.Role),
            ActionButton("Обновить", RefreshTables), Dismiss()));
    }

    protected override async Task LoadDataAsync()
    {
        var labels = await service.LookupsAsync();
        Fill(publishers, labels.Publishers, 1);
        Fill(authors, labels.Authors, 4);
        Fill(books, (await service.SearchAsync()).Select(b => new Choice(b.Id, b.Title)).ToArray(), 4);
        await RefreshTables();
    }

    private async Task RefreshTables()
    {
        AccessGuard.Require(service.User, Permission.Reports);
        stock.DataSource = await db.ReadAsync("""
            SELECT title,name,coalesce(shelf,''),s.quantity,b.quantity FROM warehouse_stock s
            JOIN books b USING(book_id) JOIN warehouses USING(warehouse_id) ORDER BY book_id,warehouse_id
            """, r => new { Title = r.GetString(0), Location = r.GetString(1), Shelf = r.GetString(2), Units = r.GetInt32(3), Total = r.GetInt32(4) });
        writers.DataSource = await db.ReadAsync("""
            SELECT b.book_id,a.author_id,b.title,p.full_name,a.full_name FROM book_authors ba
            JOIN books b USING(book_id) JOIN authors a ON a.author_id=ba.author_id
            JOIN authors p ON p.author_id=b.author_id ORDER BY b.book_id,a.full_name
            """, r => new Pair(r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetString(3), r.GetString(4)));
        need.DataSource = await db.ReadAsync("""
            SELECT name,title,quantity,min_quantity,needed FROM v_reorder JOIN publishers USING(publisher_id)
            ORDER BY publisher_id,book_id
            """, r => new { Publisher = r.GetString(0), Title = r.GetString(1), Units = r.GetInt32(2), Minimum = r.GetInt32(3), Needed = r.GetInt32(4) });
        orders.DataSource = await db.ReadAsync("""
            SELECT o.order_id,p.name,b.title,i.quantity,CASE o.status WHEN 'OPEN' THEN 'Открыт'
            WHEN 'CLOSED' THEN 'Закрыт' ELSE 'Отменён' END,ordered_at
            FROM orders o JOIN order_items i USING(order_id) JOIN books b ON b.book_id=i.book_id
            JOIN publishers p ON p.publisher_id=o.publisher_id ORDER BY o.order_id DESC,i.book_id
            """, r => new LineItem(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetString(4), r.GetDateTime(5).ToLocalTime()));
        if (service.User.Can(Permission.Users))
        {
            AccessGuard.Require(service.User, Permission.Users);
            audit.DataSource = await db.ReadAsync("""
                SELECT attempted_at,login,success FROM audit_log ORDER BY audit_id DESC LIMIT 100
                """, r => new { At = r.GetDateTime(0).ToLocalTime(), Login = r.GetString(1), Outcome = r.GetBoolean(2) ? "Вход выполнен" : "Отказано" });
        }
    }

    private async Task AddWriter()
    {
        AccessGuard.Require(service.User, Permission.Edit);
        if (SelectedId(books) == 0) throw new InvalidOperationException("Сначала добавьте книгу.");
        int n = await db.ExecuteAsync("INSERT INTO book_authors VALUES(@b,@a) ON CONFLICT DO NOTHING",
            ("b", SelectedId(books)), ("a", SelectedId(authors)));
        if (n == 0) throw new InvalidOperationException("Такой соавтор уже есть у этой книги.");
        await RefreshTables();
    }
    private async Task RemoveWriter()
    {
        AccessGuard.Require(service.User, Permission.Edit);
        if (writers.CurrentRow?.DataBoundItem is not Pair row) throw new InvalidOperationException("Выберите связь.");
        if (MessageBox.Show(this, $"Удалить связь с автором «{row.Writer}» для книги «{row.Title}»?",
            "Соавторы", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        await db.ExecuteAsync("DELETE FROM book_authors WHERE book_id=@b AND author_id=@a", ("b", row.BookId), ("a", row.AuthorId));
        await RefreshTables();
    }
    private async Task PlaceOrder()
    {
        AccessGuard.Require(service.User, Permission.Edit);
        await db.IdAsync("SELECT place_order(@pub,@emp)", ("pub", SelectedId(publishers)), ("emp", service.User.Id));
        await RefreshTables();
        tabs.SelectedIndex = 3;
    }
    private async Task SetStatus(string status)
    {
        AccessGuard.Require(service.User, Permission.Edit);
        if (orders.CurrentRow?.DataBoundItem is not LineItem row || row.Status != "Открыт")
            throw new InvalidOperationException("Выберите открытый заказ.");
        if (MessageBox.Show(this, $"Изменить состояние всего заказа № {row.Id}?", "Заказы", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        await db.ExecuteAsync("UPDATE orders SET status=@state WHERE order_id=@id AND status='OPEN'", ("state", status), ("id", row.Id));
        await RefreshTables();
    }
}
