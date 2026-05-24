using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Telegram.Bot;
using Telegram.Bot.Polling;

namespace TelegramSlidesBot;

public class Program
{
    public static async Task Main(string[] args)
    {
        Log.Logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .CreateLogger();

        using IHost host = Host.CreateDefaultBuilder(args)
            .UseSerilog()
            .ConfigureAppConfiguration((context, config) =>
            {
            config.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
                .AddJsonFile($"appsettings.{context.HostingEnvironment.EnvironmentName}.json", optional: true, reloadOnChange: true)
                .AddJsonFile("appsettings.Secrets.json", optional: true, reloadOnChange: true)
                .AddEnvironmentVariables();
            })
            .ConfigureServices((context, services) =>
            {
                services.Configure<BotOptions>(context.Configuration.GetSection("Telegram"));
                services.Configure<AnthropicOptions>(context.Configuration.GetSection("Anthropic"));

                var botSection = context.Configuration.GetSection("Telegram");
                if (string.IsNullOrWhiteSpace(botSection["BotToken"]))
                {
                    throw new InvalidOperationException("Telegram:BotToken konfiguratsiyalashmagan. Iltimos appsettings.json yoki ENV ga Telegram:BotToken qo'shing.");
                }

                var anthropicSection = context.Configuration.GetSection("Anthropic");
                if (string.IsNullOrWhiteSpace(anthropicSection["ApiKey"]))
                {
                    Log.Warning("Anthropic:ApiKey mavjud emas — AI xizmatlari ishlamaydi.");
                }

                services.AddMemoryCache();

                services.AddSingleton<Services.IUserSettingsService, Services.UserSettingsService>();

                services.AddSingleton<ITelegramBotClient>(sp =>
                {
                    var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<BotOptions>>().Value;
                    return new TelegramBotClient(options.BotToken);
                });

                services.AddSingleton<Services.BotUpdateHandler>();
                services.AddSingleton<IUpdateHandler, Services.ExceptionHandlingUpdateHandler>();
                services.AddSingleton<Services.IAIService, Services.ClaudeAIService>();
                services.AddSingleton<Services.IPdfService, Services.QuestPdfService>();

                services.AddHostedService<Services.BotHostedService>();
                services.AddHostedService<Services.TempFilesCleanupService>();
            })
            .Build();

        await host.RunAsync();
    }
}

public sealed class BotOptions
{
    public string BotToken { get; set; } = string.Empty;
}

public sealed class AnthropicOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string? Model { get; set; }
}
