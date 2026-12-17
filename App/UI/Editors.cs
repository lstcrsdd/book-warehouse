using static BookWarehouse.Design;

namespace BookWarehouse;

internal sealed class BookEditForm : WarehouseForm
{
    private readonly TextBox title = Input(), isbn = Input(20), shelf = Input(20);
    private readonly ComboBox author = Design.Select(), publisher = Design.Select(), category = Design.Select();
    private readonly NumericUpDown year = Number(1450, 2100, DateTime.Today.Year);
    private readonly NumericUpDown price = Number(0.01m, 99999999.99m, 1, 2);
    private readonly NumericUpDown discount = Number(0, 100, 0, 2);
    private readonly NumericUpDown minimum = Number(0, int.MaxValue, 5);
    private readonly Label result = Label("", 10, true, Accent);
    internal int SavedId { get; private set; }

    internal BookEditForm(Warehouse service, Lookups data, Book? source = null)
        : base("Карточка книги", 625, 593, [54, 42, 42, 42, 42, 42, 42, 42, 42, 42, 42, -100, 54], true)
    {
        AccessGuard.Require(service.User, Permission.Edit);
        year.ThousandsSeparator = false;
        Row(0, Label(source == null ? "Добавление книги" : "Изменение книги", 18, true));
        Fill(author, data.Authors, source?.AuthorId);
        Fill(publisher, data.Publishers, source?.PublisherId);
        Fill(category, data.Categories, source?.CategoryId);
        if (source != null)
        {
            title.Text = source.Title;
            isbn.Text = source.Isbn;
            shelf.Text = source.Shelf;
            price.Value = source.Price;
            discount.Value = source.Discount;
            year.Value = source.Year;
            minimum.Value = source.MinQuantity;
        }
        void Field(int row, string name, Control input) => Row(row, Line([185, -100], Label(name), input));
        Field(1, "Название", title);
        Field(2, "ISBN", isbn);
        Field(3, "Основной автор", author);
        Field(4, "Издательство", publisher);
        Field(5, "Категория", category);
        Field(6, "Год издания", year);
        Field(7, "Цена, руб.", price);
        Field(8, "Скидка, %", discount);
        Field(9, "Мин. остаток, шт.", minimum);
        Field(10, "Полка", shelf);
        void Recalculate()
        {
            decimal net = decimal.Round(price.Value * (1 - discount.Value / 100), 2, MidpointRounding.AwayFromZero);
            result.Text = $"Цена со скидкой: {net:N2} руб.      Остаток: {source?.Quantity ?? 0} шт.";
        }
        price.ValueChanged += (_, _) => Recalculate();
        discount.ValueChanged += (_, _) => Recalculate();
        Recalculate();
        Row(11, result);
        var save = ActionButton("Сохранить", async () =>
        {
            var book = new Book
            {
                Id = source?.Id ?? 0,
                Title = title.Text,
                Isbn = isbn.Text,
                Shelf = shelf.Text,
                Price = price.Value,
                Discount = discount.Value,
                Year = (int)year.Value,
                AuthorId = SelectedId(author),
                PublisherId = SelectedId(publisher),
                CategoryId = SelectedId(category),
                MinQuantity = (int)minimum.Value
            };
            SavedId = await service.SaveAsync(book);
            DialogResult = DialogResult.OK;
        }, true);
        Row(12, Line([-60, -40], save, Dismiss("Отмена")));
        AcceptButton = save;
    }
}

internal sealed class MovementForm : WarehouseForm
{
    private readonly ComboBox kind = Design.Select(), location = Design.Select(), supplier = Design.Select();
    private readonly NumericUpDown amount = Number(1, int.MaxValue, 1);
    private readonly TextBox note = Input();
    private readonly Label available = Label("", 11, true, Accent);
    private readonly Warehouse service;
    private readonly Book book;
    private Dictionary<int, int> balances = [];

    internal MovementForm(Warehouse warehouse, Lookups data, Book selected)
        : base("Движение товара", 580, 446, [55, 42, 46, 46, 46, 46, 46, -100, 54], true)
    {
        service = warehouse;
        book = selected;
        AccessGuard.Require(service.User, Permission.Move);
        Row(0, Label("Движение товара", 18, true));
        Row(1, Label($"{book.Title}   ·   {book.Isbn}", 11, true));
        kind.Items.AddRange(["Приход", "Расход", "Списание"]);
        kind.SelectedIndex = 0;
        Fill(location, data.Warehouses);
        Fill(supplier, data.Suppliers);
        kind.SelectedIndexChanged += (_, _) => supplier.Enabled = kind.SelectedIndex == 0;
        location.SelectedIndexChanged += (_, _) => ShowBalance();
        Row(2, Line([155, -100], Label("Операция"), kind));
        Row(3, Line([155, -100], Label("Склад"), location));
        Row(4, Line([155, -100], Label("Поставщик"), supplier));
        Row(5, Line([155, -100], Label("Количество, шт."), amount));
        Row(6, Line([155, -100], Label("Комментарий"), note));
        Row(7, available);
        var save = ActionButton("Провести", async () =>
        {
            string type = kind.SelectedIndex switch { 0 => Warehouse.Receipt, 1 => Warehouse.Issue, _ => Warehouse.WriteOff };
            int warehouseId = SelectedId(location);
            int quantity = (int)amount.Value;
            if (type != Warehouse.Receipt)
            {
                await LoadDataAsync();
                int stock = balances.GetValueOrDefault(warehouseId);
                if (quantity > stock)
                    throw new ArgumentException($"Недостаточно книг на выбранном складе. В наличии {stock} шт., запрошено {quantity} шт.");
            }
            await service.MoveAsync(book.Id, type, quantity, note.Text, warehouseId,
                type == Warehouse.Receipt ? SelectedId(supplier) : null);
            DialogResult = DialogResult.OK;
        }, true);
        Row(8, Line([-60, -40], save, Dismiss("Отмена")));
        AcceptButton = save;
    }

    protected override async Task LoadDataAsync()
    {
        balances = await service.BalancesAsync(book.Id);
        ShowBalance();
    }

    private void ShowBalance() =>
        available.Text = $"На этом складе: {balances.GetValueOrDefault(SelectedId(location))} шт.     Всего: {balances.Values.Sum()} шт.";
}
