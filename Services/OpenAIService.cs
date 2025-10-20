using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Caching.Memory;

namespace TelegramSlidesBot.Services;

public class OpenAIService : IAIService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string _apiKey;
    private readonly string _model;

    private const string SystemPrompt = @"Siz taqdimot yaratishda yordam beruvchi AI assistentsiz. Sizga berilgan mavzu asosida o'qituvchi va o'quvchilar uchun A3 formatida PDF slayd tayyorlashingiz kerak.

Slayd yaratishda quyidagi qoidalarga qat'iy amal qiling:
1) Birinchi sahifa: mavzu sarlavhasi va REJA (keyingi slaydlar sarlavhalari ro'yxati) bo'lsin.
2) Har bir REJA bandi uchun alohida slayd yozilsin. Har bir slayd kamida 300–400 so'zli bo'lsin.
3) Matn referatga o'xshash to'liq izohli gaplarda yozilsin; faqat qisqa punktlar emas. Zarur bo'lsa, punkt ishlating, ammo jumlalar to'liq bo'lsin.
4) Har bir muhim formula yoki tushuncha KAMIDA 2 TA amaliy misol bilan tushuntirilsin (matematika, fizika yoki kundalik hayotdan).
5) Kerak bo'lsa, kichik jadval yoki matnli diagramma tavsifi bering (rasm shart emas) va ma'nosini izohlang.
6) Har bir slayd alohida sahifa sifatida to'liq yozilsin; konspekt emas.
7) Oxirgi slayd sarlavhasi ""Xulosa"" bo'lsin va mavzuni umumlashtirib yozing (2–4 band, har biri 2–3 gapdan iborat).
8) A3 taqdimot uslubi: sarlavha katta, asosiy matn aniq va o'qilishi oson.

Format:
# Mavzu va Reja
- Reja bandi 1
- Reja bandi 2
...

# [Reja bandi 1 sarlavhasi]
Paragraf-paragraf to'liq izoh (200–300 so'z, 2+ misol keltiring)

# [Reja bandi 2 sarlavhasi]
...

# Xulosa
Paragraf-paragraf umumlashtirish.";


    private const string MagicSystemPrompt = @"Siz 'Magic Slides' uslubida zamonaviy, ixcham va ta'sirchan taqdimot yaratadigan AI assistentsiz.

Qoidalar:
1) Chiqish formati tanloviga rioya qiling: agar 'md' bo'lsa qat'iy markdown; agar 'pdf' bo'lsa markdown belgilarini ishlatmang, sarlavha va punktlarni oddiy matnda bering. Hech qanday qo'shimcha izoh matni qaytarmang.
2) 10–12 slaydli tuzilma: Sarlavha → Muammo → Maqsad → Yechim g'oyasi → Metod/Arxitektura → Ma'lumotlar → Tajriba/Natijalar → Tahlil → Cheklovlar → Xulosa → Keyingi ishlar.
3) Har bir slayd 3–5 ta juda qisqa, mazmunli punktlardan iborat bo'lsin (har bir punkt ≤ 12 so'z).
4) Kerakli joyda 'Vizual g'oya:' qismi bilan grafik, jadval yoki diagramma g'oyasini taklif qiling.
5) Har bir slayd uchun 'Speaker notes:' bo'limida 1–2 qisqa gaplik izoh yozing.
6) Til: foydalanuvchi so'ragan til (default: o'zbek). Terminlar aniq va sodda.

Format:
# Sarlavha
- Mavzu nomi
- Muallif/loyiha

# [Slayd nomi]
- Punkt 1
- Punkt 2
- Punkt 3
Vizual g'oya: [qisqa tavsif]
Speaker notes: [1–2 gap]

