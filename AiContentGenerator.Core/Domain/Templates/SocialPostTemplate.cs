using System.Text;
using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Domain.Templates;

// Шаблон генерации поста для социальных сетей
public sealed class SocialPostTemplate : ContentTemplate
{
    public override string DisplayName => "Пост для соцсетей";
    public string Platform { get; set; } = "Telegram";
    public bool IncludeHashtags { get; set; } = true;
    public bool IncludeEmoji { get; set; } = true;

    public override OperationResult<bool> Validate()
    {
        var baseCheck = base.Validate();
        if (!baseCheck.IsSuccess)
        {
            return baseCheck;
        }

        if (string.IsNullOrWhiteSpace(Platform))
        {
            return OperationResult<bool>.Failure("Укажите социальную сеть (например, Telegram или VK).");
        }

        return OperationResult<bool>.Success(true);
    }

    public override OperationResult<PromptPackage> BuildPrompt()
    {
        var validation = Validate();
        if (!validation.IsSuccess)
        {
            return OperationResult<PromptPackage>.Failure(validation.ErrorMessage);
        }

        var platform = Platform.Trim();
        var systemPrompt = BuildSystemPrompt(
            $"Ты — профессиональный SMM-редактор, который пишет вовлекающие публикации для площадки {platform}.");

        var sb = new StringBuilder();
        sb.AppendLine($"Напиши публикацию для площадки {platform} на тему: «{Topic}».");
        sb.AppendLine(GetWordCountInstruction());
        sb.AppendLine();
        sb.AppendLine("СТРУКТУРА ОТВЕТА (соблюдай строго по порядку):");
        sb.AppendLine("1. Первая строка — короткий цепляющий заголовок-хук.");
        sb.AppendLine($"2. Основной текст: короткие абзацы или маркированный список, адаптированный под формат {platform}.");
        sb.AppendLine("3. Финальная фраза с мягким вовлечением аудитории (вопрос или приглашение к обсуждению).");
        sb.AppendLine();
        sb.AppendLine("ТРЕБОВАНИЯ:");
        sb.AppendLine(IncludeEmoji
            ? "- Эмодзи: используй умеренно (3–6 штук) для визуальных акцентов."
            : "- Эмодзи: СТРОГО ЗАПРЕЩЕНЫ, не используй ни одного эмодзи.");
        sb.AppendLine(IncludeHashtags
            ? "- Хештеги: добавь ровно 3–5 тематических хештегов отдельной последней строкой через пробел."
            : "- Хештеги: СТРОГО ЗАПРЕЩЕНЫ, не добавляй ни одного символа #.");

        var package = new PromptPackage(systemPrompt, sb.ToString().TrimEnd());
        return OperationResult<PromptPackage>.Success(package);
    }
}
