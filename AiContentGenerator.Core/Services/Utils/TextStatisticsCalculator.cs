using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Services.Utils;

// Калькулятор текстовых метрик
public static class TextStatisticsCalculator
{
    public static TextStatistics Calculate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new TextStatistics
            {
                TotalCharacters = 0,
                CharactersWithoutSpaces = 0,
                WordCount = 0
            };
        }

        var totalChars = text.Length;
        var charsNoSpaces = text.Count(c => !char.IsWhiteSpace(c));
        var words = text.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;

        return new TextStatistics
        {
            TotalCharacters = totalChars,
            CharactersWithoutSpaces = charsNoSpaces,
            WordCount = words
        };
    }
}
