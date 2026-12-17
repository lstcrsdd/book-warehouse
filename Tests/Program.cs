using BookWarehouse;
using Npgsql;
using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
Console.OutputEncoding = System.Text.Encoding.UTF8;
var options = new NpgsqlConnectionStringBuilder(Db.Settings()) { Database = "book_warehouse_tests" };
string connectionString = options.ConnectionString;
await using var conn = new NpgsqlConnection(connectionString);
await conn.OpenAsync();
await using var tx = await conn.BeginTransactionAsync();
var db = new Db(connectionString, tx);
int total = 0, failed = 0;
void Check(string name, object expected, object actual)
{
    bool ok = expected.ToString() == actual.ToString();
    if (!ok) failed++;
    Console.WriteLine($"TC-{++total:00}\t{name}\t{expected}\t{actual}\t{(ok ? "Пройден" : "Ошибка")}");
}
async Task<string> Rejection(Func<Task> action)
{
    try { await action(); return "Нет отказа"; }
    catch (PostgresException ex) { return ex.MessageText; }
    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or UnauthorizedAccessException)
    { return ex.Message; }
}

int beforeFailures = await db.IdAsync("SELECT count(*) FROM audit_log WHERE login='admin' AND NOT success");
var admin = await new LoginService(db).AuthenticateAsync("admin", "Admin123");
Check("Вход admin", "Администратор", admin?.Role ?? "Отказ");
var login = new LoginService(db);
await login.AuthenticateAsync("admin", "bad");
Check("Неверный пароль, попыток осталось", 2, login.Remaining);
await login.AuthenticateAsync("admin", "bad");
await login.AuthenticateAsync("admin", "bad");
Check("После трёх ошибок", "Попытки входа исчерпаны.", await Rejection(() => login.AuthenticateAsync("admin", "Admin123")));
Check("Пустые поля", "Введите логин и пароль.", await Rejection(() => new LoginService(db).AuthenticateAsync("", "")));
var manager = await new LoginService(db).AuthenticateAsync("manager", "Manager123");
var store = await new LoginService(db).AuthenticateAsync("store", "Store123");
string Rights(AppUser user) => string.Join(", ", Enum.GetValues<Permission>().Where(user.Can));
Check("Права manager", "View, Reports", Rights(manager!));
Check("Права store", "View, Edit, Move, Reports", Rights(store!));
var service = new Warehouse(db, admin!);
var keeper = new Warehouse(db, store!);
var viewer = new Warehouse(db, manager!);
var books = await service.SearchAsync();
var target = books.Single(b => b.Id == 2);
async Task<Book> BookById(int id) => (await service.SearchAsync()).Single(b => b.Id == id);
Book Draft(string isbn, int id = 0, string title = "Тестовое издание") => new()
{
    Id = id,
    Title = title,
    Isbn = isbn,
    Year = 2026,
    Price = 990.50m,
    Discount = 15,
    AuthorId = target.AuthorId,
    PublisherId = target.PublisherId,
    CategoryId = target.CategoryId,
    MinQuantity = 4,
    Shelf = "Т-01"
};
Check("Поиск «остров»", 2, (await viewer.SearchAsync("остров")).Length);
Check("Фильтр по категории № 1", books.Count(b => b.CategoryId == 1), (await viewer.SearchAsync("", 1)).Length);
Check("Пустое название", "Название не может быть пустым.", await Rejection(() => keeper.SaveAsync(Draft("001", title: " "))));
Check("Дубликат ISBN", "Книга с таким ISBN уже существует.", await Rejection(() => keeper.SaveAsync(Draft(target.Isbn))));
int lowBefore = (await viewer.ReportAsync(new LowStockReport())).Length;
int journalCount = (await keeper.HistoryAsync()).Length;
await keeper.MoveAsync(2, Warehouse.Receipt, 10, "Проверка", 1, 1);
Check("Приход 10 на склад № 1, остаток / прирост журнала", "18 / 1",
      $"{(await BookById(2)).Quantity} / {(await keeper.HistoryAsync()).Length - journalCount}");
string rejection = await Rejection(() => keeper.MoveAsync(2, Warehouse.Issue, 1000, "Проверка", 1, null));
Check("Расход 1000, остаток / прирост журнала", "Отказ, 18 / 1",
      $"{(rejection.Contains("недостаточно", StringComparison.OrdinalIgnoreCase) ? "Отказ" : rejection)}, {(await BookById(2)).Quantity} / {(await keeper.HistoryAsync()).Length - journalCount}");
