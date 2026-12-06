using System.Windows.Forms;
using AiContentGenerator.Core.Domain.Models;
using AiContentGenerator.Core.Services.AI;
using AiContentGenerator.Core.Services.Export;
using AiContentGenerator.Core.Services.Storage;
using AiContentGenerator.WinForms.UI;

namespace AiContentGenerator.WinForms;

// Точка входа и Composition Root: собирает зависимости Core и запускает UI.
static class Program
{
    // Строго синхронный [STAThread] void Main: при async Task Main первый await
    // переводит продолжение в MTA-поток ThreadPool, из-за чего ломаются SaveFileDialog и Clipboard.
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Глобальные обработчики: неперехваченное исключение в async void-обработчике
        // не должно молча убивать приложение вместе с несохраненным текстом.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += OnThreadException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        // Единый HttpClient с увеличенным таймаутом для длинных ответов локальных моделей.
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };

        var settingsStorage = new JsonSettingsStorage();
        var historyStorage = new JsonHistoryStorage();
        var openAiService = new OpenAiService(httpClient);
        var mockAiService = new MockAiService();
        var exporters = new List<IContentExporter>
        {
            new PlainTextExporter(),
            new MarkdownExporter()
        };

        var settings = LoadOrConfigureSettings(settingsStorage);

        Application.Run(new MainForm(
            settingsStorage,
            historyStorage,
            openAiService,
            mockAiService,
            exporters,
            settings));
    }

    // Загружает настройки; при первом запуске или пустом BaseUrl открывает окно настроек.
    private static AppSettings LoadOrConfigureSettings(ISettingsStorage settingsStorage)
    {
        // Task.Run гарантирует отсутствие deadlock (SynchronizationContext == null) и сохраняет главный STA-поток.
        var load = Task.Run(() => settingsStorage.LoadAsync()).GetAwaiter().GetResult();
        var settings = load.IsSuccess && load.Data is not null ? load.Data : new AppSettings();

        if (string.IsNullOrWhiteSpace(settings.BaseUrl) && !settings.UseMockService)
        {
            using var settingsForm = new SettingsForm(settingsStorage, settings);
            if (settingsForm.ShowDialog() == DialogResult.OK && settingsForm.ResultSettings is not null)
            {
                return settingsForm.ResultSettings;
            }

            // Если настройку пропустили, включаем тестовый режим и запоминаем выбор на диске,
            // чтобы окно настроек не открывалось при каждом запуске.
            if (string.IsNullOrWhiteSpace(settings.BaseUrl))
            {
                settings.UseMockService = true;
                Task.Run(() => settingsStorage.SaveAsync(settings)).GetAwaiter().GetResult();
            }
        }

        return settings;
    }

    private static void OnThreadException(object? sender, ThreadExceptionEventArgs e) =>
        MessageBox.Show(
            e.Exception.Message,
            "Непредвиденная ошибка",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);

    private static void OnUnhandledException(object? sender, UnhandledExceptionEventArgs e) =>
        MessageBox.Show(
            (e.ExceptionObject as Exception)?.Message ?? "Неизвестная ошибка.",
            "Непредвиденная ошибка",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
}
