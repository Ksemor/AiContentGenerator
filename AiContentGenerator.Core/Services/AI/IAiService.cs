using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Services.AI;

// Контракт сервиса взаимодействия с ИИ
public interface IAiService
{
    // Уведомление об изменении этапа генерации
    event Action<string>? StatusChanged;

    // Асинхронная генерация текста с поддержкой отмены
    Task<OperationResult<string>> GenerateTextAsync(
        PromptPackage prompt,
        double temperature,
        AppSettings settings,
        CancellationToken cancellationToken = default);
}