Check("Низкий остаток до прихода", 6, lowBefore);
Check("Удаление при наличии движений", "Нельзя удалить книгу: по ней есть движения товара.", await Rejection(() => service.DeleteAsync(2)));
Check("Пароль из трёх символов", "Пароль должен содержать не менее 6 символов.",
      await Rejection(() => service.AddUserAsync("test", "Сотрудник", "abc", 3)));
var invalid = new NpgsqlConnectionStringBuilder(connectionString) { Host = "127.0.0.1", Port = 1, Timeout = 1 };
Check("Недоступный порт", "Closed", await new Db(invalid.ConnectionString).CheckAsync() ? "Open" : "Closed");
const string sample = "978-5-00000-990-7";
int id = await keeper.SaveAsync(Draft(sample));
Check("Создание книги, начальный остаток", 0, (await BookById(id)).Quantity);
await keeper.SaveAsync(Draft(sample, id, "Новая редакция"));
Check("Изменение книги", "Новая редакция", (await BookById(id)).Title);
await service.DeleteAsync(id);
Check("Удаление без движений, найдено", 0, (await viewer.SearchAsync(sample)).Length);
await keeper.MoveAsync(2, Warehouse.WriteOff, 1, "Брак", 1, null);
Check("Списание 1", 17, (await BookById(2)).Quantity);
await keeper.MoveAsync(2, Warehouse.Issue, 7, "Выдача", 1, null);
Check("Расход 7", 10, (await BookById(2)).Quantity);
Check("Равенство минимуму", 1, (await viewer.ReportAsync(new LowStockReport())).Count(b => b.Id == 2));
Book[] discounted = await viewer.ReportAsync(new DiscountReport());
Check("Скидки, стоимость после округления", (await db.ReadAsync("SELECT sum(discounted_price*quantity) FROM v_discounted_books", r => r.GetDecimal(0))).Single(),
      Algorithms.CalcStockValue(discounted, true));
Book[] sorted = books.Reverse().ToArray();
Algorithms.SortByPrice(sorted);
Check("Пузырьковая сортировка", "По возрастанию", sorted.Select(b => b.Price).SequenceEqual(books.Select(b => b.Price).Order()) ? "По возрастанию" : "Ошибка");
Check("Поиск ISBN книги № 2 / отсутствующей", "1 / -1",
      $"{Algorithms.FindIndexByIsbn(books, target.Isbn)} / {Algorithms.FindIndexByIsbn(books, "нет")}");
const string denied = "Недостаточно прав для этой операции.";
Check("Менеджер, прямой вызов прихода", denied, await Rejection(() => viewer.MoveAsync(2, Warehouse.Receipt, 1, "", 1, 1)));
Check("Кладовщик, удаление", denied, await Rejection(() => keeper.DeleteAsync(2)));
int roleId = (await service.RolesAsync()).Single(c => c.Name == "Менеджер").Id;
int newId = await service.AddUserAsync("test", "Тестовый пользователь", "TestPass", roleId);
Check("Создание сотрудника и вход", "Менеджер", (await new LoginService(db).AuthenticateAsync("test", "TestPass"))?.Role ?? "Отказ");
await service.SetActiveAsync(newId, false);
Check("Вход заблокированного сотрудника", "Отказ", (await new LoginService(db).AuthenticateAsync("test", "TestPass"))?.Role ?? "Отказ");
Check("Дубликат логина", "Такой логин уже занят.", await Rejection(() => service.AddUserAsync("test", "Ещё один", "TestPass", roleId)));
Check("Самоблокировка", "Нельзя отключить свою учётную запись.", await Rejection(() => service.SetActiveAsync(admin!.Id, false)));
Check("Приход без поставщика", "Укажите поставщика.", await Rejection(() => keeper.MoveAsync(2, Warehouse.Receipt, 1, "", 1, null)));
Check("Журнал входов, ошибки admin", 3, await db.IdAsync("SELECT count(*) FROM audit_log WHERE login='admin' AND NOT success") - beforeFailures);
Check("Ручной пересчёт стоимости", books.Sum(b => b.Price * b.Quantity), Algorithms.CalcStockValue(books));
Check("Поиск максимальной цены", books.Max(b => b.Price), Algorithms.FindMostExpensive(books)!.Price);
Check("Экземпляров", books.Sum(b => b.Quantity), Algorithms.CountTotalQuantity(books));
await tx.RollbackAsync();
Console.WriteLine($"Всего {total}, пройдено {total - failed}, ошибок {failed}. Транзакция отменена.");
return failed == 0 ? 0 : 1;
