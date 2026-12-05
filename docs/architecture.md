# מסמך ארכיטקטורה

**Field Event Management System** · מערכת לניהול אירועי שטח

> המסמך מתאר את הארכיטקטורה ואת מצב המימוש בריפו. מה שממומש, מה שהוא Skeleton ומה שמתוכנן בלבד מסומן במפורש (סעיף 0). הוראות הרצה: [README](../README.md).

## תוכן עניינים
0. תקציר מנהלים
1. תרשים ארכיטקטורה
2. רכיבי המערכת ותפקידם (כולל real-time והתראות)
3. ה-Agent בפירוט
4. State Machine
5. מודל נתונים
6. אבטחה ואימות
7. התנהגות בעת כשל
8. Trade-offs ובחירות טכנולוגיות
9. בונוס: תמיכה ב-Offline
10. שימוש בכלי AI

---

## 0. תקציר מנהלים

**הבעיה.** תיאום טלפוני של אירועי שטח גורם לעיכובים, אובדן מידע וחוסר שקיפות.

**הפתרון.** Agent עצמאי קולט אירועים ממקורות חיצוניים ומבטיח שלא יאבדו. שרת מרכזי מנהל את מחזור החיים, ההרשאות וההתראות. ממשק Angular משרת סדרן וטכנאי בזמן אמת.

**העיקרון המוביל: ה-DB הוא מקור האמת. התראה רק מודיעה על שינוי, והמערכת לא מסתמכת על כך שתגיע.** לקוח שמתחבר מחדש טוען את המצב מה-API, ולכן כשל בהתראה לעולם אינו אובדן מידע.

| החלטה מרכזית | למה | המחיר שאנו משלמים |
|---|---|---|
| Agent כתהליך נפרד (.NET 10 Worker) | קליטה ממשיכה גם כשהשרת אינו זמין | עוד רכיב לפריסה ולניטור |
| Outbox מקומי + idempotency | אי-אבדן אירועים בלי תשתית תורים | כתיבה לדיסק בכל אירוע |
| HTTPS REST בין Agent לשרת | פשוט, שקוף, קל לדיבוג | תלות סינכרונית, שמנוטרלת ע"י ה-Outbox |
| SignalR למחובר, Web Push לדפדפן סגור | תקנים פתוחים ופתרון מובנה | Presence בזיכרון מתאים למופע שרת יחיד |
| טבלת מעברים סטטית ב-Domain | שקופה ונבדקת בבידוד | שינוי זרימה מחייב deploy |
| Clean Architecture "קלה" | גבולות שהקומפיילר אוכף, בלי טקס מיותר | יותר פרויקטים, ומיפוי ידני |

**היקף המימוש בהגשה:**

| רמה | מה כלול |
|---|---|
| **ממומש E2E ונבדק** | מקור חיצוני (סקריפט עם HMAC) → Agent (`HttpWebhookAdapter`, Outbox, retry) → API (אימות Agent, idempotency) → SQL Server → SignalR → מסך סדרן עם התחברות ורשימה חיה |
| **ממומש ונבדק ב-Unit Tests** | State Machine עם כל המעברים, ההרשאות וההיסטוריה; כללי ה-Outbox (retry, עצירת תור, DeadLetter) |
| **Skeleton** (מבנה, interfaces, stubs; ה-API מחזיר `501`) | `MqttAdapter`, `FilePollingAdapter`; `ClaimRequest` ורשימת אירועים פנויים; הקצאה, העברה, סגירה, ביטול ושינוי עדיפות דרך ה-API והמסך; פרטי אירוע ותצוגת היסטוריה; מסך טכנאי; הערות; לוח סטטוס טכנאים; התראה לטכנאי; `WebPushNotifier` ו-`PushSubscriptions` |
| **תכנון בלבד** | Service Worker ומסירת Web Push; rate limiting; Offline (בונוס); סקייל-אאוט; פריסת Edge; שדרוגי פרודקשן |

לוגיקת המעברים (למשל `Assign` ו-`Reassign`) ו-`ChangePriority` ממומשות ונבדקות ב-Domain. מה שנשאר Skeleton הוא ה-use case שמסביבן: API, מסך והתראה.

**מספרים:** 198 Unit Tests עוברים; בדיקת E2E אוטומטית (21 בדיקות, כולל האזנה ל-SignalR, כפילויות והשבתת שרת); בדיקת דפדפן אוטומטית שמצלמת את מסך הסדרן ל-README.

---

## 1. תרשים ארכיטקטורה

### 1.1 מבט מערכת

```mermaid
flowchart TB
    subgraph SRC["External Sources"]
        S1["Sensor"]
        S2["External / Legacy System"]
        S3["Manual Report"]
    end

    subgraph AGENT["Agent - .NET 10 Worker Service"]
        AD["Source Adapters<br/>HttpWebhook - implemented<br/>Mqtt, FilePolling - stubs"]
        PL["Pipeline<br/>Authenticate, Validate, Normalize"]
        OB[("SQLite<br/>Outbox + DeadLetter")]
        DSP["Outbox Dispatcher<br/>retry, backoff, circuit breaker"]
        AD --> PL --> OB --> DSP
    end

    subgraph SERVER["Central Server - ASP.NET Core"]
        API["Api<br/>REST Controllers, EventsHub, AuthZ"]
        APP["Application + Domain<br/>Use cases, State Machine"]
        INF["Infrastructure<br/>EF Core, Notifiers, JWT"]
        ND["Notification Dispatcher"]
        PT["Presence Tracker<br/>in memory"]
        API --> APP
        APP --> INF
        APP --> ND
        ND --> PT
        API --> PT
    end

    DB[("SQL Server")]
    PS["Browser Push Service"]

    subgraph WEB["Angular Web Client - served by Api"]
        DUI["Dispatcher UI"]
        TUI["Technician UI"]
        SW["Service Worker"]
    end

    S1 -->|"HTTPS + HMAC"| AD
    S2 -->|"HTTPS + HMAC"| AD
    S3 -->|"HTTPS + HMAC"| AD
    DSP -->|"HTTPS REST + Agent API Key"| API
    INF -->|"TLS"| DB
    DUI -->|"HTTPS REST + JWT"| API
    TUI -->|"HTTPS REST + JWT"| API
    API -->|"WSS - SignalR"| DUI
    API -->|"WSS - SignalR"| TUI
    ND -->|"Web Push + VAPID"| PS
    PS -->|"Encrypted push"| SW
```

*(התרשים לוגי. בקוד, התלות היא `Infrastructure → Application` דרך interfaces – ראו 2.2. Web Push ו-Service Worker הם חלק מהארכיטקטורה ואינם ממומשים בהגשה.)*

### 1.2 ה-Flow המרכזי (E2E, ממומש)

```mermaid
sequenceDiagram
    autonumber
    participant S as Source
    participant A as Agent
    participant O as Outbox (SQLite)
    participant API as Server API
    participant DB as SQL Server
    participant D as Dispatcher UI

    D->>API: Login (JWT) and connect SignalR
    S->>A: POST /sources/{sourceId}/events + HMAC
    A->>A: Authenticate, Validate, Normalize
    A->>O: Insert as Pending
    A-->>S: 202 Accepted (stored, not yet delivered)
    A->>API: POST /api/internal/v1/events + Agent API Key
    API->>DB: One transaction - Event + first History row
    DB-->>API: Commit
    API-->>A: 201 Created (200 if duplicate)
    A->>O: Mark Delivered
    API-->>D: SignalR notification (after commit, new events only)
    D->>API: GET /api/events (reload list)
```

### 1.3 גבולות אמון

| גבול | מי מאמת את מי | מנגנון |
|---|---|---|
| מקור → Agent | Agent מאמת את המקור | זיהוי מקור + HMAC + timestamp |
| Agent → Server | Server מאמת את ה-Agent | API Key ייעודי (`X-Agent-Api-Key`), policy `AgentOnly` |
| Browser → Server | Server מאמת את המשתמש | JWT + Policies + בדיקת בעלות |
| Server → Push Service | Push Service מאמת את השרת | VAPID (מתוכנן) |

---

## 2. רכיבי המערכת ותפקידם

### 2.1 חלוקת אחריות

| רכיב | אחראי על | **לא** אחראי על |
|---|---|---|
| **Agent** | קליטה, אימות מקור, ולידציה סכמטית, נרמול, אחסון עמיד, מסירה עם retry | לוגיקה עסקית, משתמשים, מצבי אירוע |
| **Server** | dedup, ולידציה חוזרת, לוגיקה עסקית, State Machine, הרשאות, שמירה, התראות | היכרות עם המקורות והמפתחות שלהם |
| **SQL Server** | מקור האמת: אירועים, היסטוריה, משתמשים, Subscriptions | Presence (בזיכרון) |
| **Angular** | תצוגה ופעולות לפי תפקיד, עדכון חי, טעינת מצב בכל התחברות | אכיפת הרשאות (נאכפות בשרת) |
| **Service Worker** (מתוכנן) | קבלת Push, הצגת התראה, ניווט בלחיצה | לוגיקה עסקית |

**התוצאה המעשית:** חיבור מקור חדש אינו נוגע בשרת, ודליפת מפתח של חיישן אינה חושפת את השרת.

### 2.2 ארגון הקוד (Clean Architecture "קלה")

```mermaid
flowchart LR
    Api --> Infrastructure
    Api --> Application
    Infrastructure --> Application
    Application --> Domain
    Domain["Domain<br/>no dependencies"]
```

