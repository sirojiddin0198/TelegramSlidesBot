using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Polly;
using Polly.Extensions.Http;
using Microsoft.Extensions.Caching.Memory;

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
                services.Configure<OpenAIOptions>(context.Configuration.GetSection("OpenAI"));

                // Konfiguratsiya tekshiruvi: zarur credential'lar mavjudligini oldindan tekshirish
                var botSection = context.Configuration.GetSection("Telegram");
                if (string.IsNullOrWhiteSpace(botSection["BotToken"]))
                {
                    throw new InvalidOperationException("Telegram:BotToken konfiguratsiyalashmagan. Iltimos appsettings.json yoki ENV ga Telegram:BotToken qo'shing.");
                }

                var openAiSection = context.Configuration.GetSection("OpenAI");
                if (string.IsNullOrWhiteSpace(openAiSection["ApiKey"]))
                {
                    Log.Warning("OpenAI:ApiKey mavjud emas — AI xizmatlari ishlamaydi.");
                }

                services.AddMemoryCache();

                services.AddSingleton<Services.IUserSettingsService, Services.UserSettingsService>();

                // OpenAI HttpClient: BaseAddress, Authorization va yaxshilangan retry (jitter) bilan
                services.AddHttpClient("openai", (sp, client) =>
                {
                    var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<OpenAIOptions>>().Value;
                    client.BaseAddress = new Uri("https://api.openai.com/");
                    if (!string.IsNullOrWhiteSpace(opts.ApiKey))
                    {
                        client.DefaultRequestHeaders.Authorization =
                            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", opts.ApiKey);
                    }
                    client.Timeout = TimeSpan.FromSeconds(60);
                })
                .SetHandlerLifetime(TimeSpan.FromMinutes(5))
                .AddPolicyHandler(GetRetryPolicy())
                .AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(60)));

                services.AddSingleton<ITelegramBotClient>(sp =>
                {
                    var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<BotOptions>>().Value;
                    return new TelegramBotClient(options.BotToken);
                });

                services.AddSingleton<Services.BotUpdateHandler>();
                services.AddSingleton<IUpdateHandler, Services.ExceptionHandlingUpdateHandler>();
                services.AddSingleton<Services.IAIService, Services.OpenAIService>();
                services.AddSingleton<Services.IPdfService, Services.QuestPdfService>();

                services.AddHostedService<Services.BotHostedService>();
                services.AddHostedService<Services.TempFilesCleanupService>();
            })
            .Build();

        await host.RunAsync();
    }

    private static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy()
    {
        var jitterer = new Random();
        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(r => (int)r.StatusCode == 429)
            .WaitAndRetryAsync(3, retryAttempt =>
                TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)) + TimeSpan.FromMilliseconds(jitterer.Next(0, 1000))
            );
    }

}

public sealed class BotOptions
{
    public string BotToken { get; set; } = string.Empty;
}

public sealed class OpenAIOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string? Model { get; set; }
}


