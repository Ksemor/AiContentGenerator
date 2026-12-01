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
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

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
        var load = settingsStorage.LoadAsync().GetAwaiter().GetResult();
        var settings = load.IsSuccess && load.Data is not null ? load.Data : new AppSettings();

        if (string.IsNullOrWhiteSpace(settings.BaseUrl) && !settings.UseMockService)
        {
            using var settingsForm = new SettingsForm(settingsStorage, settings);
            if (settingsForm.ShowDialog() == DialogResult.OK && settingsForm.ResultSettings is not null)
            {
                return settingsForm.ResultSettings;
            }

            // Если настройку пропустили, включаем тестовый режим, чтобы приложение было рабочим.
            if (string.IsNullOrWhiteSpace(settings.BaseUrl))
            {
                settings.UseMockService = true;
            }
        }

        return settings;
    }
}
