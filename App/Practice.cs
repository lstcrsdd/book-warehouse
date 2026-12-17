using System.Diagnostics;

namespace BookWarehouse;

internal static class Practice
{
    internal static void Run()
    {
        Book[] books =
        [
            new Book { Title = "Программист-прагматик", Isbn = "978-5-9999-0008-1", Price = 2490, Quantity = 5, Year = 2024 },
            new Book { Title = "Остров сокровищ", Isbn = "978-5-9999-0002-9", Price = 480, Quantity = 8, Year = 2022 },
            new Book { Title = "Космос", Isbn = "978-5-9999-0012-8", Price = 2150, Quantity = 9, Year = 2021 }
        ];

        BrokenSort((Book[])books.Clone());
        Algorithms.SortByPrice(books);
        decimal total = Algorithms.CalcStockValue(books);
        if (Debugger.IsAttached) Debugger.Break();
        Debug.Assert(total == 35640m);

        using var login = new LoginForm(new Db(Db.Settings()));
        login.ShowDialog();
    }

    private static void BrokenSort(Book[] books)
    {
        // Намеренная ошибка для демонстрации отладки на копии массива.
        for (int i = 0; i < books.Length - 1; i++)
            for (int j = 0; j < books.Length - i; j++)
            {
                if (j == books.Length - 1 && Debugger.IsAttached)
                    Debugger.Break();
                try
                {
                    if (books[j].Price > books[j + 1].Price)
                        (books[j], books[j + 1]) = (books[j + 1], books[j]);
                }
                catch (IndexOutOfRangeException error)
                {
                    if (Debugger.IsAttached) Debugger.Break();
                    Debug.WriteLine(error.Message);
                    return;
                }
            }
    }
}