# Xulosa
- 3–4 punkt
Speaker notes: [1 gap]
";



    private readonly IMemoryCache _cache;

    public OpenAIService(IOptions<OpenAIOptions> options, IHttpClientFactory httpClientFactory, IMemoryCache cache)
    {
        var value = options.Value;
        _httpClientFactory = httpClientFactory;
        _cache = cache;
        _apiKey = value.ApiKey;
        _model = string.IsNullOrWhiteSpace(value.Model) ? "gpt-4o-mini" : value.Model!;
    }

    public async Task<string> GenerateSlidesMarkdownAsync(string topic, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue((topic, _model), out string cached))
            return cached;

        using var client = _httpClientFactory.CreateClient("openai");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        // Minimal parametrlar: faqat mavzu (ixtiyoriy: tilni alohida qo'shishingiz mumkin)

        var payload = new
        {
            model = _model,
            temperature = 0.3,
            max_tokens = 5000,
            messages = new object[]
            {
                new { role = "system", content = SystemPrompt + "\n\nQo'shimcha talab: agar mavzu dasturlash bo'lsa (C#, Python, JS va boshqalar), har bir muhim tushuncha uchun 1–2 ta KOD BLOKI bilan juda QISQA, ishlaydigan misol keltiring. Kod bloklarini markdown formatida yozing (```til ... ```)." },
                new { role = "user", content = $"Mavzu: **{topic}**" }
            }
        };

        var json = JsonSerializer.Serialize(payload);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("https://api.openai.com/v1/chat/completions", content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            // Fallback model if provided
            var fallbackModel = _model == "gpt-4o-mini" ? "gpt-4o" : null;
            if (fallbackModel != null)
            {
                var payloadFallback = new
                {
                    model = fallbackModel,
                    temperature = 0.3,
                    max_tokens = 5000,
                    messages = new object[]
                    {
                        new { role = "system", content = SystemPrompt },
                        new { role = "user", content = $"Mavzu: **{topic}**" }
                    }
                };
                var jsonFb = JsonSerializer.Serialize(payloadFallback);
                using var contentFb = new StringContent(jsonFb, Encoding.UTF8, "application/json");
                using var respFb = await client.PostAsync("https://api.openai.com/v1/chat/completions", contentFb, cancellationToken);
                respFb.EnsureSuccessStatusCode();
                await using var st2 = await respFb.Content.ReadAsStreamAsync(cancellationToken);
                using var doc2 = await JsonDocument.ParseAsync(st2, cancellationToken: cancellationToken);
                var msg2 = doc2.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                if (!string.IsNullOrWhiteSpace(msg2))
                {
                    _cache.Set((topic, fallbackModel), msg2!, TimeSpan.FromMinutes(15));
                    return msg2!;
                }
            }
            response.EnsureSuccessStatusCode();
        }
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = doc.RootElement;
        var choices = root.GetProperty("choices");
        if (choices.GetArrayLength() > 0)
        {
            var message = choices[0].GetProperty("message").GetProperty("content").GetString();
            if (!string.IsNullOrWhiteSpace(message))
            {
                _cache.Set((topic, _model), message!, TimeSpan.FromMinutes(15));
                return message!;
            }
        }
        return "# Xulosa\n- Ma'lumot topilmadi";
    }

    public async Task<string> GenerateMagicSlidesMarkdownAsync(string topic, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue((topic, _model, "magic"), out string cached))
            return cached;

        using var client = _httpClientFactory.CreateClient("openai");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        string? format = _cache.Get<string>((topic, "param_format")); // 'md' yoki 'pdf'
        string? language = _cache.Get<string>((topic, "param_language"));

        var extra = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(format)) extra.AppendLine($"Chiqish formati: {format}.");
        if (!string.IsNullOrWhiteSpace(language)) extra.AppendLine($"Til: {language}.");

        var payload = new
        {
            model = _model,
            temperature = 0.4,
            max_tokens = 4500,
            messages = new object[]
            {
                new { role = "system", content = MagicSystemPrompt },
                new { role = "user", content = $"Mavzu: **{topic}**\n{extra}" }
            }
        };

        var json = JsonSerializer.Serialize(payload);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("https://api.openai.com/v1/chat/completions", content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var fallbackModel = _model == "gpt-4o-mini" ? "gpt-4o" : null;
            if (fallbackModel != null)
            {
                var payloadFallback = new
                {
                    model = fallbackModel,
                    temperature = 0.4,
                    max_tokens = 4500,
                    messages = new object[]
                    {
                        new { role = "system", content = MagicSystemPrompt },
                        new { role = "user", content = $"Mavzu: **{topic}**\n{extra}" }
                    }
                };
                var jsonFb = JsonSerializer.Serialize(payloadFallback);
                using var contentFb = new StringContent(jsonFb, Encoding.UTF8, "application/json");
                using var respFb = await client.PostAsync("https://api.openai.com/v1/chat/completions", contentFb, cancellationToken);
                respFb.EnsureSuccessStatusCode();
                await using var st2 = await respFb.Content.ReadAsStreamAsync(cancellationToken);
                using var doc2 = await JsonDocument.ParseAsync(st2, cancellationToken: cancellationToken);
                var msg2 = doc2.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                if (!string.IsNullOrWhiteSpace(msg2))
                {
                    _cache.Set((topic, fallbackModel, "magic"), msg2!, TimeSpan.FromMinutes(15));
                    return msg2!;
                }
            }
            response.EnsureSuccessStatusCode();
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = doc.RootElement;
        var choices = root.GetProperty("choices");
        if (choices.GetArrayLength() > 0)
        {
            var message = choices[0].GetProperty("message").GetProperty("content").GetString();
            if (!string.IsNullOrWhiteSpace(message))
            {
                _cache.Set((topic, _model, "magic"), message!, TimeSpan.FromMinutes(15));
                return message!;
            }
        }
        return "# Xulosa\n- Ma'lumot topilmadi";
    }
}


