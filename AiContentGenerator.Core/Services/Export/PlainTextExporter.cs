using System.Text;
using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Services.Export;

// Стратегия экспорта результата в текстовый файл
public sealed class PlainTextExporter : IContentExporter
{
    public string Extension => "txt";
    public string Description => "Текстовый файл";

    public async Task<OperationResult<bool>> ExportAsync(GenerationRecord record, string filePath)
    {
        if (record is null)
        {
            return OperationResult<bool>.Failure("Запись для экспорта не передана.");
        }

        if (string.IsNullOrWhiteSpace(filePath))
        {
            return OperationResult<bool>.Failure("Не указан путь для сохранения файла.");
        }

        try
        {
            // Создание целевой директории при ее отсутствии
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var sb = new StringBuilder();
            sb.AppendLine($"Тема: {record.Topic}");
            sb.AppendLine($"Шаблон: {record.TemplateName}");
            sb.AppendLine($"Тональность: {record.Tone}");
            sb.AppendLine($"Температура: {record.Temperature:F1}");
            sb.AppendLine($"Дата: {record.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}");
            sb.AppendLine(new string('-', 40));
            sb.AppendLine();
            sb.Append(record.ResultText);

            // Асинхронная запись результата в кодировке UTF-8
            await File.WriteAllTextAsync(filePath, sb.ToString(), Encoding.UTF8);
            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Ошибка при экспорте в TXT: {ex.Message}");
        }
    }
}