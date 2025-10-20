# TelegramSlidesBot

Bu loyiha — Telegram bot bo‘lib, foydalanuvchilardan PDF/quest tipidagi materiallarni qabul qilib, AI yordamida slaydlar yoki mazmuniy qisqacha tavsiflar tayyorlash uchun mo‘ljallangan. Loyihaning maqsadi — hujjatlarni tezda tahlil qilib, slayd shaklida taqdim etish yoki foydalanuvchining so‘roviga binoan mazmun yaratish.

## Nega yaratildi
- PDF yoki boshqa hujjatlarni tezda slayd yoki konspektga aylantirishni avtomatlashtirish.
- Ta’lim va taqdimotlar uchun vaqtni tejash.
- AI yordamida mazmunni tahrirlash va qisqartirish imkoniyati.

## Texnologiyalar
- .NET 8 (C#)
- Microsoft.Extensions.Hosting (Generic Host)
- Telegram.Bot (Telegram API client)
- Polly (HTTP retry va resilience)
- Serilog (loglash)
- QuestPDF (PDF bilan ishlash)
- OpenAI (AI xizmatlari bilan integratsiya)

## Arxitektura (qisqacha)
- `Program.cs` — host va dependency injection (DI) konfiguratsiyasi.
- `Services/` — turli xizmatlar: bot update handling, OpenAI integratsiyasi, PDF pars qilish va boshqalar.
- `appsettings.json` / `appsettings.Secrets.json` — konfiguratsiya va mahalliy maxfiylar.

## Sozlash (secrets)
Iltimos, hech qachon real tokenlarni Git-ga yuklamang. Ikki tavsiya qilingan usul:

1) dotnet user-secrets (mahalliy va xavfsiz, tavsiya qilinadi)

```powershell
# loyihaning ildizida
dotnet user-secrets set "Telegram:BotToken" "<SIZNING_BOT_TOKEN>"
dotnet user-secrets set "OpenAI:ApiKey" "<SIZNING_OPENAI_API_KEY>"
dotnet user-secrets list
```

2) appsettings.Secrets.json (agar dotnet user-secrets ishlatmasangiz)

`appsettings.Secrets.json` faylini loyihangiz ildizida yarating va `.gitignore` ga qo‘shing:

```json
{
	"Telegram": { "BotToken": "YOUR_TELEGRAM_BOT_TOKEN" },
	"OpenAI": { "ApiKey": "YOUR_OPENAI_API_KEY" }
}
```

## Ishga tushirish
Mahalliy (development) uchun:

```powershell
cd path\to\TelegramSlidesBot
# agar user-secrets ishlatayotgan bo'lsangiz, yuqoridagi buyruqlarni bajaring
dotnet run --project .\TelegramSlidesBot.csproj
```

Production / server:
- Muhit o‘zgaruvchilardan foydalaning (CI/CD secrets yoki OS environment variables):

PowerShell misoli:

```powershell
$env:Telegram__BotToken = "<TOKEN>"
$env:OpenAI__ApiKey = "<KEY>"
dotnet run --project .\TelegramSlidesBot.csproj
```

## Qo‘llab-quvvatlash va troubleshooting
- Agar bot ishlamasa, `appsettings` va tokenlarni tekshiring.
- `dotnet build` orqali kompilyatsiya xatolarini ko‘ring.
- OpenAI bilan bog‘liq muammolar bo‘lsa API kalitini tekshiring va HTTP retry sozlamalariga qarang.

## Keyingi qadamlar (takliflar)
- `OpenAIService` ni typed HttpClient sifatida ro‘yxatga olish (AddHttpClient<T>)
- Options validation (DataAnnotations) qo‘shish.
- Production uchun Vault (Azure Key Vault yoki Hashicorp) bilan integratsiya.

---
Agar README formatini o‘zgartirish yoki qo‘shimcha bo‘limlar (misol: deployment, tests) qo‘shishni xohlasangiz, ayting — men kiritib beraman.

TelegramSlidesBot: .NET 8 Telegram bot. Ishga tushirish: appsettings.json ni to'ldiring, so'ng `dotnet run`.

