using static BookWarehouse.Design;

namespace BookWarehouse;

internal sealed class DashboardForm : WarehouseForm
{
    private readonly Warehouse service;
    private readonly Label titles = Label("—", 23, true), copies = Label("—", 23, true), value = Label("—", 21, true);
    private readonly Label detail = Label("", 10, true, Muted);
    private readonly Label heading = Label("Низкий остаток", 14, true);
    private readonly DataGridView grid = Grid(
        ("Title", "Название", 280, ""), ("Author", "Автор", 220, ""), ("Quantity", "Есть, шт.", 115, "N0"),
        ("MinQuantity", "Минимум", 110, "N0"), ("Shelf", "Полка", 95, ""));

    internal DashboardForm(Warehouse warehouse) : base("Dashboard", 1030, 605, [65, 110, 52, -100, 55])
    {
        service = warehouse;
        AccessGuard.Require(service.User, Permission.Reports);
        Row(0, Line([-100, 158, 143], Label("Сводка по складам", 20, true),
            ActionButton("Обновить", LoadDataAsync, true), Dismiss()));
        TableLayoutPanel Tile(string title, Label number, Color color)
        {
            var box = Design.Layout([-100], [37, -100]);
            box.Margin = new Padding(4);
            box.BackColor = color;
            box.Padding = new Padding(12, 4, 12, 8);
            box.Controls.Add(Label(title, 11, true, Muted), 0, 0);
            box.Controls.Add(number, 0, 1);
            return box;
        }
        Row(1, Line([-28, -28, -44], Tile("Названий", titles, Color.White),
            Tile("Экземпляров", copies, Color.FromArgb(221, 235, 250)), Tile("Стоимость, руб.", value, Soft)));
        Row(2, heading);
        grid.RowTemplate.Height = 40;
        Row(3, grid);
        Row(4, detail);
    }

    protected override async Task LoadDataAsync()
    {
        var books = await service.SearchAsync();
        var low = new LowStockReport().Build(books).OrderByDescending(b => b.MinQuantity - b.Quantity).ToArray();
        titles.Text = books.Length.ToString();
        copies.Text = Algorithms.CountTotalQuantity(books).ToString("N0");
        value.Text = Algorithms.CalcStockValue(books).ToString("N2");
        heading.Text = $"На минимуме или ниже  ·  {low.Length}";
        grid.DataSource = low;
        var max = Algorithms.FindMostExpensive(books);
        detail.Text = $"С учётом скидок: {Algorithms.CalcStockValue(books, true):N2} руб.";
        if (max != null) detail.Text += $"      Самая дорогая книга: «{max.Title}», {max.Price:N2} руб.";
    }
}

internal sealed class ReportForm : WarehouseForm
{
    private readonly Warehouse service;
    private readonly ComboBox type = Design.Select();
    private readonly Label totals = Label("", 10, true, Accent);
    private readonly DataGridView grid = Grid(("Title", "Книга", 250, ""), ("Price", "Цена, руб.", 125, "N2"),
        ("Discount", "Скидка, %", 115, "N2"), ("DiscountedPrice", "Со скидкой, руб.", 170, "N2"),
        ("Quantity", "Есть, шт.", 100, "N0"), ("MinQuantity", "Минимум", 115, "N0"), ("Shelf", "Полка", 85, ""));
    private string? currentReport;

    internal ReportForm(Warehouse warehouse)
        : base("Отчёты", 1030, 560, [52, 54, -100, 50])
    {
        service = warehouse;
        AccessGuard.Require(service.User, Permission.Reports);
        Row(0, Label("Отчёты по каталогу", 18, true));
        type.Items.AddRange([new LowStockReport(), new InventoryReport(), new DiscountReport()]);
        type.SelectedIndex = 0;
        type.SelectedIndexChanged += (_, _) => { grid.DataSource = null; currentReport = null; totals.Text = ""; };
        Row(1, Line([-100, 175, 190, 126], type, ActionButton("Сформировать", LoadDataAsync, true),
            ActionButton("Сохранить в файл", ExportAsync), Dismiss()));
        Row(2, grid);
        Row(3, totals);
    }

    protected override async Task LoadDataAsync()
    {
        var report = (Report)type.SelectedItem!;
        var rows = await service.ReportAsync(report);
        if (type.SelectedItem != report) return;
        currentReport = report.Name;
        grid.DataSource = rows;
        totals.Text = $"Названий: {rows.Length}     Экземпляров: {Algorithms.CountTotalQuantity(rows)}     " +
            $"Стоимость: {Algorithms.CalcStockValue(rows):N2} руб.     Со скидками: {Algorithms.CalcStockValue(rows, true):N2} руб.";
    }

    private async Task ExportAsync()
    {
        if (currentReport == null) throw new InvalidOperationException("Сначала сформируйте отчёт.");
        using var dialog = new SaveFileDialog { Filter = "Текстовый документ|*.txt", FileName = currentReport + ".txt" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var lines = new List<string> { currentReport, string.Join("\t", grid.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText)) };
        foreach (DataGridViewRow row in grid.Rows)
            lines.Add(string.Join("\t", row.Cells.Cast<DataGridViewCell>().Select(c => c.FormattedValue)));
        lines.Add(totals.Text);
        await File.WriteAllLinesAsync(dialog.FileName, lines, System.Text.Encoding.UTF8);
    }
}

internal sealed class HistoryForm : WarehouseForm
{
    private readonly Warehouse service;
    private readonly DataGridView grid = Grid(("Date", "Дата", 145, "dd.MM.yyyy HH:mm"), ("Title", "Книга", 192, ""),
        ("Kind", "Операция", 100, ""), ("Quantity", "Шт.", 58, "N0"), ("Location", "Склад", 123, ""),
        ("Supplier", "Поставщик", 133, ""), ("Employee", "Сотрудник", 122, ""), ("Note", "Комментарий", 169, ""));

    internal HistoryForm(Warehouse warehouse) : base("Журнал", 1170, 606, [59, -100])
    {
        service = warehouse;
        Row(0, Line([-100, 145, 145], Label("Журнал движений", 18, true), ActionButton("Обновить", LoadDataAsync), Dismiss()));
        Row(1, grid);
    }

    protected override async Task LoadDataAsync() => grid.DataSource = await service.HistoryAsync();
}
