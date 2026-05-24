using Anthropic;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace TelegramSlidesBot.Services;

public class ClaudeAIService : IAIService
{
    private readonly AnthropicClient _client;
    private readonly string _model;
    private readonly IMemoryCache _cache;

    private const string SystemPrompt = @"Siz taqdimot yaratishda yordam beruvchi AI assistentsiz. Sizga berilgan mavzu asosida o'qituvchi va o'quvchilar uchun A3 formatida PDF slayd tayyorlashingiz kerak.

Slayd yaratishda quyidagi qoidalarga qat'iy amal qiling:
1) Birinchi sahifa: mavzu sarlavhasi va REJA (keyingi slaydlar sarlavhalari ro'yxati) bo'lsin.
2) Har bir REJA bandi uchun alohida slayd yozilsin. Har bir slayd kamida 300-400 so'zli bo'lsin.
3) Matn referatga o'xshash to'liq izohli gaplarda yozilsin; faqat qisqa punktlar emas. Zarur bo'lsa, punkt ishlating, ammo jumlalar to'liq bo'lsin.
4) Har bir muhim formula yoki tushuncha KAMIDA 2 TA amaliy misol bilan tushuntirilsin (matematika, fizika yoki kundalik hayotdan).
5) Kerak bo'lsa, kichik jadval yoki matnli diagramma tavsifi bering (rasm shart emas) va ma'nosini izohlang.
6) Har bir slayd alohida sahifa sifatida to'liq yozilsin; konspekt emas.
7) Oxirgi slayd sarlavhasi ""Xulosa"" bo'lsin va mavzuni umumlashtirib yozing (2-4 band, har biri 2-3 gapdan iborat).
8) A3 taqdimot uslubi: sarlavha katta, asosiy matn aniq va o'qilishi oson.

Format:
# Mavzu va Reja
- Reja bandi 1
- Reja bandi 2
...

# [Reja bandi 1 sarlavhasi]
Paragraf-paragraf to'liq izoh (200-300 so'z, 2+ misol keltiring)

# [Reja bandi 2 sarlavhasi]
...

# Xulosa
Paragraf-paragraf umumlashtirish.

Qo'shimcha talab: agar mavzu dasturlash bo'lsa (C#, Python, JS va boshqalar), har bir muhim tushuncha uchun 1-2 ta KOD BLOKI bilan juda QISQA, ishlaydigan misol keltiring. Kod bloklarini markdown formatida yozing (```til ... ```).";

    public ClaudeAIService(IOptions<AnthropicOptions> options, IMemoryCache cache)
    {
        var value = options.Value;
        _cache = cache;
        _client = new AnthropicClient { ApiKey = value.ApiKey };
        _model = string.IsNullOrWhiteSpace(value.Model) ? "claude-opus-4-7" : value.Model!;
    }

    public async Task<string> GenerateSlidesMarkdownAsync(string topic, CancellationToken cancellationToken)
    {
        var cacheKey = (topic, _model);
        if (_cache.TryGetValue(cacheKey, out string? cached) && cached != null)
            return cached;

        var sb = new System.Text.StringBuilder();

        var parameters = new MessageCreateParams
        {
            Model = _model,
            MaxTokens = 8192,
            System = SystemPrompt,
            Messages = [new() { Role = Role.User, Content = $"Mavzu: **{topic}**" }]
        };

        await foreach (var ev in _client.Messages.CreateStreaming(parameters).WithCancellation(cancellationToken))
        {
            if (ev.TryPickContentBlockDelta(out var delta) &&
                delta.Delta.TryPickText(out var text))
            {
                sb.Append(text.Text);
            }
        }

        var result = sb.ToString();
        if (!string.IsNullOrWhiteSpace(result))
            _cache.Set(cacheKey, result, TimeSpan.FromMinutes(15));

        return string.IsNullOrWhiteSpace(result) ? "# Xulosa\n- Ma'lumot topilmadi" : result;
    }
}
