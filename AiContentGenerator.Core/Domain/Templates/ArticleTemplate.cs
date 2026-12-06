using System.Text;
using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Domain.Templates;

// Шаблон генерации статьи с поддержкой ключевых слов и разделов
public sealed class ArticleTemplate : ContentTemplate
{
    public override string DisplayName => "Статья в блог";
    public string Keywords { get; set; } = string.Empty;
    public int SectionsCount { get; set; } = 3;
    public bool IncludeConclusion { get; set; } = true;

    public override OperationResult<bool> Validate()
    {
        var baseCheck = base.Validate();
        if (!baseCheck.IsSuccess)
        {
            return baseCheck;
        }

        if (SectionsCount is < 1 or > 10)
        {
            return OperationResult<bool>.Failure("Количество разделов статьи должно быть от 1 до 10.");
        }

        return OperationResult<bool>.Success(true);
    }

    // Сборка промпта с явной структурой статьи для стабильного следования формату
    public override OperationResult<PromptPackage> BuildPrompt()
    {
        var validation = Validate();
        if (!validation.IsSuccess)
        {
            return OperationResult<PromptPackage>.Failure(validation.ErrorMessage);
        }

        var systemPrompt = BuildSystemPrompt(
            "Ты — профессиональный редактор и копирайтер, специализирующийся на структурированных статьях.");

        var sb = new StringBuilder();
        sb.AppendLine($"Напиши статью на тему: «{Topic}».");
        sb.AppendLine(GetWordCountInstruction());
        sb.AppendLine();
        sb.AppendLine("СТРУКТУРА ОТВЕТА (соблюдай строго по порядку):");
        sb.AppendLine("1. Заголовок статьи в формате «# Заголовок».");
        sb.AppendLine("2. Короткое введение (2–3 предложения) без отдельного подзаголовка.");
        sb.AppendLine($"3. Ровно {SectionsCount} содержательных разделов с подзаголовками в формате «## Название раздела» (по 1–2 абзаца в каждом разделе).");
        sb.AppendLine(IncludeConclusion
            ? "4. Финальный раздел «## Заключение» с краткими выводами."
            : "4. Раздел «Заключение» НЕ добавляй — заверши статью последним основным разделом.");
        sb.AppendLine();
        sb.AppendLine("ТРЕБОВАНИЯ:");
        sb.AppendLine("- Отделяй абзацы и разделы пустой строкой.");

        if (!string.IsNullOrWhiteSpace(Keywords))
        {
            sb.AppendLine($"- Органично используй в тексте каждое из ключевых слов: {Keywords.Trim()}.");
        }

        var package = new PromptPackage(systemPrompt, sb.ToString().TrimEnd());
        return OperationResult<PromptPackage>.Success(package);
    }
}