| פרויקט | תוכן |
|---|---|
| `Domain` | ישויות, State Machine, חריגות דומיין ו-`IClock`. ללא תלויות |
| `Application` | use cases כ-services פשוטים (`IEventIngestionService`, `IEventWorkflowService`…) ו-interfaces לתשתית (`INotificationDispatcher`, `IPresenceTracker`, repositories) |
| `Infrastructure` | EF Core, SignalR notifier, WebPush notifier (stub), JWT, `SystemClock` |
| `Api` | Controllers, `EventsHub`, הגדרות auth, DI; מגיש את Angular |
| `Agent` | Worker Service: צינור, Adapters, Outbox, Dispatcher |
| `Contracts` | DTOs ומגבלות משותפות ל-Agent ול-Api. שינוי חוזה שובר קומפילציה ולא פרודקשן |
| `Tests` | Unit Tests, כולל בדיקה שאוכפת את כלל התלויות |
| `web` | Angular, עם routes נפרדים לסדרן ולטכנאי. ה-build מוגש מה-Api (same-origin) |

- **כלל התלויות:** Application מגדירה interface ו-Infrastructure מממשת אותו. ה-SignalR notifier גנרי על טיפוס ה-Hub ונרשם ב-`Api`, כך ש-Infrastructure אינה מפנה ל-Api.
- **`IClock` ב-Domain:** `Event.Apply(trigger, actor, clock, …)` מקבל את השעון, ו-Domain אינו תלוי באף פרויקט. המחיר: ports מוגדרים בשתי שכבות. נדחו: `IClock` ב-Application (תלות Domain → Application), והעברת `now` כפרמטר (כל קורא אחראי לזמן נכון).
- **בלי MediatR, CQRS או AutoMapper.** המיפוי ידני (`ToDto()`), וישויות משתנות רק דרך מתודות הדומיין. אין מיפוי נכנס לישויות, ולכן אין over-posting שעוקף את ה-State Machine.

### 2.3 שרת וממשק: מענה לדרישות

| דרישה | המענה בארכיטקטורה | בקוד |
|---|---|---|
| קבלת אירועים מה-Agent | `POST /api/internal/v1/events` | ממומש |
| State Machine | טבלת מעברים ב-Domain (סעיף 4) | ממומש |
| הרשאות והפרדת משתמשים | JWT, Policies ובדיקת בעלות (סעיף 6) | ממומש לרשימה; הפעולות stubs |
| רשימת אירועים לסדרן בזמן אמת | `GET /api/events` + SignalR | ממומש |
| התראה לטכנאי אחרי הקצאה, בכל מצב חיבור | `INotificationDispatcher`: SignalR + Web Push | ניתוב ממומש; Push stub |
| רשימת טכנאים עם סטטוס חיבור חי | `IPresenceTracker` ושידור ל-group `dispatchers` | Presence ממומש; שידור ו-`GET /api/technicians` stub |
| אירועים מוקצים לכל טכנאי | שאילתה לפי `(AssignedTechnicianId, Status)` | `GET /api/events` מסנן לפי תפקיד |
| העברת אירוע בין טכנאים | מעבר `Reassign`, ועדכון לשני הטכנאים ולסדרנים | Domain; endpoint stub |
| היסטוריה מלאה והצגתה | `EventStatusHistory`, `GET /api/events/{id}/history` | נכתבת בכל מעבר; endpoint stub |
| בקשת טכנאי לאירוע פנוי | `GET /api/events/available` ו-`ClaimRequest` באישור סדרן | stub |
| הערה/עדכון לסדרן | `EventComment`, והתראה לסדרנים | stub |

### 2.4 תקשורת בזמן אמת והתראות

#### שני מצבים, שני ערוצים

| | **מצב א' – מחובר** | **מצב ב' – דפדפן סגור** |
|---|---|---|
| טכנולוגיה | SignalR (WebSockets, עם fallback) | Web Push: Push API + Service Worker + VAPID |
| מי מציג | אפליקציית Angular | מערכת ההפעלה, דרך ה-Service Worker |
| תוכן | הודעה קצרה `{type, eventId, title, body, url}`; הלקוח טוען את הנתונים מה-API | payload מינימלי: `{ title, body, url }` |
| שמירת ההודעה | לא נשמרת. בלי מאזין היא נעלמת | שירות ה-push מנסה למסור, ללא SLA |
| Interface | `IRealtimeNotifier` | `IPushNotifier` |
| בהגשה | ממומש | stub |

- **Groups:** `dispatchers`, `user:{userId}`. השיוך נקבע בצד השרת לפי claims בלבד.
- **Hub יחיד (`EventsHub`, `/hubs/events`):** השרת שולח והלקוח מקבל. פעולות עסקיות עוברות רק ב-REST, כך שיש נקודה אחת לאכיפת הרשאות.

#### איך השרת יודע את מצב המשתמש
`IPresenceTracker` בזיכרון מחזיק `userId → set<connectionId>`, ולכן תומך בכמה טאבים. הוא מתעדכן ב-`OnConnectedAsync` וב-`OnDisconnectedAsync`. משתמש מחובר הוא משתמש עם חיבור אחד לפחות. מעבר טכנאי בין מחובר למנותק ישודר לסדרנים, ו-`Users.LastSeenAt` נשמר לתצוגה.

#### ניתוב והמעבר בין המצבים
כל התראה עוברת דרך `INotificationDispatcher`, כך שהלוגיקה העסקית אינה מכירה ערוצים:

1. **SignalR נשלח תמיד** ל-group הרלוונטי. שליחה ל-group ריק היא no-op.
2. **Web Push נשלח רק אם אין למשתמש חיבור פעיל.**
3. **ה-Service Worker מונע התראה כפולה:** אם `clients.matchAll` מוצא חלון גלוי, לא מוצגת התראת מערכת. הבדיקה מכסה רק כיוון אחד, Push מיותר כשהמשתמש בכל זאת מול האפליקציה. משתמש שהתנתק מיד אחרי בדיקת ה-Presence לא יקבל Push כלל, ואת המקרה הזה מכסה רק הטעינה מה-API בהתחברות הבאה. כיסוי מלא (Push מאוחר כשלא התקבל אישור קבלה מהלקוח) הוא הרחבת פרודקשן.
4. **בכל התחברות מחדש הלקוח טוען מצב מה-API.** זו הרשת לכל מה שלא נמסר.

**למה מתנים רק את Push?** ה-Presence עלול לפגר אחרי המציאות, ומחיר הטעות אינו סימטרי. תנאי על SignalR היה עלול לגרום למשתמש מחובר לפספס עדכון, בלי לחסוך דבר. ל-Push יש מחיר אמיתי: התראה כפולה וקריאה חיצונית.

#### מי מקבל מה

| אירוע עסקי | נמענים |
|---|---|
| אירוע חדש מה-Agent (ממומש) | כל הסדרנים |
| `Assign` / `ApproveClaim` | הטכנאי המוקצה; הסדרנים (עדכון תצוגה) |
| `Reassign` | הטכנאי הקודם, הטכנאי החדש, הסדרנים |
| שינוי סטטוס ע"י טכנאי | הסדרנים |
| `Close` / `Cancel` ע"י סדרן | הטכנאי המוקצה (אם יש); הסדרנים |
| הערת טכנאי, `ClaimRequest` חדש | הסדרנים |
| שינוי מצב חיבור של טכנאי | הסדרנים (SignalR בלבד) |

#### Web Push: רישום, מסירה ולחיצה

> **היקף:** הזרימה מתוכננת במלואה. בקוד קיימים `IPushNotifier`, ‏`WebPushNotifier` (stub), טבלת `PushSubscriptions` עם repository, הניתוב לפי Presence ו-`returnUrl` בהתחברות, כך שקישור מהתראה שורד התחברות מחדש.

```mermaid
sequenceDiagram
    participant B as Browser App
    participant SW as Service Worker
    participant PS as Push Service
    participant API as Server
    participant DB as SQL Server

    Note over B,DB: Subscription - after login and user consent
    B->>SW: Register
    B->>PS: pushManager.subscribe (VAPID public key)
    PS-->>B: endpoint, p256dh, auth
    B->>API: POST /api/push/subscriptions (JWT)
    API->>DB: Save PushSubscription

    Note over SW,DB: Delivery - after business commit
    API->>API: SignalR to group (always)
    alt User has no active connection
        API->>PS: Encrypted payload (title, body, url)
        PS->>SW: push event
        SW->>SW: Visible window? (clients.matchAll)
        alt No visible window
            SW->>SW: showNotification
            Note over B,SW: User clicks the notification
            SW->>B: notificationclick - open or focus url
        end
    end
    opt Push Service returns 404 or 410
        PS-->>API: Subscription gone
        API->>DB: Delete subscription
    end
```

- **שמירת Subscription:** טבלת `PushSubscriptions`, עם `Endpoint` ייחודי. למשתמש יכולים להיות כמה מכשירים.
- **ניווט בלחיצה:** ל-`/dispatcher?eventId=…`. אם ה-token פג, האפליקציה מפנה להתחברות ושומרת את יעד הניווט (ממומש).
- **ניתוק ב-logout:** מחיקת ה-Subscription של המכשיר, כדי שמכשיר משותף לא יקבל התראות של משתמש שהתנתק.
- **משתמש שסירב להתראות:** ה-UI מציג באנר "התראות כבויות". ההתראות למחובר ממשיכות לעבוד.

