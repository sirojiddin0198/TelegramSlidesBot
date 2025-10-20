using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;

namespace TelegramSlidesBot.Services;

public interface IAIService
{
    Task<string> GenerateSlidesMarkdownAsync(string topic, CancellationToken cancellationToken);
}

public interface IPdfService
{
    Task<string> CreateSlidesPdfAsync(string slidesMarkdown, string topic, CancellationToken cancellationToken);
}

public class BotHostedService : BackgroundService
{
    private readonly ILogger<BotHostedService> _logger;
    private readonly ITelegramBotClient _botClient;
    private readonly IUpdateHandler _updateHandler;

    public BotHostedService(ILogger<BotHostedService> logger, ITelegramBotClient botClient, IUpdateHandler updateHandler)
    {
        _logger = logger;
        _botClient = botClient;
        _updateHandler = updateHandler;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var me = await _botClient.GetMeAsync(cancellationToken: stoppingToken);
        _logger.LogInformation("Bot ishga tushdi: {Username}", me.Username);

        _botClient.StartReceiving(
            updateHandler: _updateHandler,
            receiverOptions: new ReceiverOptions
            {
                AllowedUpdates = Array.Empty<Telegram.Bot.Types.Enums.UpdateType>()
            },
            cancellationToken: stoppingToken
        );
    }
}

public class TempFilesCleanupService : BackgroundService
{
    private readonly ILogger<TempFilesCleanupService> _logger;
    public TempFilesCleanupService(ILogger<TempFilesCleanupService> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                string temp = Path.GetTempPath();
                foreach (var file in Directory.EnumerateFiles(temp, "slides_*.pdf"))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        if (info.Exists && info.CreationTimeUtc < DateTime.UtcNow.AddHours(-24))
                        {
                            info.Delete();
                        }
                    }
                    catch {}
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Temp fayllarni tozalashda xatolik");
            }
            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }
}


