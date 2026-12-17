namespace BookWarehouse;

public static class Algorithms
{
    public static long CountTotalQuantity(Book[] books)
    {
        long total = 0;
        for (int i = 0; i < books.Length; i++)
            total += books[i].Quantity;
        return total;
    }

    public static decimal CalcStockValue(Book[] books, bool useDiscount = false)
    {
        decimal total = 0;
        foreach (Book b in books)
            total += (useDiscount ? b.DiscountedPrice : b.Price) * b.Quantity;
        return total;
    }

    public static Book? FindMostExpensive(Book[] books)
    {
        Book? max = null;
        foreach (Book b in books)
            if (max == null || b.Price > max.Price) max = b;
        return max;
    }

    public static int FindIndexByIsbn(Book[] books, string isbn)
    {
        for (int i = 0; i < books.Length; i++)
            if (books[i].Isbn == isbn.Trim()) return i;
        return -1;
    }

    public static void SortByPrice(Book[] books)
    {
        for (int i = 0; i < books.Length - 1; i++)
        {
            for (int j = 0; j < books.Length - 1 - i; j++)
            {
                if (books[j].Price > books[j + 1].Price)
                    (books[j], books[j + 1]) = (books[j + 1], books[j]);
            }
        }
    }

    public static int CountLowStock(Book[] books) => new LowStockReport().Build(books).Length;

    public static int[] CountByPriceRange(Book[] books)
    {
        int[] counts = new int[3];
        foreach (Book b in books)
            counts[b.Price < 500 ? 0 : b.Price <= 1500 ? 1 : 2]++;
        return counts;
    }
}