### 2.5 התנהגות מסך הסדרן (ממומש)

| התנהגות | הנימוק | המחיר |
|---|---|---|
| ההתראה רק מפעילה טעינה מה-API; טעינה אחת בכל רגע, והתראות בזמן טעינה מאוחדות | מקור אמת אחד; כפילות או אובדן התראה לא משבשים את המסך | קריאת רשימה מלאה בכל אירוע |
| מיון לפי `OccurredAt` יורד, ואז `ReceivedAt` (ב-API ובלקוח) | סדר המסירה אינו מובטח (3.7); כל לקוח רואה אותו סדר | אירוע מאוחר נכנס באמצע הרשימה; לכן הוא מסומן "נקלט באיחור" |
| אירוע חדש מודגש ומופיע בבאנר עד אישור; "הצג" גולל ומבהב | אירוע שנכנס באמצע הרשימה לא יתפספס | הסימון אינו נשמר אחרי רענון |
| מצב החיבור גלוי; ניסיון חוזר ללא תקרה (עד 15 שניות בין ניסיונות), גם לחיבור הראשון | ברירת המחדל של `withAutomaticReconnect()` מפסיקה אחרי ארבעה ניסיונות | – |
| polling: כל 15 שניות בניתוק או בכשל, ופעם בדקה תמיד | השרת לא שולח שוב התראה שנכשלה | עומס קבוע קטן לכל סדרן |
| `401` → חזרה למסך ההתחברות, עם `returnUrl` | השרת הוא הסמכות; בלי תלות בשעון הלקוח | אין refresh token: התחברות מחדש אחרי 60 דקות |
| Store ברמת העמוד עם signals; בלי ספריית UI | ניקוי אוטומטי ביציאה; אין תלויות חדשות | נדחה: NgRx |

---

## 3. ה-Agent בפירוט

### 3.1 צורת המימוש
- **.NET 10 Worker Service** (Generic Host), עם **Kestrel endpoint** מוטמע לקליטה ו-`BackgroundService` לשליחה מה-Outbox.
- **גרסה:** .NET 10 LTS, נתמך עד נובמבר 2028. התמיכה ב-.NET 8 הסתיימה ב-10.11.2026.
- אותו קוד רץ כ-Windows Service, כ-systemd daemon או כקונטיינר.
- **ארכיטקטורת plugins:** כל סוג מקור הוא `ISourceAdapter` (קליטה ונרמול ל-`IncomingEvent` קנוני), ונרשם לפי קונפיגורציה (`sources.json`).

| Adapter | ייעוד | סטטוס |
|---|---|---|
| `HttpWebhookAdapter` | מערכות חיצוניות, דיווח ידני, חיישנים שמדברים HTTP | ממומש |
| `MqttAdapter` | חיישנים (MQTTnet) | stub מתועד |
| `FilePollingAdapter` | מערכות legacy | stub מתועד |

### 3.2 הצינור הפנימי

```mermaid
flowchart TD
    IN["Adapter receives message"] --> AU{"Authenticate"}
    AU -->|"fail"| R401["401 - reason in log only"]
    AU -->|"ok"| VA{"Validate schema and lengths"}
    VA -->|"fail"| R400["400 (413 above 64KB)"]
    VA -->|"ok"| NO["Normalize to IncomingEvent"]
    NO --> PE[("Persist to Outbox")]
    PE --> ACK["202 Accepted to source"]
    PE -.->|"background"| DS["Outbox Dispatcher"]
    DS -->|"201 or 200"| DONE["Delivered"]
    DS -->|"408, 429, 5xx, timeout"| RT["Retry with backoff + jitter"]
    RT -.-> DS
    DS -->|"400 or 422, or transient failures for 7 days"| DL["DeadLetter + error log"]
    DS -->|"401, 403 or unexpected"| PA["Pause queue, probe every minute"]
```

מתאם חדש מממש רק את שלבי הקליטה והנרמול. אימות, אחסון ומסירה משותפים לכולם.

### 3.3 חשיפה לעולם החיצוני

`POST https://<agent>/sources/{sourceId}/events`

| Header | תוכן |
|---|---|
| `X-Timestamp` | Unix seconds |
| `X-Signature` | `hex(HMAC-SHA256(secret, timestamp + "." + body))` |

המקור מזוהה לפי `sourceId` שב-route. גוף ההודעה עד 64KB.

| שדה | כלל |
|---|---|
| `title` | חובה, עד 200 תווים |
| `externalId` | מומלץ. בלעדיו המפתח נגזר מתוכן ההודעה, ו-`occurredAt` חובה |
| `occurredAt` | ISO 8601 **עם offset**. זמן בלי offset היה נקרא לפי שעון ה-Agent |
| `priority` | `Low` / `Normal` / `High` / `Critical`. חסר → `Normal`; ערך לא מוכר → `400`, כדי שטעות הקלדה לא תוריד אירוע `Critical` בשקט |
| `description`, `location` | רשות, עד 4000 ו-400 תווים |

דוגמת שליחה (המימוש המלא: `scripts/send-event.sh`, וב-Docker: `docker compose run --rm send`):

```bash
TS=$(date +%s)
BODY='{"externalId":"A-1001","title":"Pump failure","description":"Pressure drop","location":"Site 4","priority":"High","occurredAt":"2026-12-04T08:15:00Z"}'
SIG=$(printf '%s' "$TS.$BODY" | openssl dgst -sha256 -hmac "$SECRET" | awk '{print $NF}')

curl --cacert certs/ca.crt -X POST https://localhost:7001/sources/sensor-01/events \
  -H "Content-Type: application/json" \
  -H "X-Timestamp: $TS" -H "X-Signature: $SIG" \
  -d "$BODY"
```

### 3.4 אימות מקורות
- **בדיקות:** המקור קיים ו-`active`; המקור מתקבל רק בפרוטוקול שהוגדר לו (`adapterType`); ה-timestamp בחלון ±5 דקות (anti-replay); השוואת חתימה ב-constant-time. בקשה שנשלחה שוב בתוך החלון נבלמת ב-`IngestionKey` (3.7).
- **דחייה:** כל כשל אימות מחזיר `401` אחיד, בלי פירוט, כדי לא לגלות אילו מקורות קיימים. הסיבה בלוג בלבד.
- **רישום:** קובץ `sources.json` ב-Agent: `{ sourceId, name, adapterType, secretRef, active }`.
- **שמירת הסוד:** הקובץ מכיל הפניה בלבד. הערך נטען ממשתנה סביבה / User Secrets (בפרודקשן Key Vault), כך שאין סודות ב-Git. ה-Agent מחזיק את הסוד עצמו, כי אימות HMAC אינו אפשרי מול hash. נדחו: הצפנה בקובץ (ניהול מפתח נוסף); `SHA256(secret)` כמפתח (שקול לסוד); חתימה אסימטרית (מורכבת למקורות).
- **השרת המרכזי אינו מכיר מפתחות מקורות.**
- **הגנה מהצפה:** rate limiting לפי `sourceId` מתוכנן ואינו ממומש בהגשה (החלטת היקף).

**מקורות שאינם HTTP (תכנון; המתאמים הם stubs).** העיקרון אחיד, כל מקור מאומת, והמנגנון תלוי בפרוטוקול. לכן שלב ה-Authenticate באחריות כל Adapter.

| פרוטוקול | אימות | מגבלה |
|---|---|---|
| MQTT | מול ה-broker: TLS, זיהוי לכל מכשיר והרשאת פרסום ל-topic שלו בלבד. בנוסף HMAC בתוך ההודעה | הודעה עשויה להתעכב, ולכן אין חלון של 5 דקות; כפילויות נבלמות ב-`IngestionKey` |
| קבצים | תיקייה לכל מקור, הרשאת כתיבה לחשבון שלו בלבד, וקובץ חתימה נלווה | מערכת שאינה מסוגלת לחתום נשענת על ההרשאות בלבד |

### 3.5 חיבור מקור חדש

| מצב | הצעדים | שינוי בשרת |
|---|---|---|
| פרוטוקול קיים | רשומה ב-`sources.json` + הפקת secret | אין |
| פרוטוקול חדש | Adapter אחד + רשומה | אין |
| מקור עם ערכי עדיפות משלו | מיפוי ב-Adapter | אין |
| פרוטוקול בלי ספרייה טובה ב-.NET | תהליך-עזר קטן (גם ב-Python) שמעביר ל-Agent ב-HTTP | אין |

### 3.6 תקשורת Agent ↔ Server
**HTTPS REST** אל `POST /api/internal/v1/events`, עם `IncomingEventDto` קנוני: `Id, IngestionKey, SourceId, Title, Description, Location, Priority?, OccurredAt`. ה-Agent מזדהה ב-**API Key ייעודי** (header `X-Agent-Api-Key`, scheme נפרד, policy `AgentOnly`). גרסת החוזה היא חלק מה-URL. **השרת בודק שוב אורכים ו-`priority`** לפי מגבלות משותפות ב-`Contracts`: הוא לא נשען על ה-Agent, וחריגה מאורך עמודה הייתה הופכת ל-`500` ולניסיונות במשך ימים.

**קודי התשובה הם חוזה:**

