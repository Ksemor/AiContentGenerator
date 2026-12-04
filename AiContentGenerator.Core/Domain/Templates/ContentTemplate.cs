using AiContentGenerator.Core.Domain.Enums;
using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Domain.Templates;

// Базовый шаблон генерации с инкапсуляцией общих параметров
public abstract class ContentTemplate
{
    private double _temperature = 0.7;
    private int _targetWordCount = DefaultWordCount;

    // Единый источник правды по ограничениям параметров для Core и UI
    public const int MaxTopicLength = 300;
    public const int MinWordCount = 50;
    public const int MaxWordCount = 1000;
    public const int DefaultWordCount = 300;
    public const int WordCountStep = 50;

    private string _topic = string.Empty;

    public abstract string DisplayName { get; }

    // Обязательность темы: наследники вроде рерайта могут допускать пустую тему при валидации
    protected virtual bool RequiresTopic => true;

    // Защитное программирование: тема не может быть длиннее 300 символов
    public string Topic
    {
        get => _topic;
        set => _topic = value is { Length: > MaxTopicLength }
            ? value[..MaxTopicLength]
            : value ?? string.Empty;
    }

    public ToneOfVoice Tone { get; set; } = ToneOfVoice.Official;
    public string Language { get; set; } = SupportedLanguages.Default;

    // Ограничение целевого объема текста в допустимом диапазоне [50, 1000] слов
    public int TargetWordCount
    {
        get => _targetWordCount;
        set => _targetWordCount = Math.Clamp(value, MinWordCount, MaxWordCount);
    }

    // Ограничение температуры в допустимом диапазоне [0.0, 1.0]
    public double Temperature
    {
        get => _temperature;
        set => _temperature = Math.Clamp(value, 0.0, 1.0);
    }

    // Валидация обязательных параметров перед генерацией (чистая проверка без изменения состояния)
    public virtual OperationResult<bool> Validate()
    {
        if (RequiresTopic && string.IsNullOrWhiteSpace(Topic))
        {
            return OperationResult<bool>.Failure("Поле «Тема» обязательно для заполнения.");
        }

        if (string.IsNullOrWhiteSpace(Language))
        {
            return OperationResult<bool>.Failure("Поле «Язык» не может быть пустым.");
        }

        if (!SupportedLanguages.All.Contains(Language))
        {
            return OperationResult<bool>.Failure(
                $"Неподдерживаемый язык: «{Language}». Доступны: {string.Join(", ", SupportedLanguages.All)}.");
        }

        return OperationResult<bool>.Success(true);
    }

    // Полиморфная сборка промпта в классах-наследниках
    public abstract OperationResult<PromptPackage> BuildPrompt();

    // Общий каркас системного промпта с жесткими правилами формата и типографики
    protected string BuildSystemPrompt(string roleDescription) => string.Join('\n',
    [
        roleDescription,
        $"Язык ответа: строго {Language}.",
        GetToneInstruction(Tone),
        "Обязательные правила вывода:",
        "1. Выводи ТОЛЬКО готовый текст результата — без вступлений («Конечно, вот...»), пояснений, мета-комментариев и блоков кода (```).",
        "2. Строго соблюдай заданную структуру и все ограничения из запроса пользователя.",
        "3. Соблюдай аккуратную пунктуацию и типографику: обязательно ставь пробел после каждой точки, запятой, двоеточия, вопросительного и восклицательного знака; не склеивай соседние предложения."
    ]);

    protected string GetWordCountInstruction()
    {
        var minAcceptable = Math.Max(MinWordCount, (int)Math.Round(TargetWordCount * 0.85));
        var maxAcceptable = (int)Math.Round(TargetWordCount * 1.15);
        return $"Целевой объем: около {TargetWordCount} слов (допустимый диапазон: {minAcceptable}–{maxAcceptable} слов).";
    }

    protected static string GetToneInstruction(ToneOfVoice tone) => tone switch
    {
        ToneOfVoice.Official => "Стиль: официально-деловой, строгий, без просторечий и канцеляризмов.",
        ToneOfVoice.Friendly => "Стиль: дружелюбный, открытый, теплый и живой разговорный.",
        ToneOfVoice.Expert => "Стиль: экспертный, аналитический, с точной терминологией и аргументацией.",
        ToneOfVoice.Sales => "Стиль: продающий, убедительный, с фокусом на конкретную выгоду для читателя.",
        ToneOfVoice.Humorous => "Стиль: легкий, остроумный, с уместной иронией и живыми метафорами.",
        _ => "Стиль: нейтральный и ясный."
    };
}
