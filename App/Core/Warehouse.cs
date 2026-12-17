using Npgsql;

namespace BookWarehouse;

public sealed class Warehouse(Db db, AppUser user)
{
    public AppUser User => user;
    public const int MinLoginLength = 3, MinPasswordLength = 6;
    public const string Receipt = "IN", Issue = "OUT", WriteOff = "WRITE_OFF";
    private const string SelectBooks = """
        SELECT b.book_id, b.isbn, b.title, b.author_id, b.publisher_id, b.category_id,
               b.year_published, b.price, b.quantity, b.min_quantity, coalesce(b.shelf,''),
               b.discount, concat_ws(', ',a.full_name,co.names), p.name, c.name
        FROM books b JOIN authors a USING(author_id) JOIN publishers p USING(publisher_id)
                     JOIN categories c USING(category_id)
        LEFT JOIN LATERAL (
          SELECT string_agg(x.full_name, ', ' ORDER BY x.full_name) AS names FROM book_authors ba
          JOIN authors x USING(author_id) WHERE ba.book_id=b.book_id
        ) co ON true
        """;

    private static Book ReadBook(NpgsqlDataReader r) => new()
    {
        Id = r.GetInt32(0),
        Isbn = r.GetString(1),
        Title = r.GetString(2),
        AuthorId = r.GetInt32(3),
        PublisherId = r.GetInt32(4),
        CategoryId = r.GetInt32(5),
        Year = r.GetInt32(6),
        Price = r.GetDecimal(7),
        Quantity = r.GetInt32(8),
        MinQuantity = r.GetInt32(9),
        Shelf = r.GetString(10),
        Discount = r.GetDecimal(11),
        Author = r.GetString(12),
        Publisher = r.GetString(13),
        Category = r.GetString(14)
    };

    public Task<Book[]> SearchAsync(string text = "", int category = 0)
    {
        AccessGuard.Require(user, Permission.View);
        const string sql = SelectBooks + "\n" + """
            WHERE (@cat = 0 OR b.category_id = @cat)
              AND (b.title ILIKE @pattern OR b.isbn ILIKE @pattern OR a.full_name ILIKE @pattern OR co.names ILIKE @pattern)
            ORDER BY b.book_id
            """;
        string pattern = text.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
        return db.ReadAsync(sql, ReadBook, ("cat", category), ("pattern", $"%{pattern}%"));
    }

    public async Task<Book[]> ReportAsync(Report report)
    {
        AccessGuard.Require(user, Permission.Reports);
        string clause = report switch
        {
            LowStockReport => " JOIN v_low_stock v USING(book_id) ORDER BY v.shortage DESC, b.title",
            DiscountReport => " JOIN v_discounted_books v USING(book_id) ORDER BY v.discount DESC, b.title",
            _ => " ORDER BY b.title"
        };
        return report.Build(await db.ReadAsync(SelectBooks + clause, ReadBook));
    }

    private Task<Choice[]> ChoicesAsync(string sql) =>
        db.ReadAsync(sql, r => new Choice(r.GetInt32(0), r.GetString(1)));

    public async Task<Lookups> LookupsAsync()
    {
        AccessGuard.Require(user, Permission.View);
        return new Lookups(
            await ChoicesAsync("SELECT author_id,full_name FROM authors ORDER BY full_name"),
            await ChoicesAsync("SELECT publisher_id,name FROM publishers ORDER BY name"),
            await ChoicesAsync("SELECT category_id,name FROM categories ORDER BY name"),
            await ChoicesAsync("SELECT warehouse_id,name FROM warehouses ORDER BY warehouse_id"),
            await ChoicesAsync("SELECT supplier_id,name FROM suppliers ORDER BY supplier_id"));
    }

    public async Task<int> SaveAsync(Book b)
    {
        AccessGuard.Require(user, Permission.Edit);
        if (b.AuthorId <= 0 || b.PublisherId <= 0 || b.CategoryId <= 0)
            throw new ArgumentException("Выберите автора, издательство и категорию.");
        if (b.Shelf.Length > 20) throw new ArgumentException("Шифр полки длиннее 20 символов.");
        const string insert = """
            INSERT INTO books(isbn,title,author_id,publisher_id,category_id,year_published,price,min_quantity,shelf,discount)
            VALUES(@isbn,@title,@author,@publisher,@category,@year,@price,@min,@shelf,@discount)
            RETURNING book_id
            """;
        const string update = """
            UPDATE books SET isbn=@isbn, title=@title, author_id=@author, publisher_id=@publisher,
              category_id=@category, year_published=@year, price=@price,
              min_quantity=@min, shelf=@shelf, discount=@discount
            WHERE book_id=@id RETURNING book_id
            """;
        try
        {
            int id = await db.IdAsync(b.Id == 0 ? insert : update, ("isbn", b.Isbn), ("title", b.Title),
                ("author", b.AuthorId), ("publisher", b.PublisherId), ("category", b.CategoryId),
                ("year", b.Year), ("price", b.Price), ("min", b.MinQuantity),
                ("shelf", b.Shelf.Trim()), ("discount", b.Discount), ("id", b.Id));
            return id > 0 ? id : throw new InvalidOperationException("Книга уже удалена. Обновите каталог.");
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            throw new InvalidOperationException("Книга с таким ISBN уже существует.", ex);
        }
    }