| תשובה מהשרת | משמעות | פעולת ה-Agent |
|---|---|---|
| `201` / `200` | נקלט (`200` = כפילות, מוחזר ה-Id הקיים) | `Delivered` |
| `400` / `422` | ההודעה פגומה | DeadLetter מיד |
| `408` / `429` / `5xx` / אין תשובה | תקלה זמנית | ניסיון חוזר עם backoff + jitter, בלי תקרת ניסיונות, עד גיל מרבי של 7 ימים (ניתן להגדרה); אחר כך DeadLetter |
| `401` / `403` | תקלת הגדרות | עצירת השליחה לכל התור, לוג Error, health check לא תקין, ניסיון בדיקה פעם בדקה |
| כל תשובה אחרת (כולל redirect) | לא צפויה | כמו תקלת הגדרות |

**העיקרון:** מוותרים על מסירה אוטומטית רק כשהבעיה בהודעה עצמה, או אחרי תקלה זמנית ממושכת מאוד. מפתח שגוי לא מעביר את כל התור ל-DeadLetter אלא עוצר אותו.

**כללי העצירה:** הגיל נמדד מ-`CreatedAt` ברשומת ה-Outbox, ונבדק רק אחרי כשל זמני; תור עצור אינו עובר ל-DeadLetter. העצירה מסתיימת כשניסיון הבדיקה מקבל `200`, `201`, `400` או `422`. הקליטה מהמקורות ממשיכה בזמן העצירה. הודעת הבדיקה מתחלפת, כך שהודעה בודדת עם תשובה לא צפויה לא חוסמת את התור לצמיתות.

**שכבת retry אחת:** ניסיונות חוזרים רק ב-Outbox, כי הוא שורד restart. בשכבת ה-HTTP יש רק timeout (10 שניות) ו-circuit breaker. נדחה: retry גם ב-HTTP, שמכפיל ניסיונות ומקשה לדעת מה קרה. המחיר: תקלה רגעית ממתינה למחזור הבא.

**redirect אינו נעקב:** מעקב עלול לשלוח את ה-API key ליעד אחר. המחיר: שינוי כתובת שרת מחייב עדכון הגדרות.

| יתרונות REST | חסרונות | איך מטופל |
|---|---|---|
| פשוט, שקוף (curl, לוגים), חוזה מוכר | תלות בזמינות השרת | ה-Outbox. הצימוד קיים רק בין ה-Dispatcher לשרת; המקור כבר קיבל `202` |

### 3.7 אי-אבדן אירועים

1. **Outbox ב-SQLite על Docker volume.** האירוע נכתב (WAL, `synchronous=FULL`) **לפני** `202`. ה-ACK מבטיח "נשמר", לא "נמסר".
2. **Outbox Dispatcher** (רכיב הרקע, לא התפקיד "סדרן") שולח רשומות `Pending` שמועדן הגיע: אצווה של עד 20 בכל מחזור של שנייה, **exponential backoff + jitter** (2 עד 60 שניות) ו-**circuit breaker** (`Microsoft.Extensions.Http.Resilience`). כשה-circuit פתוח אין ניסיונות, והאירועים מצטברים בבטחה.
3. **Idempotency:** `IngestionKey = SourceId + ":" + ExternalId`. בלי `ExternalId` המפתח הוא `SourceId + ":sha256:" + SHA256(body)`, ו-`occurredAt` חובה (חסר → `400`). כך גם שליחה חוזרת שנחתמה מחדש מקבלת את אותו מפתח. בשרת יש **unique index** ב-collation בינארי (collation רגיל אינו מבחין ברישיות, ואירוע שני היה נבלע ככפילות; המחיר: `A-1` ו-`a-1` הם שני אירועים). כפילות מחזירה `200` בלי התראה חוזרת. במרוץ על ה-index מוחזר `200`, ואם השורה שייכת לאותה קליטה (ה-ack אבד) היא נחשבת חדשה.
4. **DeadLetter:** לפי טבלת התשובות ב-3.6 → טבלת `DeadLetter`, לוג Error וספירה ב-health check. השחזור ידני.
5. **בשרת:** אירוע ורשומת היסטוריה ראשונה בטרנזקציה אחת; התראה רק **אחרי commit**. כשל בהתראה אינו מכשיל את הקליטה: ההתראה היא רמז, וה-DB הוא מקור האמת.

**גישה ל-Outbox:** SQL ישיר (`Microsoft.Data.Sqlite`) מאחורי `IOutboxStore`: שתי טבלאות, בלי קשרים ובלי migrations ב-Agent, והתנהגות העמידות גלויה בקוד. נדחו: EF Core (יתאים אם המודל יגדל) ו-Dapper (תלות נוספת). המחיר: SQL, מיפוי ושדרוג סכימה ידניים. ניהול גרסת סכימה (`PRAGMA user_version`) טרם מומש; עד אז הסכימה אינה משתנה (8.5).

**סמנטיקה:** at-least-once מה-Agent + receiver אידמפוטנטי = effectively-once בין ה-Agent לשרת. **סדר אינו מובטח**; האירועים בלתי תלויים, ו-`OccurredAt` משמש למיון.

**חוזה מול המקור:** מקור שלא קיבל `202` אחראי לשלוח שוב עם אותו `ExternalId` (מומלץ), או עם אותו body בדיוק. `occurredAt` נקבע פעם אחת, בעת ההתרחשות, בדיוק של שניות לפחות.

### 3.8 איך הבחירה תומכת בהרחבה, אמינות ותחזוקה

| מטרה | המנגנון |
|---|---|
| **הרחבה** | `ISourceAdapter`; רישום בקונפיגורציה; השרת אינו משתנה |
| **אמינות** | Outbox לפני ACK; retry + circuit breaker; DeadLetter; עצירת תור בתקלת הגדרות; כל Adapter ב-try/catch ברמת הצינור |
| **תחזוקה** | Toolchain אחד; חוזים משותפים; DI, Logging, Configuration ו-Health Checks מובנים |

### 3.9 חלופות שנשקלו

**למה .NET:** חוזים משותפים שנבדקים בקומפילציה; עמידות מוכנה (Polly); toolchain אחד, כך שכל מפתח בצוות יכול לתחזק כל רכיב; תשתית Hosting מובנית.

#### ציר 1 – טכנולוגיית המימוש

| חלופה | יתרונות | למה נדחתה | מתי הייתה נכונה |
|---|---|---|---|
| **Python** (FastAPI + asyncio, `tenacity`, SQLite) | פיתוח מהיר; אקוסיסטם IoT עשיר (Modbus, OPC-UA); קל ל-Edge | שני toolchains ופיצול ידע; DTO כפול שסטייה בו מתגלה רק בריצה; עמידות מורכבת מכמה ספריות | Agent על חומרת Edge, או צוות IoT נפרד |
| **פלטפורמת אינטגרציה** (Node-RED / NiFi / Fluent Bit) – Buy vs Build | אפס קוד קליטה; מחברים מוכנים; מקור חדש בלי deploy | HMAC, idempotency ו-Outbox בסמנטיקה מדויקת דורשים custom; קשה לבדוק ולנהל ב-Git; רכיב תפעולי כבד | עשרות סוגי מקורות וצוות אינטגרציה ייעודי |

**חסרונות .NET שאנו מקבלים במודע:** יותר "טקס" מסקריפט; אקוסיסטם תעשייתי מצומצם יותר (MQTT מכוסה היטב); image כבד יותר.

#### ציר 2 – צורת הפריסה

| חלופה | יתרונות | למה נדחתה | מתי הייתה נכונה |
|---|---|---|---|
| **קליטה בתוך ה-Backend** | deploy אחד; בלי אימות service-to-service | נפילת השרת = אין קליטה; משטח תקיפה גדול יותר; אי אפשר לפרוס קרוב למקורות | MVP עם מקורות אמינים שמבצעים retry |
| **Serverless** (Functions / Lambda + תור) | סקיילינג אוטומטי; עמידות דרך התור | נעילת ספק; לא ידוע שהארגון בענן; לא רץ ב-`docker compose up`; cold start | ארגון cloud-native עם תנועה מתפרצת |

#### אפשרות פריסת Edge
**Edge** פירושו להריץ רכיב קרוב למקור (באתר או על gateway). Agent נפרד ממשיך לקלוט ולאגור גם כשהקישור לשרת נופל, החיישנים אינם נחשפים לאינטרנט, ורק ה-Agent מוציא תעבורה מוצפנת. בהגשה ה-Agent רץ כקונטיינר לצד השרת; פריסת Edge היא אפשרות שהבחירה פותחת.

---

## 4. State Machine

### 4.1 מצבים

| מצב | משמעות | סופי |
|---|---|---|
| `New` | נכנס, טרם הוקצה | |
| `Assigned` | הוקצה לטכנאי | |
| `InProgress` | בטיפול | |
| `OnHold` | ממתין למידע | |
| `Closed` | סגור / הושלם | ✔ |
| `Cancelled` | מבוטל | ✔ |

### 4.2 תרשים מעברים
*(D = סדרן, T = הטכנאי המוקצה)*

```mermaid
stateDiagram-v2
    [*] --> New : Create (System)

    New --> Assigned : Assign, ApproveClaim (D)
    Assigned --> Assigned : Reassign (D)
    InProgress --> Assigned : Reassign (D)
    OnHold --> Assigned : Reassign (D)

    Assigned --> InProgress : Start (T)
    InProgress --> OnHold : Hold (T)
    OnHold --> InProgress : Resume (T)

    InProgress --> Closed : Complete (T), Close (D)
    New --> Closed : Close (D)
    Assigned --> Closed : Close (D)
    OnHold --> Closed : Close (D)

    New --> Cancelled : Cancel (D)
    Assigned --> Cancelled : Cancel (D)
    InProgress --> Cancelled : Cancel (D)
    OnHold --> Cancelled : Cancel (D)

    Closed --> [*]
    Cancelled --> [*]
```

