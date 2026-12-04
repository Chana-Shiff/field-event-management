# Field Event Management System

מערכת לניהול אירועי שטח: מקור חיצוני → Agent → שרת מרכזי → SQL Server → סדרן/טכנאי בזמן אמת.

## סטטוס

ה-State Machine ממומש ב-Domain עם Unit Tests. ה-Flow מקצה לקצה עדיין אינו ממומש: פעולות עסקיות ב-API מחזירות `501 Not Implemented`.

| רכיב | מצב |
|---|---|
| שכבות, חוזים, interfaces, מודל EF Core | קיים |
| ניתוב התראות (`NotificationDispatcher`), Presence, אימות JWT ו-Agent API Key | קיים |
| State Machine (מעברים, הרשאות, היסטוריה, `ChangePriority`) | ממומש ב-Domain; טרם מחובר ל-API |
| קליטה ב-Agent, HMAC, Outbox, שמירה ב-DB | stubs |
| התחברות ומסך סדרן | stubs |
| `MqttAdapter`, `FilePollingAdapter`, `WebPushNotifier`, `ClaimRequest` | stubs מתועדים |
| Migrations | טרם נוצרו |

## מבנה

```
src/
  FieldEvents.Domain          ישויות ו-State Machine (ללא תלויות)
  FieldEvents.Application     use cases ו-ports
  FieldEvents.Infrastructure  EF Core, notifiers, JWT
  FieldEvents.Api             REST, SignalR Hub, אימות; מגיש את Angular
  FieldEvents.Agent           Worker: adapters, pipeline, outbox
  FieldEvents.Contracts       DTOs משותפים ל-Agent ול-Api
tests/FieldEvents.Tests       Unit Tests
web/                          Angular
docker/, docker-compose.yml   הרצה בקונטיינרים
scripts/                      תעודות מקומיות ובדיקת build
```

כלל התלויות: `Api → Infrastructure → Application → Domain`.

## State Machine

הכללים נמצאים במקום אחד: [`EventTransitions`](src/FieldEvents.Domain/Events/EventTransitions.cs). צירוף של מצב ו-trigger שאינו בטבלה חסום. (D = סדרן, T = הטכנאי המוקצה)

| ממצב | Trigger | למצב | מבצע |
|---|---|---|---|
| New | Assign, ApproveClaim | Assigned | D |
| Assigned, InProgress, OnHold | Reassign | Assigned | D |
| Assigned | Start | InProgress | T |
| InProgress | Hold | OnHold | T |
| OnHold | Resume | InProgress | T |
| InProgress | Complete | Closed | T |
| כל מצב שאינו סופי | Close | Closed | D |
| כל מצב שאינו סופי | Cancel | Cancelled | D |

`Closed` ו-`Cancelled` סופיים. כל שינוי מוסיף רשומת היסטוריה (זמן ומשתמש) באותה פעולה.

## הרצה עם Docker (מומלץ)

דרוש: Docker Desktop.

> **ההרצה הראשונה עשויה להימשך זמן רב.** Docker מוריד images גדולים (‎.NET SDK, ‏ASP.NET, ‏SQL Server, ‏Node), בהיקף של כמה ג'יגה-בייטים. ההרצות הבאות משתמשות במה שכבר ירד. כשהחיבור איטי או שאין Docker, אפשר להשתמש ב[הרצה המקומית](#הרצה-מקומית-בלי-docker).

```powershell
copy .env.example .env
docker compose up --build
```

- Api וממשק: https://localhost:7000 (בדיקת תקינות: `/health`)
- Agent: https://localhost:7001 (`/health`)

בהרצה הראשונה נוצרים בתיקייה `certs/` CA מקומי ותעודות. כדי שהדפדפן לא יציג אזהרה (Windows):

```powershell
certutil -user -addstore Root certs\ca.crt
# להסרה בסיום:
certutil -user -delstore Root "FieldEvents Local Dev CA"
```

מפתח ה-CA נמחק מיד לאחר חתימת התעודות. ליצירה מחדש: מוחקים את `certs/`.

## הרצה מקומית בלי Docker

דרושים: .NET 10 SDK, Node.js (‎22.22.3+‎ או ‎24.15+‎), SQL Server או LocalDB.

```powershell
dotnet dev-certs https --trust

dotnet user-secrets set "AgentAuth:ApiKey" "<key>" --project src/FieldEvents.Api
dotnet user-secrets set "Server:ApiKey"    "<key>" --project src/FieldEvents.Agent
dotnet user-secrets set "SourceSecrets:sensor01" "<secret>" --project src/FieldEvents.Agent

dotnet run --project src/FieldEvents.Api      # https://localhost:7000
dotnet run --project src/FieldEvents.Agent    # https://localhost:7001
```

ה-connection string נמצא ב-`src/FieldEvents.Api/appsettings.Development.json` (ברירת מחדל: LocalDB). אפשר לדרוס אותו במשתנה `ConnectionStrings__Default`.

ממשק בפיתוח:

```powershell
cd web
npm install
npm start      # http://localhost:4200, עם proxy ל-Api
```

כדי להגיש את הממשק מה-Api: `npm run build`, ואז להעתיק את `web/dist/web/browser` אל `src/FieldEvents.Api/wwwroot`.

## Build ובדיקות

```powershell
dotnet build FieldEventManagement.slnx
dotnet test  FieldEventManagement.slnx
```

בדיקה מלאה עם לוג (`build-logs/verify.log`):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\verify.ps1
```

## סודות

אין סודות ב-Git. `.env`, תעודות, מפתחות וקובצי SQLite מוחרגים. `sources.json` מכיל רק הפניה (`secretRef`) לסוד. הערכים ב-`.env.example` הם placeholders להרצה מקומית בלבד.
