using System.Globalization;

namespace BookWarehouse;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
        ApplicationConfiguration.Initialize();
        try
        {
            if (args is ["--practice"])
            {
                Practice.Run();
                return;
            }
            var db = new Db(Db.Settings());
            while (true)
            {
                using var login = new LoginForm(db);
                if (login.ShowDialog() != DialogResult.OK || login.User == null) return;
                using var main = new MainForm(new Warehouse(db, login.User), db);
                if (main.ShowDialog() != DialogResult.Retry) return;
            }
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Проверьте параметры приложения"); }
    }
}