### 4.3 טבלת מעברים

| מ- | Trigger | ל- | מבצע מורשה |
|---|---|---|---|
| New | Assign | Assigned | סדרן |
| New | ApproveClaim | Assigned | סדרן (אישור בקשת טכנאי) |
| Assigned / InProgress / OnHold | Reassign | Assigned | סדרן |
| Assigned | Start | InProgress | הטכנאי המוקצה |
| InProgress | Hold | OnHold | הטכנאי המוקצה |
| OnHold | Resume | InProgress | הטכנאי המוקצה |
| InProgress | Complete | Closed | הטכנאי המוקצה |
| New / Assigned / InProgress / OnHold | Close | Closed | סדרן |
| New / Assigned / InProgress / OnHold | Cancel | Cancelled | סדרן |

כל צירוף שאינו בטבלה – **חסום**. בקוד: [`EventTransitions`](../src/FieldEvents.Domain/Events/EventTransitions.cs).

### 4.4 כללים משלימים
- **Reassign** מחזיר תמיד ל-`Assigned`, כי הטכנאי החדש טרם התחיל לטפל. `Reassign` לטכנאי הנוכחי נדחה, אחרת אירוע ב-`InProgress` / `OnHold` היה חוזר בשקט ל-`Assigned`.
- **ClaimRequest** (ברמת skeleton): טכנאי מבקש אירוע ב-`New` → הסדרנים מקבלים התראה → `ApproveClaim` מבצע את המעבר. דחייה או פקיעה אינן משנות את מצב האירוע. בקשה על אירוע שאינו `New` נדחית אוטומטית. הטכנאי בוחר מתוך רשימת האירועים הפנויים (6.2).
- **עדיפות** (Low / Normal / High / Critical) היא שדה ולא מצב. `ChangePriority` (סדרן בלבד) מוסיפה רשומת היסטוריה עם `From = To =` המצב הנוכחי, `Trigger = PriorityChanged` ו-`Note` כגון "Normal → High"; במצב סופי היא חסומה. שינוי לאותה עדיפות מצליח בלי שינוי ובלי רשומת היסטוריה (בטוח לשליחה חוזרת; המחיר: הניסיון אינו מתועד).
- **מבצע עם תפקיד ובלי `UserId`** נדחה, אחרת הפעולה הייתה נרשמת כפעולת System. המחיר: אוטומציה עתידית תדרוש משתמש טכני.
- **הערת משתמש מעל 400 תווים** דוחה את הפעולה כולה, בלי חיתוך שקט. נשאר מקום בעמודה (500) לתחילית ש-`Reassign` מוסיף (הטכנאי הקודם והחדש).
- בכל דחייה האירוע וההיסטוריה אינם משתנים. קודי ה-HTTP המתוכננים: `400` לכלל עסקי, `403` להרשאה, `409` למעבר לא חוקי או להתנגשות.
- **הערות טכנאי** נשמרות כ-`EventComment` ואינן מעבר מצב.
- **לממשק (כשיחובר):** לא להציע את הטכנאי הנוכחי ברשימת ההעברה, ולהגביל את שדה ההערה ל-400 תווים.

### 4.5 מימוש
- טבלה **סטטית ומפורשת** ב-Domain: `(From, Trigger) → (To, AllowedRole, RequiresAssignee)`.
- `event.Apply(trigger, actor, clock, technicianId?, note?)` בודקת חוקיות, תפקיד ובעלות; זורקת `InvalidTransitionException` או `ForbiddenTransitionException`; ומעדכנת מצב **יחד** עם רשומת `EventStatusHistory`. אי אפשר לשנות מצב בלי היסטוריה.
- **היסטוריה:** `From, To, Trigger, ActorUserId, OccurredAt, Note`. יצירה מה-Agent היא `null → New` עם Actor = System.
- **מקביליות:** `RowVersion`. מתוך שני מעברים בו-זמניים, השני מקבל `409 Conflict`.
- **מקור כללים אחד:** הטבלה ב-Domain. Application רק מספקת את ה-actor ומסננת גישה.
- **תצוגה:** `GET /api/events/{id}/history` (ה-endpoint קיים כ-stub).

### 4.6 בדיקות יחידה
כל מעבר חוקי (theory לפי הטבלה) · כל זוג לא חוקי נחסם · מצבים סופיים חוסמים הכל · אכיפת תפקיד ובעלות · רישום היסטוריה · Reassign · `ChangePriority` · הכללים המשלימים (4.4). `IClock` מוזרק, ולכן הבדיקות דטרמיניסטיות, ללא DB וללא mocks לתשתית.

---

## 5. מודל נתונים

### 5.1 ERD – SQL Server

```mermaid
erDiagram
    Users |o--o{ Events : "assigned to"
    Events ||--|{ EventStatusHistory : "has"
    Users |o--o{ EventStatusHistory : "acts in"
    Events ||--o{ EventComments : "has"
    Users ||--o{ EventComments : "writes"
    Events ||--o{ ClaimRequests : "receives"
    Users ||--o{ ClaimRequests : "requests"
    Users |o--o{ ClaimRequests : "decides"
    Users ||--o{ PushSubscriptions : "owns"

    Users {
        guid Id PK
        string UserName UK
        string DisplayName
        string PasswordHash
        string Role
        datetimeoffset LastSeenAt
    }
    Events {
        guid Id PK
        string IngestionKey UK "binary collation"
        string SourceId
        string Title
        string Description
        string LocationText
        decimal Latitude "nullable"
        decimal Longitude "nullable"
        string Priority
        string Status
        guid AssignedTechnicianId FK "nullable"
        datetimeoffset OccurredAt
        datetimeoffset ReceivedAt
        datetimeoffset UpdatedAt
        rowversion RowVersion
    }
    EventStatusHistory {
        long Id PK
        guid EventId FK
        string FromStatus "nullable"
        string ToStatus
        string Trigger
        guid ActorUserId FK "null means System"
        datetimeoffset OccurredAt
        string Note "nullable"
    }
    EventComments {
        guid Id PK
        guid EventId FK
        guid AuthorUserId FK
        string Text
        datetimeoffset CreatedAt
    }
    ClaimRequests {
        guid Id PK
        guid EventId FK
        guid TechnicianId FK
        string Status "Pending Approved Rejected Expired"
        datetimeoffset CreatedAt
        datetimeoffset DecidedAt "nullable"
        guid DecidedBy FK "nullable"
    }
    PushSubscriptions {
        guid Id PK
        guid UserId FK
        string Endpoint UK
        string P256dh
        string Auth
        string UserAgent
        datetimeoffset CreatedAt
        datetimeoffset LastSuccessAt "nullable"
    }
```

**מזהים:** `Guid` לישויות (מזהים חיצוניים שאינם ניתנים לניחוש או למנייה); `long` identity ל-`EventStatusHistory` (append-only, סדר יציב גם בזמנים זהים).

### 5.2 אינדקסים

| אינדקס | שימוש |
|---|---|
| `IX_Events_IngestionKey` (unique, collation בינארי) | idempotency |
| `Events (AssignedTechnicianId, Status)` | "האירועים שלי" |
| `Events (Status, ReceivedAt)` | שליפה לפי סטטוס (למשל אירועים פנויים). רשימת הסדרן שולפת כרגע את כל האירועים וממוינת לפי `OccurredAt`, ואינה נשענת עליו; אינדקס עבורה ייקבע עם הוספת paging. כרגע אין לאינדקס קורא, והוא נשמר במודע |
| `EventStatusHistory (EventId, OccurredAt)` | ציר היסטוריה |
| `PushSubscriptions (Endpoint)` (unique) | רישום חוזר של אותו מכשיר |

### 5.3 SQLite של ה-Agent (נפרד, לא משותף עם השרת)

| טבלה | שדות |
|---|---|
| `Outbox` | Id, IngestionKey, PayloadJson, Status, Attempts, NextAttemptAt, LastError, CreatedAt, DeliveredAt; אינדקס `(Status, NextAttemptAt)` |
| `DeadLetter` | Id, IngestionKey, PayloadJson, Attempts, LastError, CreatedAt, Reason, FailedAt |

### 5.4 החלטות מודל
- **EF Core Code-First.** Migrations מוחלים בעליית השרת **ב-Development בלבד**; בפרודקשן הם צעד deploy נפרד.
- enums נשמרים כמחרוזות (קריאות בדיבוג), וזמנים כ-`datetimeoffset` ב-UTC.
- **לא נשמרים ב-DB:** Presence (בזיכרון) ומפתחות מקורות (ב-Agent).

---

## 6. אבטחה ואימות

### 6.1 אימות משתמשים
- **JWT Bearer** שהשרת מנפיק (`POST /api/auth/login`), עם claims `sub`, `name`, `role` ותוקף 60 דקות.
- סיסמאות: `PasswordHasher<T>` (PBKDF2).
- משתמשי דמו ב-seed (Development בלבד): `dispatcher`, `tech1`, `tech2`; הסיסמה מ-`.env` או מ-User Secrets.
- מאחורי `ITokenService` והגדרות JwtBearer סטנדרטיות, כך שמעבר ל-IdP חיצוני אינו נוגע בקוד העסקי.
- בלי `Jwt:SigningKey` ב-Development נוצר מפתח זמני (tokens פוקעים ב-restart); מחוץ ל-Development העלייה נכשלת.
- **מגבלות מוצהרות:** אין refresh tokens, אין ביטול לפני תפוגה ואין rate limiting על ההתחברות (out of scope).

