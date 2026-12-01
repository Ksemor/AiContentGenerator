using System.Text;
using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Services.AI;

// Тестовая заглушка ИИ-сервиса: работает без сети, без API-ключа и без запущенной модели
public sealed class MockAiService : IAiService
{
    // Небольшая пауза, чтобы интерфейс успел показать ProgressBar и строку статуса
    private const int SimulatedLatencyMs = 600;

    // Ограничение длины темы, чтобы демонстрационный текст не разрастался бесконечно
    private const int MaxTopicLength = 120;

    public event Action<string>? StatusChanged;

    public async Task<OperationResult<string>> GenerateTextAsync(
        PromptPackage prompt,
        double temperature,
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        // Защитное программирование: не доверяем внешнему вызову
        if (prompt is null)
        {
            return OperationResult<string>.Failure("Промпт не передан в сервис генерации.");
        }

        try
        {
            StatusChanged?.Invoke("Генерация в тестовом режиме...");

            // Асинхронная имитация задержки ответа модели с поддержкой отмены
            await Task.Delay(SimulatedLatencyMs, cancellationToken);

            var text = BuildDemoText(prompt.UserPrompt, temperature);

            StatusChanged?.Invoke("Генерация завершена (тестовый режим).");
            return OperationResult<string>.Success(text);
        }
        catch (OperationCanceledException)
        {
            // Отмена пользователем — это не ошибка приложения, а штатный сценарий
            StatusChanged?.Invoke("Генерация отменена пользователем.");
            return OperationResult<string>.Failure("Генерация отменена пользователем.");
        }
    }

    // Формирование осмысленного текста-рыбы на основе реального пользовательского промпта
    private static string BuildDemoText(string userPrompt, double temperature)
    {
        var topic = ExtractTopic(userPrompt);

        var sb = new StringBuilder();
        sb.AppendLine($"Демонстрационный ответ: {topic}");
        sb.AppendLine();
        sb.AppendLine("Этот текст сгенерирован тестовой заглушкой (Mock). Сетевой запрос не выполнялся, "
                      + "API-ключ не проверялся, поэтому режим удобно использовать для отладки интерфейса "
                      + "без запущенной языковой модели.");
        sb.AppendLine();
        sb.AppendLine("На этом тексте можно проверить всю цепочку работы формы:");
        sb.AppendLine("1) подсчет статистики (символы, символы без пробелов, слова) под полем редактора;");
        sb.AppendLine("2) копирование результата в буфер обмена;");
        sb.AppendLine("3) экспорт в текстовый файл и в Markdown;");
        sb.AppendLine("4) добавление записи в историю генераций и ее отображение в таблице.");
        sb.AppendLine();
        sb.AppendLine($"Температура креативности: {temperature:0.0}. В тестовом режиме она не влияет на содержание "
                      + "ответа, но передается в сервис и сохраняется в записи истории.");
        sb.AppendLine();
        sb.AppendLine("Заключение. Если вы видите этот текст, значит связка «форма -> шаблон -> сервис -> редактор» "
                      + "работает корректно. Для ответов настоящей модели достаточно переключить настройки "
                      + "подключения на реальный эндпоинт.");

        return sb.ToString().TrimEnd();
    }

    // Извлечение темы из промпта: сначала ищем текст в «кавычках», иначе берем первую непустую строку
    private static string ExtractTopic(string userPrompt)
    {
        if (string.IsNullOrWhiteSpace(userPrompt))
        {
            return "тема не указана";
        }

        var openQuote = userPrompt.IndexOf('«');
        var closeQuote = openQuote >= 0 ? userPrompt.IndexOf('»', openQuote + 1) : -1;
        if (openQuote >= 0 && closeQuote > openQuote + 1)
        {
            return Limit(userPrompt.Substring(openQuote + 1, closeQuote - openQuote - 1).Trim());
        }

        foreach (var line in userPrompt.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            const string taskPrefix = "Задача обработки:";
            if (trimmed.StartsWith(taskPrefix, StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed[taskPrefix.Length..].Trim();
            }

            return Limit(trimmed.TrimEnd('.'));
        }

        return "тема не указана";
    }

    // Защитное программирование: обрезаем слишком длинную тему
    private static string Limit(string value) =>
        value.Length <= MaxTopicLength ? value : value[..MaxTopicLength].TrimEnd() + "...";
}
