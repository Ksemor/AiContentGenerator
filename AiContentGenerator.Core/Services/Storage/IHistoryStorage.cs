using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Services.Storage;

// Контракт локального хранилища истории генераций
public interface IHistoryStorage
{
    // Уведомление о добавлении новой записи
    event Action<GenerationRecord>? RecordAdded;

    Task<OperationResult<List<GenerationRecord>>> LoadAsync();

    Task<OperationResult<bool>> SaveAsync(List<GenerationRecord> records);

    Task<OperationResult<bool>> AppendAsync(GenerationRecord record);

    // Фильтрация записей по заданному условию
    OperationResult<List<GenerationRecord>> Filter(
        List<GenerationRecord> records,
        Func<GenerationRecord, bool> predicate);
}