    public async Task DeleteAsync(int id)
    {
        AccessGuard.Require(user, Permission.Remove);
        try
        {
            if (await db.ExecuteAsync("DELETE FROM books WHERE book_id=@id", ("id", id)) == 0)
                throw new InvalidOperationException("Книга уже удалена.");
        }
        catch (PostgresException ex) when (ex.SqlState == "23503")
        {
            throw new InvalidOperationException("Нельзя удалить книгу: по ней есть движения товара.", ex);
        }
    }

    public async Task<Dictionary<int, int>> BalancesAsync(int bookId)
    {
        AccessGuard.Require(user, Permission.View);
        const string sql = "SELECT warehouse_id,quantity FROM warehouse_stock WHERE book_id=@id";
        var rows = await db.ReadAsync(sql, r => (r.GetInt32(0), r.GetInt32(1)), ("id", bookId));
        return rows.ToDictionary(pair => pair.Item1, pair => pair.Item2);
    }

    public async Task MoveAsync(int bookId, string type, int quantity, string note, int warehouseId, int? supplierId)
    {
        AccessGuard.Require(user, Permission.Move);
        if (quantity <= 0) throw new ArgumentException("Количество должно быть положительным.");
        if (type is not (Receipt or Issue or WriteOff)) throw new ArgumentException("Выберите тип движения.");
        if (note.Length > 200) throw new ArgumentException("Комментарий длиннее 200 символов.");
        if (warehouseId <= 0) throw new ArgumentException("Выберите склад.");
        if (type == Receipt && supplierId is not > 0) throw new ArgumentException("Укажите поставщика.");
        if (type != Receipt && supplierId != null) throw new ArgumentException("Поставщик нужен только для прихода.");
        const string sql = """
            INSERT INTO stock_movements(book_id,user_id,movement_type,quantity,comment,warehouse_id,supplier_id)
            VALUES(@book,@employee,@kind,@qty,@note,@warehouse,NULLIF(@supplier,0))
            """;
        // Только триггер изменяет остаток, в той же транзакции, что и запись журнала.
        await db.ExecuteAsync(sql, ("book", bookId), ("employee", user.Id), ("kind", type),
                              ("qty", quantity), ("note", note.Trim()), ("warehouse", warehouseId), ("supplier", supplierId ?? 0));
    }

    public Task<StockMovement[]> HistoryAsync()
    {
        AccessGuard.Require(user, Permission.Reports);
        const string sql = """
            SELECT m.movement_date, b.title,
              CASE m.movement_type WHEN 'IN' THEN 'Приход' WHEN 'OUT' THEN 'Расход' ELSE 'Списание' END,
              m.quantity, u.full_name, coalesce(m.comment,''), w.name, coalesce(s.name,'—')
            FROM stock_movements m JOIN books b USING(book_id) JOIN users u USING(user_id)
            JOIN warehouses w USING(warehouse_id) LEFT JOIN suppliers s USING(supplier_id)
            ORDER BY m.movement_date DESC, m.movement_id DESC
            """;
        return db.ReadAsync(sql, r => new StockMovement(r.GetDateTime(0), r.GetString(1), r.GetString(2),
                                                        r.GetInt32(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7)));
    }

    public Task<Choice[]> RolesAsync()
    {
        AccessGuard.Require(user, Permission.Users);
        return ChoicesAsync("SELECT role_id,role_name FROM roles ORDER BY role_id");
    }

    public Task<UserRow[]> UsersAsync()
    {
        AccessGuard.Require(user, Permission.Users);
        const string sql = """
            SELECT u.user_id, u.login, u.full_name, r.role_name, u.is_active
            FROM users u JOIN roles r USING(role_id) ORDER BY u.user_id
            """;
        return db.ReadAsync(sql, r => new UserRow(r.GetInt32(0), r.GetString(1), r.GetString(2),
                                                 r.GetString(3), r.GetBoolean(4)));
    }

    public async Task<int> AddUserAsync(string login, string name, string password, int roleId)
    {
        AccessGuard.Require(user, Permission.Users);
        if (login.Trim().Length < MinLoginLength || login.Trim().Length > 30 || name.Trim().Length is 0 or > 100)
            throw new ArgumentException($"Укажите логин ({MinLoginLength}–30 символов) и ФИО (до 100 символов).");
        if (password.Length < MinPasswordLength || string.IsNullOrWhiteSpace(password))
            throw new ArgumentException($"Пароль должен содержать не менее {MinPasswordLength} символов.");
        const string sql = """
            INSERT INTO users(login,full_name,password_hash,role_id)
            VALUES(@login,@name,@hash,@role) RETURNING user_id
            """;
        try
        {
            return await db.IdAsync(sql, ("login", login.Trim()), ("name", name.Trim()),
                                    ("hash", LoginService.Hash(password)), ("role", roleId));
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            throw new InvalidOperationException("Такой логин уже занят.", ex);
        }
    }

    public async Task SetActiveAsync(int id, bool active)
    {
        AccessGuard.Require(user, Permission.Users);
        if (id == user.Id && !active) throw new InvalidOperationException("Нельзя отключить свою учётную запись.");
        if (await db.ExecuteAsync("UPDATE users SET is_active=@active WHERE user_id=@id", ("active", active), ("id", id)) == 0)
            throw new InvalidOperationException("Пользователь не найден.");
    }
}
