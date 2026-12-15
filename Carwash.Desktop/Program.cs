using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using Carwash.Desktop.Forms;
using Carwash.Desktop.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Carwash.Desktop
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) =>
            {
                try
                {
                    System.Diagnostics.Debug.WriteLine($"[UI Exception] {e.Exception}");
                    MessageBox.Show(
                        $"An unexpected error occurred while processing that action:\n\n{e.Exception.Message}\n\nYou can safely continue using the application.",
                        "Action Notice",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
                catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                System.Diagnostics.Debug.WriteLine($"[Domain Exception] {e.ExceptionObject}");
            };
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                System.Diagnostics.Debug.WriteLine($"[Task Exception] {e.Exception}");
                e.SetObserved();
            };

            ApplicationConfiguration.Initialize();

            // Configure Dependency Injection
            var services = new ServiceCollection();
            services.AddSingleton<ApiClient>();
            services.AddTransient<LoginForm>();
            services.AddTransient<SuperAdminDashboardForm>();

            var serviceProvider = services.BuildServiceProvider();

            var apiClient = serviceProvider.GetRequiredService<ApiClient>();
            _ = apiClient.EnsureApiRunningAsync();
            Application.ApplicationExit += (_, _) => apiClient.ShutdownSpawnedApi();

            var loginForm = serviceProvider.GetRequiredService<LoginForm>();
            Application.Run(loginForm);
        }
    }
}