### 6.2 הרשאות – שתי רמות, בצד השרת

1. **Policies לפי תפקיד:** `DispatcherOnly`, `TechnicianOnly`, `AgentOnly`. מפתח ה-Agent אינו מתקבל כמשתמש, וטוקן משתמש אינו מתקבל ב-endpoint הפנימי (נבדק ב-E2E).
2. **Resource-based:** טכנאי ניגש רק לאירועים המוקצים לו. נאכף **בשכבת Application** (סינון בשאילתה ובדיקת בעלות), ולא רק ב-Controller. גישה לאירוע של אחר מחזירה **404**, כדי לא לחשוף את קיומו. התפקיד והבעלות נבדקים גם ב-Domain בעת מעבר מצב.

**חריג יחיד – אירועים פנויים:** המטלה דורשת שטכנאי יראה רק את המוקצים לו, וגם שיוכל לבקש אירוע פנוי. לכן על אירועים במצב `New` הוא רואה ברשימה נפרדת **כותרת, עדיפות ומיקום בלבד**. תיאור, היסטוריה והערות חסומים עד להקצאה.

| פעולה | סדרן | טכנאי | Agent |
|---|---|---|---|
| צפייה בכל האירועים ובסטטוס הטכנאים | ✔ | ✖ | ✖ |
| צפייה באירוע ובהיסטוריה | ✔ | רק המוקצים לו | ✖ |
| אירועים פנויים (כותרת, עדיפות, מיקום) | ✔ | ✔ | ✖ |
| Assign / Reassign / ApproveClaim | ✔ | ✖ | ✖ |
| Close / Cancel / שינוי עדיפות | ✔ | ✖ | ✖ |
| Start / Hold / Resume / Complete | ✖ | רק המוקצה | ✖ |
| ClaimRequest | ✖ | ✔ | ✖ |
| הערת טכנאי על אירוע | לא נדרש | רק המוקצה | ✖ |
| `POST /api/internal/v1/events` | ✖ | ✖ | ✔ |

### 6.3 SignalR
ה-token מועבר ב-`access_token` ב-query string (מגבלת WebSockets), והלוגים מוגדרים כך ש-query strings **אינם נרשמים** (נבדק: ה-token לא נמצא בלוגים). שיוך ל-groups נעשה בשרת בלבד.

### 6.4 אימות מקורות ו-Agent
- **מקורות:** HMAC לכל מקור (3.4). השדרוג לפרודקשן לחיישנים: mTLS.
- **Agent → Server:** API Key ייעודי. בפרודקשן: מפתח לכל מופע עם rotation, או mTLS / client credentials.

### 6.5 הצפנת ערוצים

| ערוץ | הגנה |
|---|---|
| מקור → Agent | TLS + HMAC לשלמות ואימות |
| Agent → Server | HTTPS בלבד (ה-client מסרב ל-`http`) |
| Browser → Server (REST) | HTTPS + HSTS |
| Browser ↔ Server (SignalR) | WSS |
| Server → SQL Server | `Encrypt=True` |
| Server → Push Service → Browser | TLS + הצפנת payload (RFC 8291) + VAPID (מתוכנן) |
| Agent Outbox במנוחה | out of scope; בפרודקשן הצפנת דיסק / SQLCipher |

**סביבת פיתוח:**
- Angular מוגש מה-Api (same-origin): תעודה אחת ובלי CORS. ה-README מנחה לתת אמון ל-CA המקומי במחשב המריץ, אחרת תופיע אזהרת דפדפן.
- Docker: שירות `certs` ב-compose יוצר CA מקומי ותעודות ל-Api ול-Agent (לא נדרש OpenSSL ב-Windows). מפתח ה-CA נמחק מיד אחרי החתימה, כך שמי שנתן בו אמון אינו חשוף להנפקות נוספות.
- ה-Agent סומך על ה-CA דרך `SSL_CERT_FILE`, בלי root בקונטיינר.
- `TrustServerCertificate=True` ל-SQL **ב-Development בלבד**.
- בלי Docker: `dotnet dev-certs https --trust`.

### 6.6 איומים ובקרות

| איום | בקרה | סיכון שיורי |
|---|---|---|
| זיוף או שינוי הודעה ממקור | HMAC | דליפת secret: rotation, `active=false`, secret נפרד לכל מקור |
| שליחה חוזרת (replay) | חלון ±5 דקות + `IngestionKey` | בלי `ExternalId`, שני דיווחים זהים לגמרי נחשבים לאחד |
| פריצה למכונת ה-Agent | סודות מחוץ לקוד ול-Git; secret נפרד לכל מקור | הסודות זמינים לתהליך; Outbox לא מוצפן בדיסק |
| הצפה ממקור מאומת | rate limiting לפי מקור (תכנון) | בהגשה אין הגנה |
| טכנאי ניגש לאירוע של אחר | סינון בשאילתה + בדיקת בעלות + 404 | – |
| משתמש קצה קורא ל-endpoint הפנימי | scheme ו-policy נפרדים | דליפת מפתח ה-Agent |
| גניבת token | תוקף קצר, HTTPS, אין לוג ל-query | token ב-`sessionStorage` חשוף ל-XSS (Angular מנקה תוכן, אין `innerHTML`); חלופה: cookie ‏HttpOnly עם CSRF |
| ניחוש סיסמאות | PBKDF2 | אין rate limiting על login |
| דליפת מפתח חתימת JWT | משתנה סביבה / User Secrets | בפרודקשן: Key Vault |

---

## 7. התנהגות בעת כשל

**שלוש שכבות הגנה:** (1) Outbox – לפני שהשרת מקבל; (2) טרנזקציה ו-unique index – בשמירה; (3) טעינת מצב מה-API – אחרי כשל בהתראה.

### 7.1 מטריצת כשלים

| מה נופל | מה קורה | התאוששות | האם משהו אובד? |
|---|---|---|---|
| **Agent** | המקור מקבל שגיאת חיבור | המקור שולח שוב. בפרודקשן: 2 מופעים מאחורי LB | לא, בתנאי שהמקור מבצע retry |
| **Agent קורס אחרי `202`** | הרשומה כבר ב-SQLite | אחרי restart ה-Dispatcher ממשיך | לא (נבדק) |
| **דיסק/volume של ה-Agent** | אובדן רשומות שטרם נמסרו | מחוץ למודל הכשל; בפרודקשן volume עמיד או Broker | **כן** – סיכון מוצהר |
| **Adapter בודד** | try/catch ברמת הצינור | שאר המתאמים ממשיכים | לא |
| **רשת Agent↔Server / Server** | Agent ממשיך לקלוט; circuit נפתח; Outbox גדל | ניקוז אוטומטי כשהשרת חוזר | לא (נבדק: 3 אירועים בהשבתה, כל אחד נקלט פעם אחת). אחרי 7 ימים: DeadLetter ושחזור ידני |
| **Server שמר, אך התשובה אבדה** | Agent שולח שוב | `200` בגלל `IngestionKey` | לא, ואין כפילות |
| **Server קורס בין commit להתראה** | ה-retry מקבל `200` בלי שידור חוזר | מחוברים: polling וטעינה בהתחברות מחדש | המידע לא; **Push כן** – מגבלה מוצהרת (בפרודקשן: outbox להתראות בצד השרת) |
| **SQL Server** | ה-API מחזיר `5xx`; משתמשים לא יכולים לפעול | `EnableRetryOnFailure`; Agent אוגר ומנסה שוב | לא |
| **חיבור SignalR** | הלקוח מנותק; המסך מציג זאת וטוען כל 15 שניות | reconnect ללא תקרה + טעינת מצב | לא (נבדק בדפדפן) |
| **Restart של השרת** | Presence מתאפס | לקוחות מתחברים מחדש ונרשמים ל-groups | לא |
| **Push Service** | התראת מערכת לא מגיעה | אין SLA; המצב נטען בפתיחת האפליקציה | התראה בלבד |
| **Subscription פג (404/410)** | השליחה נכשלת | הרשומה נמחקת; רישום מחדש בהתחברות | התראה בלבד |
| **Agent API Key שגוי** | `401/403` | התור נעצר, health check לא תקין, בדיקה פעם בדקה; ממשיך אוטומטית אחרי תיקון | לא |
| **הודעה בודדת עם תשובה לא צפויה** (למשל `413`) | עוצרת את התור לכדקה כשמגיע תורה | הודעת הבדיקה מתחלפת; ולידציית גודל כבר בקליטה; התערבות ידנית | לא, אך המסירה מתעכבת |
| **שני מעברים בו-זמניים** | `409 Conflict` לשני | הלקוח מרענן ומנסה שוב | לא |
| **שעון מקור לא מסונכרן** | `401` | לוג ברור; דרישת NTP מתועדת | לא, בתנאי שהמקור שולח שוב |

### 7.2 מגבלות ידועות
- **גילוי ניתוק אינו מיידי.** בניתוק רשת פתאומי השרת עשוי לראות משתמש כמחובר עד לפקיעת ה-timeout של SignalR (ברירת מחדל: 30 שניות). בחלון הזה לא יישלח Push.
- **מופע שרת יחיד** (Presence ו-SignalR בזיכרון).
- **WebSocket פתוח אינו נסגר בתפוגת ה-token;** הטעינה הבאה מקבלת `401` ומחזירה להתחברות.

