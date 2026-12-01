using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Services.Storage;

// Контракт локального хранилища настроек
public interface ISettingsStorage
{
    Task<OperationResult<AppSettings>> LoadAsync();

    Task<OperationResult<bool>> SaveAsync(AppSettings settings);
}
