namespace BookWarehouse;

public abstract class Entity
{
    public int Id { get; init; }
}

public sealed class Book : Entity
{
    private string _title = "", _isbn = "";
    private decimal _price, _discount;
    private int _quantity, _minimum, _year;

    public required string Title
    {
        get => _title;
        init => _title = Required(value, 200, "Название");
    }
    public required string Isbn
    {
        get => _isbn;
        init => _isbn = Required(value, 20, "ISBN");
    }
    public required decimal Price
    {
        get => _price;
        init => _price = value is > 0 and <= 99999999.99m && value == decimal.Round(value, 2)
            ? value : throw new ArgumentException("Укажите положительную цену с точностью до копеек.");
    }
    public decimal Discount
    {
        get => _discount;
        init => _discount = value is >= 0 and <= 100 && value == decimal.Round(value, 2)
            ? value : throw new ArgumentException("Скидка должна быть от 0 до 100 % с точностью до сотых.");
    }
    public decimal DiscountedPrice =>
        decimal.Round(Price * (1 - Discount / 100m), 2, MidpointRounding.AwayFromZero);
    public int Quantity
    {
        get => _quantity;
        init => _quantity = value >= 0 ? value : throw new ArgumentException("Остаток не может быть отрицательным.");
    }
    public int MinQuantity
    {
        get => _minimum;
        init => _minimum = value >= 0 ? value : throw new ArgumentException("Минимум не может быть отрицательным.");
    }
    public required int Year
    {
        get => _year;
        init => _year = value is >= 1450 and <= 2100 ? value : throw new ArgumentException("Год вне диапазона 1450–2100.");
    }
    public int AuthorId { get; init; }
    public int PublisherId { get; init; }
    public int CategoryId { get; init; }
    public string Author { get; init; } = "";
    public string Publisher { get; init; } = "";
    public string Category { get; init; } = "";
    public string Shelf { get; init; } = "";

    private static string Required(string value, int maxLength, string field)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException($"{field} не может быть пустым.");
        if (value.Trim().Length > maxLength) throw new ArgumentException($"{field} длиннее {maxLength} символов.");
        return value.Trim();
    }
}

public enum Permission { View, Edit, Remove, Move, Reports, Users }
public abstract class AppUser : Entity
{
    public required string FullName { get; init; }
    public abstract string Role { get; }
    public abstract bool Can(Permission action);
}
public sealed class Administrator : AppUser
{
    public override string Role => "Администратор";
    public override bool Can(Permission action) => true;
}
public sealed class Storekeeper : AppUser
{
    public override string Role => "Кладовщик";
    public override bool Can(Permission action) =>
        action is Permission.View or Permission.Reports or Permission.Edit or Permission.Move;
}
public sealed class Manager : AppUser
{
    public override string Role => "Менеджер";
    public override bool Can(Permission action) => action is Permission.View or Permission.Reports;
}
public static class AccessGuard
{
    public static void Require(AppUser user, Permission action)
    {
        if (!user.Can(action)) throw new UnauthorizedAccessException("Недостаточно прав для этой операции.");
    }
}

public record Choice(int Id, string Name)
{
    public override string ToString() => Name;
}
public record Lookups(Choice[] Authors, Choice[] Publishers, Choice[] Categories, Choice[] Warehouses, Choice[] Suppliers);
public record UserRow(int Id, string Login, string FullName, string Role, bool IsActive);
public record StockMovement(DateTime Date, string Title, string Kind, int Quantity, string Employee, string Note, string Location, string Supplier);

public abstract class Report
{
    public abstract string Name { get; }
    protected abstract bool Include(Book book);
    public Book[] Build(Book[] books)
    {
        var selected = new List<Book>();
        foreach (Book book in books)
            if (Include(book)) selected.Add(book);
        return selected.ToArray();
    }
    public override string ToString() => Name;
}
public sealed class LowStockReport : Report
{
    public override string Name => "Низкий остаток";
    protected override bool Include(Book book) => book.Quantity <= book.MinQuantity;
}
public sealed class InventoryReport : Report
{
    public override string Name => "Ведомость остатков";
    protected override bool Include(Book book) => true;
}
public sealed class DiscountReport : Report
{
    public override string Name => "Книги со скидкой";
    protected override bool Include(Book book) => book.Discount > 0;
}