### 7.3 ניטור
- Health check ב-Agent (`/health`) מדווח `pending` ו-`deadLetter`, ומסומן לא תקין בעצירת תור.
- כל כניסה ל-`DeadLetter` נרשמת כ-Error.
- `docker compose`: healthcheck ל-SQL Server לפני עליית ה-API.

---

## 8. Trade-offs ובחירות טכנולוגיות

### 8.1 סיכום ההחלטות

| # | נבחר | נדחה | הנימוק המכריע | המחיר |
|---|---|---|---|---|
| 01 | .NET 10 Worker נפרד | Python; פלטפורמת אינטגרציה; קליטה בשרת; Serverless | חוזה משותף, toolchain אחד, בידוד כשלים | עוד רכיב; ויתור על אקוסיסטם IoT של Python |
| 02 | HMAC עם secret לכל מקור + timestamp | mTLS; OAuth2 Client Credentials; API Key בלבד | הסוד לא עובר ברשת; שלמות; הגנה מ-replay | מורכבות בצד המקור; ה-Agent מחזיק את הסודות |
| 03 | HTTPS REST, שכבת retry אחת | Broker; gRPC; SignalR client | פשטות ונראות | תלות בזמינות, שנפתרת ב-Outbox |
| 04 | Outbox SQLite (SQL ישיר) + retry + idempotency | תור בזיכרון; Broker; קובץ journal / LiteDB; EF Core ב-Agent | טרנזקציות ושאילתות בלי תשתית | כתיבה לדיסק; שדרוג סכימה ידני |
| 05 | JWT + Policies + resource-based | IdP חיצוני; Cookie Session | אפס תלות חיצונית; בלי CSRF; מתאים ללקוחות עתידיים | אחריות עצמית; אין revocation |
| 06 | SignalR + Web Push + Presence | SSE / polling; WebSockets גולמיים; FCM; Push תמיד; SignalR מותנה | groups ו-reconnect מוכנים; תקן פתוח | מופע יחיד; אין SLA ל-Push |
| 07 | טבלת מעברים סטטית, 6 מצבים | ספריית Stateless; State Pattern; מצב `Resolved` | שקיפות ובדיקות פשוטות | פחות גמישות |
| 08 | SQL Server + EF Core | Dapper / ADO.NET; Event Sourcing | מהירות ו-migrations | פחות שליטה ב-SQL |
| 09 | Clean Architecture "קלה" | מלאה + MediatR/CQRS/AutoMapper; פרויקט יחיד | גבולות בקומפיילר בלי טקס | יותר פרויקטים; מיפוי ידני |
| 10 | TLS בכל ערוץ; Angular מוגש מה-Api | Reverse proxy עם termination; HTTP פנימי; קונטיינר Frontend נפרד | עמידה מלאה בדרישה | חיכוך בניהול תעודות ב-dev |

**למה לא AutoMapper:** מיפוי לפי שמות בזמן ריצה מאבד בטיחות קומפילציה ומסכן over-posting, ובנוסף נדרשת בדיקת רישוי. אם המיפוי יגדל: Mapperly (source generator).

**למה לא `Resolved`:** מוסיף מצב ובדיקות בלי דרישה במטלה, והסדרן יכול ממילא לסגור כל אירוע. מתועד כהרחבה אפשרית.

**למה היקף מימוש ממוקד:** העדפנו Flow אחד נקי ובר הרצה על פני רוחב. ה-State Machine מומש במלואו ב-Domain כי הוא נבדק במפורש; הפעולות סביבו (API ומסכים) הן Skeleton.

**Web Push – איך פורשה הדרישה:** המטלה דורשת שהסדרן יקבל התראה על אירוע חדש גם כשהדפדפן סגור, ואילו תיאור ה-Flow מזכיר "זמן אמת" בלבד. בחרנו בפרשנות המחמירה למשתמש שב-Flow: Web Push לסדרן בלבד, על אירוע חדש. בהגשה זו הוא מתוכנן במלואו ומחובר בקוד עד ה-stub (`IPushNotifier`, ניתוב לפי Presence, טבלת Subscriptions, `returnUrl`), כך שהמימוש אינו נוגע בלוגיקה העסקית. לטכנאי: תכנון ו-stub בלבד.

### 8.2 פשטות היום מול סקיילביליות מחר

| תחום | היום | הטריגר לשינוי | המסלול | מה לא משתנה |
|---|---|---|---|---|
| מסירה Agent→Server | REST + Outbox, polling של שנייה | ריבוי Agents או צרכנים, נפח גבוה | Broker; החלפת ה-Dispatcher | חוזה, צינור, Adapters |
| זמינות Agent | מופע יחיד | דרישת HA | 2 מופעים מאחורי LB, Outbox לכל אחד | השרת (idempotency כבר קיים) |
| Real-time | מופע שרת יחיד | יותר ממופע API אחד | Redis backplane + presence ב-Redis | Domain ו-Application |
| רשימת הסדרן | טעינה מלאה בכל שינוי, בלי paging | מאות אירועים או הרבה סדרנים | paging, `since`, עדכון לפי מזהה; אינדקס מסונן על `OccurredAt` לאירועים פעילים | ההתראה כרמז |
| זהויות | JWT עצמי | SSO / MFA | IdP חיצוני (OIDC) | Policies ולוגיקה עסקית |
| אימות מקורות | HMAC; API key יחיד ל-Agent | חיישנים רגישים; כמה Agents | mTLS; מפתח לכל Agent | הצינור שאחרי האימות |
| ארגון קוד | services פשוטים | עשרות use cases | Mediator ו-Mapperly בהדרגה | Domain, Infrastructure |
| Migrations | אוטומטי ב-Dev | פרודקשן | צעד deploy נפרד | המודל |
| פריסה | קונטיינר לצד השרת; image נבנה בכל סביבה | אתרים מרוחקים; CI | Edge; artifact אחד שנבנה, נבדק ונפרס | קוד ה-Agent |
| אירוח Frontend | מוגש מה-Api | קצב פריסה נפרד או CDN | אירוח סטטי + CORS | ה-API והחוזים |

### 8.3 ניהול סיכונים

| סיכון | הסתברות | השפעה | מיתון |
|---|---|---|---|
| תעודות TLS ב-Docker מכשילות הרצה אצל המראיינים | גבוהה | גבוהה | שירות `certs` אחד; אומת על Windows + Docker; הוראות אמון ב-README |
| SQL Server בקונטיינר עולה לאט | גבוהה | בינונית | healthcheck + `EnableRetryOnFailure` |
| פער בין הגרסה שנבדקה לגרסה שרצה | בינונית | בינונית | קרה בפיתוח (image ישן אחרי `up` בלי `--build`); README מורה על `--build`; בפרודקשן artifact אחד |
| חריגה ממסגרת הזמן | בינונית | גבוהה | היקף ממוקד: ממומשים ה-E2E וה-State Machine; השאר Skeleton |
| דליפת secret של מקור | נמוכה | בינונית | rotation, נטרול מיידי, blast radius מוגבל |
| השבתה ארוכה של השרת | נמוכה | גבוהה | Outbox בלי תקרת ניסיונות עד 7 ימים; ניטור `pending` |
| סיום תמיכה בגרסת הריצה | נמוכה | בינונית | .NET 10 LTS, נתמך עד נובמבר 2028 |

### 8.4 מחוץ להיקף (שדרוגי פרודקשן)
Refresh tokens ו-revocation · IdP · mTLS · Redis backplane · rate limiting · הצפנת Outbox במנוחה · Key Vault · reverse proxy עם תעודות מנוהלות · workflow דינמי מקונפיגורציה · outbox להתראות בצד השרת.

### 8.5 ידוע ופתוח

פריטים שזוהו ואינם חוסמים את ה-Flow:

| פריט | השפעה | הטיפול המתוכנן |
|---|---|---|
| אין ניהול גרסת סכימה ב-Outbox | `CREATE TABLE IF NOT EXISTS` לא משדרג קובץ קיים | `PRAGMA user_version` וסקריפטי שדרוג לפי סדר, עם בדיקה שפותחת קובץ ישן |
| קצב ריקון ה-Outbox | עד כ-20 הודעות בשנייה (אצווה למחזור) | להמשיך מיד כל עוד האצווה מלאה |
| רשומות `Delivered` לא נמחקות | ה-Outbox גדל לאורך זמן | ניקוי לפי גיל |
| לוגים רועשים בהשבתה | `HttpClient` כותב stack trace ברמת Information | `System.Net.Http.HttpClient` → Warning |
| הודעה שחוזרת ועוצרת את התור | אינה עוברת ל-DeadLetter | DeadLetter אחרי מספר עצירות |
| גרסאות NuGet צפות (`10.0.*`) | build פחות reproducible | נעילה |
| DataProtection keys אינם נשמרים בקונטיינר | אזהרה בלוג; האימות ב-JWT ואינו תלוי בהם | לשמור ב-volume אם רכיב יתלה בהם |
| אין זיהוי גרסה רצה | קשה לוודא מה פרוס | commit ב-`/health` |
| אין cache rules ל-`index.html` | לשונית פתוחה עשויה להמשיך עם קוד ישן אחרי פריסה | `Cache-Control: no-cache` |
| אין Unit Tests ל-Angular | מכוסה בבדיקת דפדפן אוטומטית | Vitest ל-store |
| שתי קליטות מקבילות מול SQL אמיתי, עצירת תור ו-DeadLetter מקצה לקצה | נבדקו ב-Unit Tests בלבד | בדיקות אינטגרציה |
| הרצה מקומית בלי Docker | לא אומתה | אימות לפי README |
| אין CI | build ובדיקות רצים בסקריפט | workflow ל-build ו-Unit Tests |

