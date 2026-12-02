namespace AiContentGenerator.Core.Domain.Models;

// Справочник поддерживаемых языков генерации
public static class SupportedLanguages
{
    public const string Default = "Русский";

    public static readonly IReadOnlyList<string> All = new[]
    {
        "Русский",
        "Английский",
        "Немецкий",
        "Французский",
        "Испанский",
        "Китайский"
    };
}
