using Microsoft.Extensions.Caching.Memory;
using System.Threading.Tasks;

namespace TelegramSlidesBot.Services;

public class UserSettings
{
    public string Format { get; set; } = "pdf"; // pdf | md
    public string Language { get; set; } = "uz"; // uz | en
}

public interface IUserSettingsService
{
    Task<UserSettings> GetSettingsAsync(long chatId);
    Task SetSettingAsync(long chatId, string key, string value);
}

public class UserSettingsService : IUserSettingsService
{
    private readonly IMemoryCache _cache;

    public UserSettingsService(IMemoryCache cache)
    {
        _cache = cache;
    }

    public Task<UserSettings> GetSettingsAsync(long chatId)
    {
        var settings = _cache.Get<UserSettings>(GetKey(chatId));
        if (settings is null)
        {
            settings = new UserSettings();
            _cache.Set(GetKey(chatId), settings, TimeSpan.FromDays(30));
        }
        return Task.FromResult(settings);
    }

    public Task SetSettingAsync(long chatId, string key, string value)
    {
        var settings = _cache.Get<UserSettings>(GetKey(chatId)) ?? new UserSettings();
        switch (key.ToLowerInvariant())
        {
            case "format":
                settings.Format = value;
                break;
            case "language":
            case "lang":
                settings.Language = value;
                break;
            default:
                break;
        }
        _cache.Set(GetKey(chatId), settings, TimeSpan.FromDays(30));
        return Task.CompletedTask;
    }

    private static string GetKey(long chatId) => $"usersettings:{chatId}";
}
