using System.Text;
using System.Windows.Forms;

namespace BerriesStudio;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            WriteCrashLog(e.Exception);
            MessageBox.Show($"X Anima столкнулась с ошибкой.\n\nПодробности: {GetLogPath()}",
                "X Anima — ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception exception) WriteCrashLog(exception);
        };

        try
        {
            string? initialFile = args.Length > 0 ? args[0] : null;
            if (!string.IsNullOrWhiteSpace(initialFile))
                Application.Run(new UI.MainForm(initialFile));
            else
                Application.Run(new UI.WelcomeForm());
        }
        catch (Exception exception)
        {
            WriteCrashLog(exception);
            MessageBox.Show($"Не удалось запустить X Anima.\n\n{exception.Message}\n\nЖурнал: {GetLogPath()}",
                "X Anima — ошибка запуска", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string GetLogPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "XAnima", "Logs", "crash.log");

    private static void WriteCrashLog(Exception exception)
    {
        try
        {
            string path = GetLogPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]\r\n{exception}\r\n\r\n", Encoding.UTF8);
        }
        catch { }
    }
}
