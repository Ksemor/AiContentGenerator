using System.Text.Json;
using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Services.Storage;

public sealed class JsonHistoryStorage : IHistoryStorage
{
    private const string DefaultFileName = "history.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _filePath = StorageFileHelper.GetFilePath(DefaultFileName);

    public event Action<GenerationRecord>? RecordAdded;

    public async Task<OperationResult<List<GenerationRecord>>> LoadAsync()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return OperationResult<List<GenerationRecord>>.Success(new List<GenerationRecord>());
            }

            var json = await File.ReadAllTextAsync(_filePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                return OperationResult<List<GenerationRecord>>.Success(new List<GenerationRecord>());
            }

            var records = JsonSerializer.Deserialize<List<GenerationRecord>>(json, SerializerOptions)
                          ?? new List<GenerationRecord>();

            return OperationResult<List<GenerationRecord>>.Success(records);
        }
        catch (IOException ex)
        {
            return OperationResult<List<GenerationRecord>>.Failure(
                $"Не удалось прочитать файл истории: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            return OperationResult<List<GenerationRecord>>.Failure(
                $"Нет прав на чтение файла истории: {ex.Message}");
        }
        catch (JsonException)
        {
            return OperationResult<List<GenerationRecord>>.Failure(
                "Файл history.json поврежден и не может быть прочитан.");
        }
    }

    public async Task<OperationResult<bool>> SaveAsync(List<GenerationRecord> records)
    {
        if (records is null)
        {
            return OperationResult<bool>.Failure("Список записей для сохранения не передан.");
        }

        try
        {
            var json = JsonSerializer.Serialize(records, SerializerOptions);
            await StorageFileHelper.WriteAllTextAtomicAsync(_filePath, json);

            return OperationResult<bool>.Success(true);
        }
        catch (IOException ex)
        {
            return OperationResult<bool>.Failure($"Не удалось сохранить историю: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            return OperationResult<bool>.Failure($"Нет прав на запись файла истории: {ex.Message}");
        }
    }

    public async Task<OperationResult<bool>> AppendAsync(GenerationRecord record)
    {
        if (record is null)
        {
            return OperationResult<bool>.Failure("Запись для добавления не передана.");
        }

        var loadResult = await LoadAsync();
        if (!loadResult.IsSuccess)
        {
            return OperationResult<bool>.Failure(loadResult.ErrorMessage);
        }

        var records = loadResult.Data!;
        records.Add(record);

        var saveResult = await SaveAsync(records);
        if (!saveResult.IsSuccess)
        {
            return saveResult;
        }

        RecordAdded?.Invoke(record);
        return OperationResult<bool>.Success(true);
    }

    public OperationResult<List<GenerationRecord>> Filter(
        List<GenerationRecord> records,
        Func<GenerationRecord, bool> predicate)
    {
        if (records is null)
        {
            return OperationResult<List<GenerationRecord>>.Failure("Список записей не передан.");
        }

        if (predicate is null)
        {
            return OperationResult<List<GenerationRecord>>.Failure("Условие фильтрации не передано.");
        }

        return OperationResult<List<GenerationRecord>>.Success(records.Where(predicate).ToList());
    }
}
