using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using Microsoft.Extensions.Caching.Memory;

namespace TelegramSlidesBot.Services;

public class BotUpdateHandler : IUpdateHandler
{
    internal readonly ITelegramBotClient _botClient;
    private readonly IAIService _aiService;
    private readonly IPdfService _pdfService;
    private readonly ILogger<BotUpdateHandler> _logger;
    private readonly IMemoryCache _cache;
    private readonly IUserSettingsService _settingsService;

    public BotUpdateHandler(ITelegramBotClient botClient, IAIService aiService, IPdfService pdfService, ILogger<BotUpdateHandler> logger, IMemoryCache cache, IUserSettingsService settingsService)
    {
        _botClient = botClient;
        _aiService = aiService;
        _pdfService = pdfService;
        _logger = logger;
        _cache = cache;
        _settingsService = settingsService;
    }

    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        if (update.Type == UpdateType.Message && update.Message is { Text: { } text } message)
        {
            long chatId = message.Chat.Id;
            _logger.LogInformation("Yangi xabar: {Text}", text);

            if (string.Equals(text, "/start", StringComparison.OrdinalIgnoreCase))
            {
                var keyboard = new InlineKeyboardMarkup(new[]
                {
                    new [] { InlineKeyboardButton.WithCallbackData("📚 Yangi taqdimot", "new_topic"), InlineKeyboardButton.WithCallbackData("ℹ️ Qanday ishlaydi?", "help") }
                });
                await _botClient.SendTextMessageAsync(chatId,
                    "Boshlaymizmi? Avval 'Yangi taqdimot' ni bosing.",
                    replyMarkup: keyboard,
                    cancellationToken: cancellationToken);
                _cache.Remove((chatId, "awaiting_topic"));
                _cache.Remove((chatId, "param_format"));
                _cache.Remove((chatId, "last_topic"));
                return;
            }

            if (string.Equals(text, "/settings", StringComparison.OrdinalIgnoreCase))
            {
                var settings = await _settingsService.GetSettingsAsync(chatId);
                var rows = new[]
                {
                    new [] { InlineKeyboardButton.WithCallbackData($"Format: {settings.Format.ToUpperInvariant()}", "settings_format") },
                    new [] { InlineKeyboardButton.WithCallbackData($"Til: {settings.Language}", "settings_language") },
                };
                await _botClient.SendTextMessageAsync(chatId, "Sozlamalar:", replyMarkup: new InlineKeyboardMarkup(rows), cancellationToken: cancellationToken);
                return;
            }

            // Agar foydalanuvchi mavzu yuborishi kutilayotgan bo'lsa
            var awaiting = _cache.Get<bool?>((chatId, "awaiting_topic")) ?? false;
            if (awaiting)
            {
                var format = _cache.Get<string>((chatId, "param_format")) ?? "pdf";
                string topic = text;
                _cache.Remove((chatId, "awaiting_topic"));
                _cache.Set((chatId, "last_topic"), topic, TimeSpan.FromHours(6));

                await _botClient.SendChatActionAsync(chatId, ChatAction.Typing, cancellationToken: cancellationToken);
                await _botClient.SendTextMessageAsync(chatId, "Slayd tayyorlanmoqda...", cancellationToken: cancellationToken);

                string slides = await _aiService.GenerateSlidesMarkdownAsync(topic, cancellationToken);
                var againKb = new InlineKeyboardMarkup(new[] { new [] { InlineKeyboardButton.WithCallbackData("➕ Yana mavzu", "new_topic") } });

                if (string.Equals(format, "md", StringComparison.OrdinalIgnoreCase))
                {
                    string name = $"slides_{FileNameUtil.Sanitize(topic)}_{DateTimeOffset.Now:yyyyMMdd_HHmmss}.md";
                    string path = Path.Combine(Path.GetTempPath(), name);
                    await System.IO.File.WriteAllTextAsync(path, slides, cancellationToken);
                    await using var s = System.IO.File.OpenRead(path);
                    await _botClient.SendDocumentAsync(chatId, Telegram.Bot.Types.InputFile.FromStream(s, name), caption: "Markdown tayyor! Yana mavzu bormi?", replyMarkup: againKb, cancellationToken: cancellationToken);
                    try { System.IO.File.Delete(path); } catch { }
                }
                else
                {
                    string pdfPath = await _pdfService.CreateSlidesPdfAsync(slides, topic, cancellationToken);
                    await using var stream = System.IO.File.OpenRead(pdfPath);
                    await _botClient.SendDocumentAsync(chatId, Telegram.Bot.Types.InputFile.FromStream(stream, System.IO.Path.GetFileName(pdfPath)), caption: "Taqdimot tayyor! Yana mavzu bormi?", replyMarkup: againKb, cancellationToken: cancellationToken);
                    try { System.IO.File.Delete(pdfPath); } catch { }
                }
                return;
            }

            // Aks holda foydalanuvchiga /start ni eslatamiz
            await _botClient.SendTextMessageAsync(chatId, "Iltimos, /start ni bosing va 'Yangi taqdimot' ni tanlang.", cancellationToken: cancellationToken);
            return;
        }
        else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery is { } cq)
        {
            var chatId = cq.Message!.Chat.Id;
            if (cq.Data == "new_topic")
            {
                await _botClient.EditMessageReplyMarkupAsync(chatId, cq.Message!.MessageId, replyMarkup: null, cancellationToken: cancellationToken);
                await _botClient.AnswerCallbackQueryAsync(cq.Id, cancellationToken: cancellationToken);
                // avval formatni tanlaymiz
                var rows = new[]
                {
                    new [] { InlineKeyboardButton.WithCallbackData("PDF", "param_format:pdf"), InlineKeyboardButton.WithCallbackData("Markdown (MD)", "param_format:md") },
                };
                await _botClient.SendTextMessageAsync(chatId, "Formatni tanlang:", replyMarkup: new InlineKeyboardMarkup(rows), cancellationToken: cancellationToken);
                return;
            }
            if (cq.Data == "help")
            {
                await _botClient.EditMessageReplyMarkupAsync(chatId, cq.Message!.MessageId, replyMarkup: null, cancellationToken: cancellationToken);
                await _botClient.AnswerCallbackQueryAsync(cq.Id, cancellationToken: cancellationToken);
                await _botClient.SendTextMessageAsync(chatId, "/start → Yangi taqdimot → Format (md/pdf) → Mavzuni yozing → Fayl yuboriladi.", cancellationToken: cancellationToken);
                return;
            }
            if (cq.Data == "settings_format")
            {
                await _botClient.EditMessageReplyMarkupAsync(chatId, cq.Message!.MessageId, replyMarkup: null, cancellationToken: cancellationToken);
                await _botClient.AnswerCallbackQueryAsync(cq.Id, cancellationToken: cancellationToken);
                var rows = new[]
                {
                    new [] { InlineKeyboardButton.WithCallbackData("PDF", "settings:set:format:pdf"), InlineKeyboardButton.WithCallbackData("Markdown (MD)", "settings:set:format:md") },
                    new [] { InlineKeyboardButton.WithCallbackData("Bekor qilish", "settings:cancel") }
                };
                await _botClient.SendTextMessageAsync(chatId, "Formatni tanlang:", replyMarkup: new InlineKeyboardMarkup(rows), cancellationToken: cancellationToken);
                return;
            }
            if (cq.Data == "settings_language")
            {
                await _botClient.EditMessageReplyMarkupAsync(chatId, cq.Message!.MessageId, replyMarkup: null, cancellationToken: cancellationToken);
                await _botClient.AnswerCallbackQueryAsync(cq.Id, cancellationToken: cancellationToken);
                var rows = new[]
                {
                    new [] { InlineKeyboardButton.WithCallbackData("O'zbekcha (uz)", "settings:set:language:uz"), InlineKeyboardButton.WithCallbackData("English (en)", "settings:set:language:en") },
                    new [] { InlineKeyboardButton.WithCallbackData("Bekor qilish", "settings:cancel") }
                };
                await _botClient.SendTextMessageAsync(chatId, "Tilni tanlang:", replyMarkup: new InlineKeyboardMarkup(rows), cancellationToken: cancellationToken);
                return;
            }
            if (cq.Data?.StartsWith("settings:set:") == true)
            {
                await _botClient.EditMessageReplyMarkupAsync(chatId, cq.Message!.MessageId, replyMarkup: null, cancellationToken: cancellationToken);
                await _botClient.AnswerCallbackQueryAsync(cq.Id, cancellationToken: cancellationToken);
                // format: settings:set:format:pdf
                var parts = cq.Data.Split(':', 4);
                if (parts.Length == 4)
                {
                    var key = parts[2];
                    var value = parts[3];
                    await _settingsService.SetSettingAsync(chatId, key, value);
                    await _botClient.SendTextMessageAsync(chatId, $"Sozlamalar yangilandi: {key} = {value}", cancellationToken: cancellationToken);
                }
                return;
            }
            if (cq.Data == "settings:cancel")
            {
                await _botClient.EditMessageReplyMarkupAsync(chatId, cq.Message!.MessageId, replyMarkup: null, cancellationToken: cancellationToken);
                await _botClient.AnswerCallbackQueryAsync(cq.Id, cancellationToken: cancellationToken);
                await _botClient.SendTextMessageAsync(chatId, "Sozlamalar bekor qilindi.", cancellationToken: cancellationToken);
                return;
            }
            if (cq.Data?.StartsWith("param_format:") == true)
            {
                await _botClient.EditMessageReplyMarkupAsync(chatId, cq.Message!.MessageId, replyMarkup: null, cancellationToken: cancellationToken);
                await _botClient.AnswerCallbackQueryAsync(cq.Id, cancellationToken: cancellationToken);
                var format = cq.Data.Split(':', 2)[1];
                _cache.Set((chatId, "param_format"), format, TimeSpan.FromHours(6));
                _cache.Set((chatId, "awaiting_topic"), true, TimeSpan.FromHours(1));
                await _botClient.SendTextMessageAsync(chatId, "Endi mavzuni yozing:", cancellationToken: cancellationToken);
                return;
            }
            if (cq.Data == "cancel")
            {
                await _botClient.EditMessageReplyMarkupAsync(chatId, cq.Message!.MessageId, replyMarkup: null, cancellationToken: cancellationToken);
                await _botClient.AnswerCallbackQueryAsync(cq.Id, cancellationToken: cancellationToken);
                _cache.Remove((chatId, "last_topic"));
                await _botClient.SendTextMessageAsync(chatId, "Bekor qilindi. Yangi mavzuni yuborishingiz mumkin.", cancellationToken: cancellationToken);
                return;
            }
        }
    }

    public Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Telegram Update qayta ishlashda xatolik");
        return Task.CompletedTask;
    }
}

// yordamchi
internal static class FileNameUtil
{
    public static string Sanitize(string s)
    {
        foreach (var c in System.IO.Path.GetInvalidFileNameChars())
            s = s.Replace(c, '_');
        if (s.Length > 60) s = s.Substring(0, 60);
        return s;
    }
}

public class ExceptionHandlingUpdateHandler : IUpdateHandler
{
    private readonly ILogger<ExceptionHandlingUpdateHandler> _logger;
    private readonly BotUpdateHandler _inner;

    public ExceptionHandlingUpdateHandler(ILogger<ExceptionHandlingUpdateHandler> logger, BotUpdateHandler inner)
    {
        _logger = logger;
        _inner = inner;
    }

    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        try
        {
            await _inner.HandleUpdateAsync(botClient, update, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update qayta ishlashda xatolik yuz berdi");
            if (update.Message?.Chat.Id is long chatId)
            {
                try
                {
                    await botClient.SendTextMessageAsync(chatId, "Kutilmagan xatolik yuz berdi. Keyinroq urinib ko'ring.", cancellationToken: cancellationToken);
                }
                catch { }
            }
        }
    }

    public Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Global Telegram xatosi");
        return Task.CompletedTask;
    }
}


