# Field Event Management System

מערכת לניהול אירועי שטח: מקור חיצוני → Agent → שרת מרכזי → SQL Server → סדרן/טכנאי בזמן אמת.

**מסמך הארכיטקטורה (מסמך ההגשה):** [docs/architecture.docx](docs/architecture.docx) – קובץ Word להורדה. המסמך כולל תרשימים, רכיבים, ה-Agent, State Machine, מודל נתונים, אבטחה, התנהגות בכשל, trade-offs, בונוס Offline, וסעיף שימוש בכלי AI.

לעיון בדפדפן יש עותק באותו תוכן: [docs/architecture.md](docs/architecture.md) (קפיצה ל[שימוש בכלי AI](docs/architecture.md#10-שימוש-בכלי-ai) ול[פריטים פתוחים](docs/architecture.md#ה-ידוע-ופתוח)). אם יש הבדל בין השניים, קובץ ה-Word הוא הקובע.

## סטטוס

ה-Flow ממומש מקצה לקצה: מקור חתום → Agent → שרת → SQL Server → SignalR → מסך הסדרן.

| רכיב | מצב |
|---|---|
| קליטה ב-Agent: אימות HMAC, ולידציה, נרמול | ממומש |
| Outbox ב-SQLite, retry עם backoff, circuit breaker, DeadLetter, health check | ממומש |
| API: אימות Agent, idempotency, שמירה בטרנזקציה, שידור SignalR אחרי commit | ממומש |
| State Machine (מעברים, הרשאות, היסטוריה, `ChangePriority`) | ממומש ב-Domain; הפעולות טרם מחוברות ל-API |
| התחברות (JWT), רשימת אירועים, migrations, משתמשי דמו | ממומש |
| מסך התחברות ומסך סדרן עם רשימה חיה (Angular) | ממומש |
| מסך טכנאי; הקצאה וסטטוס טכנאים במסך הסדרן | שלד |
| `MqttAdapter`, `FilePollingAdapter`, `WebPushNotifier`, `ClaimRequest` | stubs מתועדים |
| Web Push לסדרן כשהדפדפן סגור | מתוכנן ומחובר עד ה-stub; הנימוק במסמך, סעיף 2.5 |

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
scripts/                      תעודות מקומיות, שליחת אירוע ובדיקות E2E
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

אחרי עדכון קוד (למשל `git pull`) יש להריץ שוב עם `--build`. בלעדיו עולה ה-image הקודם.

- Api וממשק: https://localhost:7000 (בדיקת תקינות: `/health`)
- Agent: https://localhost:7001 (`/health`)

בהרצה הראשונה נוצרים בתיקייה `certs/` CA מקומי ותעודות. כדי שהדפדפן לא יציג אזהרה (Windows):

```powershell
certutil -user -addstore Root certs\ca.crt
# להסרה בסיום:
certutil -user -delstore Root "FieldEvents Local Dev CA"
```

מפתח ה-CA נמחק מיד לאחר חתימת התעודות. ליצירה מחדש: מוחקים את `certs/`.

## הדגמת ה-Flow

אחרי `docker compose up`, בחלון נוסף:

```powershell
docker compose run --rm e2e                  # תרחיש מלא, כולל האזנה ל-SignalR כמו דפדפן של סדרן
docker compose run --rm send                 # שליחת אירוע חתום אחד (openssl + curl)
docker compose run --rm send A-1001          # עם externalId קבוע: שליחה חוזרת לא יוצרת כפילות
docker compose logs -f agent api
```

**השבתת השרת:** אירועים ממתינים ב-Outbox ונמסרים כשהוא חוזר.

```powershell
docker compose stop api
docker compose run --rm send                 # עדיין 202
docker compose run --rm e2e health           # pending > 0
docker compose start api                     # המסירה מתחדשת תוך כדקה
```

משתמשי דמו (Development בלבד): `dispatcher`, `tech1`, `tech2`. הסיסמה היא `DEMO_USERS_PASSWORD` מ-`.env` (ברירת מחדל: `ChangeMe_Demo_1`).

## מסך הסדרן

נכנסים ל-https://localhost:7000 כ-`dispatcher`, ושולחים אירוע (`docker compose run --rm send`). הוא מופיע בלי רענון.

- הרשימה נטענת מה-API בלבד; התראת SignalR רק מבקשת לטעון אותה מחדש.
- מיון לפי זמן ההתרחשות. אירוע שנקלט באיחור (למשל אחרי השבתה) מסומן, וכל אירוע שנוסף מודגש עד שהסדרן מאשר.
- כשהחיבור החי מנותק המסך אומר זאת, טוען כל 15 שניות, ומתחבר מחדש לבד.
- ה-token תקף 60 דקות ואין חידוש אוטומטי: כשהשרת דוחה אותו חוזרים למסך ההתחברות.

![התחברות](docs/screenshots/01-login.png)
![רשימת האירועים](docs/screenshots/02-dispatcher.png)
![אירוע חדש בזמן אמת](docs/screenshots/03-live-event.png)
![השרת אינו זמין](docs/screenshots/04-server-down.png)
![התאוששות](docs/screenshots/05-recovered.png)

הצילומים נוצרים מהמערכת הרצה: `node scripts/screenshots.mjs` (Node 22+ ו-Edge או Chrome). הסקריפט שולח אירועי דמו ועוצר ומפעיל את ה-Api.

### חוזה המקור

`POST https://<agent>/sources/{sourceId}/events`

| Header | ערך |
|---|---|
| `X-Timestamp` | Unix seconds, עד 5 דקות משעון ה-Agent |
| `X-Signature` | `hex(HMAC-SHA256(secret, timestamp + "." + body))` |

| שדה ב-body | הערה |
|---|---|
| `title` | חובה, עד 200 תווים |
| `externalId` | מומלץ. בלעדיו המפתח נגזר מתוכן ההודעה, ו-`occurredAt` חובה |
| `occurredAt` | ISO 8601 עם offset |
| `priority` | `Low`, `Normal` (ברירת מחדל), `High`, `Critical`. ערך אחר נדחה |
| `description`, `location` | רשות, עד 4000 ו-400 תווים |

תשובות: `202` נשמר (טרם נמסר) · `400` הודעה לא תקינה · `401` אימות נכשל (הסיבה בלוג) · `411` / `413` אורך חסר או מעל 64KB. מקור שלא קיבל `202` אחראי לשלוח שוב.

## הרצה מקומית בלי Docker

דרושים: .NET 10 SDK, Node.js (‎22.22.3+‎ או ‎24.15+‎), SQL Server או LocalDB.

```powershell
dotnet dev-certs https --trust

dotnet user-secrets set "AgentAuth:ApiKey" "<key>" --project src/FieldEvents.Api
dotnet user-secrets set "Server:ApiKey"    "<key>" --project src/FieldEvents.Agent
dotnet user-secrets set "SourceSecrets:sensor01" "<secret>" --project src/FieldEvents.Agent
dotnet user-secrets set "Seed:DemoPassword" "<password>" --project src/FieldEvents.Api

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
