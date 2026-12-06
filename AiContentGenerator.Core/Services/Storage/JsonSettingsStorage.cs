using System.Text.Json;
using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Services.Storage;

public sealed class JsonSettingsStorage : ISettingsStorage
{
    private const string DefaultFileName = "settings.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _filePath = StorageFileHelper.GetFilePath(DefaultFileName);

    public async Task<OperationResult<AppSettings>> LoadAsync()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return OperationResult<AppSettings>.Failure("Файл настроек не найден");
            }

            var json = await File.ReadAllTextAsync(_filePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                return OperationResult<AppSettings>.Failure("Файл настроек пуст");
            }

            var settings = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
            if (settings is null)
            {
                return OperationResult<AppSettings>.Failure(
                    "Не удалось разобрать файл настроек. Проверьте settings.json или настройте подключение заново.");
            }

            return OperationResult<AppSettings>.Success(settings);
        }
        catch (IOException ex)
        {
            return OperationResult<AppSettings>.Failure($"Не удалось прочитать настройки: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            return OperationResult<AppSettings>.Failure($"Нет прав на чтение настроек: {ex.Message}");
        }
        catch (JsonException)
        {
            return OperationResult<AppSettings>.Failure(
                "Файл settings.json поврежден. Удалите его и настройте подключение заново.");
        }
    }

    public async Task<OperationResult<bool>> SaveAsync(AppSettings settings)
    {
        if (settings is null)
        {
            return OperationResult<bool>.Failure("Настройки для сохранения не переданы.");
        }

        try
        {
            var json = JsonSerializer.Serialize(settings, SerializerOptions);
            await StorageFileHelper.WriteAllTextAtomicAsync(_filePath, json);

            return OperationResult<bool>.Success(true);
        }
        catch (IOException ex)
        {
            return OperationResult<bool>.Failure($"Не удалось сохранить настройки: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            return OperationResult<bool>.Failure($"Нет прав на запись настроек: {ex.Message}");
        }
    }
}
