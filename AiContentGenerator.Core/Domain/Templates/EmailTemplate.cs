using System.Text;
using AiContentGenerator.Core.Domain.Models;

namespace AiContentGenerator.Core.Domain.Templates;

// Шаблон составления делового письма
public sealed class EmailTemplate : ContentTemplate
{
    public override string DisplayName => "Деловое письмо";
    public string Recipient { get; set; } = "Партнер";
    public string Purpose { get; set; } = string.Empty;
    public string CallToAction { get; set; } = string.Empty;

    public override OperationResult<bool> Validate()
    {
        var baseCheck = base.Validate();
        if (!baseCheck.IsSuccess)
        {
            return baseCheck;
        }

        if (string.IsNullOrWhiteSpace(Recipient))
        {
            return OperationResult<bool>.Failure("Укажите получателя письма (например, Руководитель, Клиент, Коллега).");
        }

        if (string.IsNullOrWhiteSpace(Purpose))
        {
            return OperationResult<bool>.Failure("Укажите основную цель письма.");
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

        var recipient = Recipient.Trim();
        var purpose = Purpose.Trim();
        var systemPrompt = BuildSystemPrompt(
            "Ты — эксперт по деловой переписке и корпоративным коммуникациям.");

        var sb = new StringBuilder();
        sb.AppendLine($"Составь деловое электронное письмо на тему: «{Topic}».");
        sb.AppendLine($"Получатель: {recipient}.");
        sb.AppendLine($"Цель письма: {purpose}.");
        sb.AppendLine(GetWordCountInstruction());
        sb.AppendLine();
        sb.AppendLine("СТРУКТУРА ОТВЕТА (соблюдай строго по порядку):");
        sb.AppendLine("1. Первая строка — тема письма в формате «Тема: ...».");
        sb.AppendLine($"2. Вежливое приветствие, подходящее для получателя ({recipient}).");
        sb.AppendLine("3. Основная часть (1–3 коротких абзаца), чётко раскрывающая цель письма.");
        sb.AppendLine(!string.IsNullOrWhiteSpace(CallToAction)
            ? $"4. Чёткий призыв к действию: {CallToAction.Trim()}."
            : "4. Краткое вежливое завершение без навязчивого призыва к действию.");
        sb.AppendLine("5. Прощание и строка для подписи (например, «С уважением, [Имя]»).");

        var package = new PromptPackage(systemPrompt, sb.ToString().TrimEnd());
        return OperationResult<PromptPackage>.Success(package);
    }
}
