using ExamSlot.Admin.Data;
using ExamSlot.Admin.Dialogs;

namespace ExamSlot.Admin;

static class Program
{
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        while (true)
        {
            using var store = new AdminStore();
            using var loginForm = new AdminLoginForm(store);
            if (loginForm.ShowDialog() != DialogResult.OK) break;
            using var dashboard = new Form1(store);
            Application.Run(dashboard);
            if (!dashboard.SignedOutRequested) break;
        }
    }
}
