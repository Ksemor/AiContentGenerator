using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Services.AI;

// Универсальный клиент для OpenAI-совместимых API
public sealed class OpenAiService : IAiService
{
    private readonly HttpClient _httpClient;
    public event Action<string>? StatusChanged;

    // Переиспользование внешнего HttpClient с общим таймаутом
    public OpenAiService(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public async Task<OperationResult<string>> GenerateTextAsync(
        PromptPackage prompt,
        double temperature,
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.BaseUrl))
        {
            const string msg = "Не указан URL сервера ИИ. Откройте настройки и введите адрес или выберите профиль.";
            StatusChanged?.Invoke(msg);
            return OperationResult<string>.Failure(msg);
        }

        var endpointUrl = NormalizeEndpointUrl(settings.BaseUrl);
        if (!Uri.TryCreate(endpointUrl, UriKind.Absolute, out _))
        {
            const string msg = "Некорректный формат URL-адреса сервера ИИ.";
            StatusChanged?.Invoke(msg);
            return OperationResult<string>.Failure(msg);
        }

        try
        {
            StatusChanged?.Invoke("Подготовка запроса к модели...");
            using var request = BuildHttpRequest(
                endpointUrl,
                prompt,
                temperature,
                settings,
                () => StatusChanged?.Invoke("Запрос отправлен. Ожидание ответа от модели..."));

            StatusChanged?.Invoke("Отправка запроса к серверу ИИ...");
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorMessage = ExtractHttpErrorMessage(response.StatusCode, responseBody);
                StatusChanged?.Invoke(errorMessage);
                return OperationResult<string>.Failure(errorMessage);
            }

            StatusChanged?.Invoke("Обработка ответа от модели...");
            return ParseSuccessResponse(responseBody);
        }
        // Разграничение ручной отмены и истечения таймаута HttpClient
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            const string msg = "Генерация отменена пользователем.";
            StatusChanged?.Invoke(msg);
            return OperationResult<string>.Failure(msg);
        }
        catch (OperationCanceledException)
        {
            const string msg = "Превышено время ожидания ответа от модели.";
            StatusChanged?.Invoke(msg);
            return OperationResult<string>.Failure(msg);
        }
        catch (HttpRequestException)
        {
            const string msg = "Не удалось подключиться к серверу ИИ. Проверьте адрес эндпоинта или убедитесь, что"
                               + " локальный сервер запущен.";
            StatusChanged?.Invoke(msg);
            return OperationResult<string>.Failure(msg);
        }
        catch (JsonException)
        {
            const string msg = "Не удалось разобрать ответ от сервера ИИ";
            StatusChanged?.Invoke(msg);
            return OperationResult<string>.Failure(msg);
        }
        catch (Exception ex)
        {
            var msg = $"Непредвиденная ошибка при генерации: {ex.Message}";
            StatusChanged?.Invoke(msg);
            return OperationResult<string>.Failure(msg);
        }
    }

    // Приведение базового адреса к стандартному эндпоинту OpenAI API
    private static string NormalizeEndpointUrl(string rawUrl)
    {
        var trimmed = rawUrl.Trim().TrimEnd('/');
        if (trimmed.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        if (trimmed.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            return $"{trimmed}/chat/completions";
        }

        return $"{trimmed}/v1/chat/completions";
    }

    private static HttpRequestMessage BuildHttpRequest(
        string endpointUrl,
        PromptPackage prompt,
        double temperature,
        AppSettings settings,
        Action onRequestSent)
    {
        var modelName = string.IsNullOrWhiteSpace(settings.ModelName)
            ? "local-model"
            : settings.ModelName.Trim();
        var payload = new OpenAiChatRequest
        {
            Model = modelName,
            Temperature = temperature,
            Messages =
            [
                new OpenAiMessageDto { Role = "system", Content = prompt.SystemPrompt },
                new OpenAiMessageDto { Role = "user", Content = prompt.UserPrompt }
            ]
        };
        var json = JsonSerializer.Serialize(payload);
        var request = new HttpRequestMessage(HttpMethod.Post, endpointUrl)
        {
            Content = new NotifyOnSentJsonContent(json, onRequestSent)
        };
        // Передача ключа авторизации только при его наличии
        if (!string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey.Trim());
        }

        return request;
    }

    private static string ExtractHttpErrorMessage(HttpStatusCode statusCode, string responseBody)
    {
        if (statusCode == HttpStatusCode.Unauthorized)
        {
            return "Неверный API-ключ или сервер требует авторизацию.";
        }

        if (statusCode == HttpStatusCode.TooManyRequests)
        {
            return "Превышен лимит запросов или исчерпан баланс.";
        }

        var apiError = TryExtractApiErrorText(responseBody);
        return string.IsNullOrWhiteSpace(apiError)
            ? $"Сервер ИИ вернул ошибку {(int)statusCode} ({statusCode})."
            : $"Ошибка сервера ИИ ({(int)statusCode}): {apiError}";
    }

    private static string? TryExtractApiErrorText(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        // Игнорирование ошибки парсинга, если ответ сервера не в формате JSON
        try
        {
            var errorResponse = JsonSerializer.Deserialize<OpenAiChatResponse>(responseBody);
            return errorResponse?.Error?.Message;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private OperationResult<string> ParseSuccessResponse(string responseBody)
    {
        var chatResponse = JsonSerializer.Deserialize<OpenAiChatResponse>(responseBody);
        if (!string.IsNullOrWhiteSpace(chatResponse?.Error?.Message))
        {
            StatusChanged?.Invoke(chatResponse.Error.Message);
            return OperationResult<string>.Failure(chatResponse.Error.Message);
        }

        var content = chatResponse?.Choices?.FirstOrDefault()?.Message?.Content;
        if (string.IsNullOrWhiteSpace(content))
        {
            const string msg = "Сервер ИИ вернул пустой ответ.";
            StatusChanged?.Invoke(msg);
            return OperationResult<string>.Failure(msg);
        }
        // Нормализация переносов строк (\n -> Environment.NewLine):
        // WinForms TextBox не отображает одиночный \n как перенос строки и склеивает абзацы
        var normalized = content.Trim().ReplaceLineEndings();
        StatusChanged?.Invoke("Генерация успешно завершена.");
        return OperationResult<string>.Success(normalized);
    }

    // Обертка над HttpContent: переключает статус на ожидание модели сразу после отправки JSON на сервер
    private sealed class NotifyOnSentJsonContent : HttpContent
    {
        private readonly byte[] _payload;
        private readonly Action _onSent;

        public NotifyOnSentJsonContent(string json, Action onSent)
        {
            _payload = Encoding.UTF8.GetBytes(json);
            _onSent = onSent;
            Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(
            Stream stream,
            TransportContext? context,
            CancellationToken cancellationToken)
        {
            await stream.WriteAsync(_payload, cancellationToken);
            await stream.FlushAsync(cancellationToken);
            _onSent();
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _payload.Length;
            return true;
        }
    }
}