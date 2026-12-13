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

        // Shared offline demo store across login sessions while running locally without DB
        var demoStore = new SampleAdminStore();
        while (true)
        {
            using var loginForm = new AdminLoginForm(demoStore);
            if (loginForm.ShowDialog() != DialogResult.OK)
            {
                break;
            }

            using var dashboard = new Form1(demoStore);
            Application.Run(dashboard);
            if (!dashboard.SignedOutRequested)
            {
                break;
            }
        }
    }
}