---

## 9. בונוס: תמיכה בעבודת טכנאי ב-Offline (High Level)

**עיקרון:** השרת נשאר מקור האמת. פעולה Offline היא **בקשה** שהשרת מאמת בעת הסנכרון, דרך אותו State Machine.

```mermaid
flowchart LR
    UI["Technician UI"] --> LDB[("IndexedDB<br/>cached events + pending operations")]
    LDB -->|"1. push operations in order"| SYNC["Sync API"]
    SYNC --> SM["State Machine<br/>same rules as online"]
    SM --> DB[("SQL Server")]
    SYNC -->|"2. result per operation"| LDB
    DB -->|"3. pull changes since last sync"| LDB
```

### 9.1 אילו נתונים נשמרים מקומית ואיך

| נתון | אחסון |
|---|---|
| קבצי האפליקציה (app shell) | Service Worker cache (PWA) |
| האירועים המוקצים לטכנאי, כולל `RowVersion` | IndexedDB |
| היסטוריה והערות של אותם אירועים | IndexedDB |
| **תור פעולות ממתינות:** `operationId, eventId, type, payload, baseVersion, clientTime` | IndexedDB |
| סמן סנכרון אחרון | IndexedDB |

שומרים רק את הנדרש לטכנאי, ומנקים בהתנתקות. פעולה שטרם סונכרנה מסומנת ב-UI כ"ממתינה".

### 9.2 סנכרון
1. **טריגרים:** אירוע `online`, פתיחת האפליקציה, התחברות מחדש של SignalR; Background Sync היכן שהדפדפן תומך.
2. **קודם דוחפים, אחר כך מושכים.** הפעולות נשלחות לפי סדר לכל אירוע.
3. **Idempotency:** לכל פעולה `operationId`; השרת שומר פעולות שעובדו, כמו `IngestionKey` ב-Agent.
4. **תשובה לכל פעולה:** הוחלה / כפילות / קונפליקט (עם המצב הנוכחי) / נדחתה.
5. אם פעולה בשרשרת נכשלה, הפעולות הבאות על אותו אירוע מוקפאות ומוצגות לטכנאי.

### 9.3 טיפול בקונפליקטים

| תרחיש | הכרעה |
|---|---|
| הערה שנוספה Offline | append-only: תמיד מתקבלת, גם אם האירוע השתנה |
| הגרסה השתנתה, אך המעבר עדיין חוקי (למשל שונתה עדיפות) | מוחל |
| הסדרן סגר או ביטל | מעבר הטכנאי נדחה; התוכן נשמר כהערה; הטכנאי מקבל הסבר |
| האירוע הועבר לטכנאי אחר | נדחה (בעלות); נשמר כהערה לבדיקת הסדרן |
| המעבר כבר אינו חוקי מהמצב הנוכחי | מוצג המצב העדכני, והטכנאי מחליט |

**למה לא Last-Write-Wins:** הוא היה מאפשר לשעון או לתזמון של מכשיר לדרוס החלטת סדרן, ולעקוף את ה-State Machine. **דבר לא נמחק בשקט.**

### 9.4 מה מתווסף או משתנה

| רכיב | שינוי |
|---|---|
| Angular | PWA, IndexedDB, תור פעולות, חיווי מצב, מסך קונפליקטים |
| API | endpoint לקליטת פעולות; endpoint ל-delta ("מה השתנה מאז") |
| DB | טבלת פעולות שעובדו; סמן שינויים; סימון הסרת שיוך |
| היסטוריה | שמירת זמן ביצוע (לקוח) וזמן קליטה (שרת). הסדר נקבע בשרת |
| אבטחה | נדרשים refresh tokens (כיום out of scope); הגנה על מידע במכשיר |
| התראות | מכשיר לא מקוון יקבל Push רק בשובו, בכפוף ל-TTL |

**Trade-off:** Offline מוסיף מורכבות משמעותית בלקוח ובבדיקות. הייתי מתחיל מהיקף צר (צפייה, שינוי סטטוס והערות) ולא מאפשר פעולות סדרן ב-Offline.

---

## 10. שימוש בכלי AI

### 10.1 כלים ואופן העבודה

| כלי | שימוש | שלב |
|---|---|---|
| Claude (Opus) | ניסוח חלופות ו-trade-offs ל-ADRs; review והכנת ההגשה; דיבוג | החלטות, הגשה |
| Claude (Sonnet) | מסמך ארכיטקטורה, שלד הריפו, State Machine ובדיקות, ה-Flow, מסך הסדרן | 2–6 |
| Claude Desktop עם תיקייה מחוברת | כתיבת קוד ו-commits בריפו המקומי | 3–7 |

**אופן העבודה:**
- כל שלב בשיחה נפרדת, עם מסמך handoff בסופו (מה הוחלט, מה פתוח, מה השלב הבא צריך). כך כל החלטה נשארה כתובה ונבדקה מול השלב הבא, ולא נשענה על "זיכרון" של השיחה.
- **ההחלטות התקבלו על ידי.** ה-AI הציע חלופות והצביע על סתירות; כל החלטה אושרה במפורש ונרשמה כעדכון ADR.
- **כל קוד הורץ אצלי** על Windows + Docker: `dotnet build`, ‏`dotnet test`, ‏`docker compose up --build`, בדיקת E2E ובדיקת דפדפן, עם לוגים שנבדקו אחרי כל שלב.
- commit לכל צעד לוגי, ו-`.gitignore` לסודות לפני הקוד הראשון.

### 10.2 מה נבדק, שונה או נדחה

| נושא | מה קרה | איך התגלה | התוצאה |
|---|---|---|---|
| גבולות retry ו-DeadLetter | הנוסח הראשון: כל `4xx` ל-DeadLetter ותקרה של 20 ניסיונות / 24 שעות | מעבר על המסמך מול העיקרון "שגיאה זמנית = ניסיון נוסף": `408` / `429` זמניות, ומפתח Agent שגוי היה מעביר את כל התור ל-DeadLetter | **שונה:** סיווג לפי קוד, גיל מרבי של 7 ימים בלי תקרת ניסיונות, ועצירת תור ב-`401` / `403` (3.6) |
| גרסת .NET | התכנון התחיל ב-.NET 8 | בדיקת מחזור התמיכה: הסתיים ב-10.11.2026 | **שונה** ל-.NET 10 LTS |
| ייחודיות `IngestionKey` | unique index רגיל | collation ברירת המחדל אינו מבחין ברישיות, ואירוע `a-1` היה נבלע ככפילות של `A-1` | **שונה:** collation בינארי, עם בדיקת E2E |
| מיון רשימת הסדרן | המסמך קבע `OccurredAt`, והקוד מיין לפי `ReceivedAt` | בלוג של תרחיש השבתת שרת: אירועים 2 ו-3 נמסרו לפני 1 | **תוקן** בקוד לפי המסמך, עם סימון "נקלט באיחור" |
| תפקיד האינדקס `(Status, ReceivedAt)` | המסמך הציג אותו כמשרת את לוח הסדרן | בדיקת השאילתה בפועל | **תוקן במסמך** (5.2); האינדקס נשמר במודע |
| Web Push | הוחלט תחילה להשאירו מחוץ למימוש | קריאה חוזרת של המטלה: סעיף 3 דורש התראה בדפדפן סגור | **ההחלטה בוטלה:** נבחרה הפרשנות המחמירה לסדרן (8.1) |
| בדיקות שעברו על גרסה ישנה | סקריפט הבדיקה בנה image בפרויקט בדיקה, והמערכת שנשארה רצה הועלתה בלי `--build` | ב-Chrome וב-Edge לא נראה שינוי שהבדיקות "אישרו" | **תוקן** הסקריפט; הלקח נכנס ל-README ול-8.3 |
| כפתור "הצג" בלי משוב | הבדיקה האוטומטית עברה | שימוש ידני: כשאין לאן לגלול, הלחיצה לא עשתה דבר נראה | **שונה:** גלילה והבהוב של השורה |
| Outbox: EF Core או SQL ישיר | EF Core כבר קיים בשרת | שקילת המחיר: שתי טבלאות בלי קשרים מול migrations ב-Agent | **נבחר SQL ישיר**, עם המחיר (שדרוג סכימה ידני) מתועד |
| אחסון סוד המקור כ-hash | הצעה לשמור hash במקום הסוד | אימות HMAC מחייב את הסוד עצמו | **נדחה** (3.4) |

### 10.3 איך אומתו התוצרים
- `dotnet build` בלי אזהרות ו-198 Unit Tests עוברים.
- `docker compose up --build` מאפס, ובדיקת E2E אוטומטית (21 בדיקות): התחברות, האזנה ל-SignalR, קליטה, כפילויות, דחיות אימות וולידציה, השבתת שרת והתאוששות.
- בדיקת דפדפן אוטומטית למסך הסדרן, ומעבר ידני ב-Chrome וב-Edge.
- חיפוש סודות ו-`access_token` בלוגים.
- התאמה בין המסמך לקוד לפני ההגשה.
