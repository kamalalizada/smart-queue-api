# Smart Queue API

## Layihə haqqında

Kiçik xidmət mərkəzi üçün növbə idarəetmə API-si. Müştərilər növbəyə yazılır, operatorlar (counter-lər) növbəti müştərini çağırır, müştəri növbədəki yerini görə və növbədən çıxa bilər.

- Bir ortaq növbə, bir neçə operator (default 5, `appsettings.json` → `Queue:CounterCount`).
- Müştəri statusları: `Waiting` → `Serving` → `Completed`, növbədən çıxanda `Cancelled`.
- Eyni anda çağırılan `/next` sorğuları heç vaxt eyni müştərini iki dəfə vermir ([aşağıda izah](#next-üçün-həll-concurrency)).

## Texnologiyalar

| | |
|---|---|
| Dil / framework | C#, .NET 10, ASP.NET Core Web API (controllers) |
| Database | PostgreSQL 17 |
| ORM | Entity Framework Core 10 + Npgsql (migration-lar ilə) |
| Sənədləşmə | Swagger (Swashbuckle) |
| Testlər | xUnit, Testcontainers (real PostgreSQL), `WebApplicationFactory` |
| Konteyner | Docker, Docker Compose |

## İşə salmaq

### Variant 1 — yalnız Docker (tövsiyə olunur)

Lazım olan: [Docker Desktop](https://www.docker.com/products/docker-desktop/).

```bash
git clone https://github.com/kamalalizada/smart-queue-api.git
cd smart-queue-api
docker compose up --build
```

Swagger: **http://localhost:8080/swagger**

Database cədvəlləri ilk açılışda avtomatik yaradılır (EF Core migration).

### Variant 2 — lokal .NET ilə

Lazım olan: .NET 10 SDK və Docker (yalnız database üçün).

```bash
docker compose up -d postgres
dotnet run --project src/SmartQueue.Api
```

Swagger: **http://localhost:5056/swagger**

### Testlər

```bash
dotnet test
```

Testlər Docker-də ayrıca, müvəqqəti PostgreSQL konteyneri qaldırır, ona görə Docker işləməlidir. Hazırkı database-ə toxunmurlar.

## API endpoint-lər

| Metod | URL | Nə edir | Cavablar |
|---|---|---|---|
| `POST` | `/api/queue` | Müştərini növbəyə əlavə edir | `201` müştəri + yeri, `400` ad boşdur / 100 simvoldan uzundur |
| `GET` | `/api/queue` | Hazırda xidmət olunanlar və gözləyənlər | `200` |
| `GET` | `/api/queue/{id}` | Müştəri və növbədəki yeri | `200`, `404` |
| `POST` | `/api/queue/next` | Counter növbəti müştərini çağırır | `200` çağırılan müştəri, `204` növbə boşdur, `400` səhv counter |
| `DELETE` | `/api/queue/{id}` | Gözləyən müştərini növbədən çıxarır | `204`, `404`, `409` müştəri artıq gözləmir |

Xətalar standart [ProblemDetails](https://www.rfc-editor.org/rfc/rfc9457) formatında qaytarılır.

### Nümunələr

**Növbəyə yazılmaq**

```http
POST /api/queue
{ "name": "Kamal" }
```

```json
201 Created
{
  "id": 1,
  "name": "Kamal",
  "status": "Waiting",
  "position": 1,
  "counter": null,
  "createdAt": "2026-12-07T10:00:00Z",
  "calledAt": null,
  "completedAt": null
}
```

`id` eyni zamanda talon nömrəsidir.

**Növbəti müştərini çağırmaq**

```http
POST /api/queue/next
{ "counter": 2 }
```

Bir çağırışda iki iş görülür:
1. Bu counter-də hazırda xidmət olunan müştəri `Completed` olur.
2. Növbədə ən əvvəl gələn `Waiting` müştəri `Serving` olur və bu counter-ə təyin olunur.

Növbə boşdursa, `204 No Content` qaytarılır (əvvəlki müştəri yenə `Completed` olur).

**Növbəni görmək**

```json
GET /api/queue → 200 OK
{
  "serving": [
    { "id": 1, "name": "Kamal", "status": "Serving", "counter": 2, "position": null, ... }
  ],
  "waiting": [
    { "id": 2, "name": "Murad", "status": "Waiting", "position": 1, ... },
    { "id": 3, "name": "Leyla", "status": "Waiting", "position": 2, ... }
  ]
}
```

**Müştərinin yeri** — `GET /api/queue/3` gözləyən müştəri üçün `position` qaytarır. Xidməti bitmiş və ya ləğv olunmuş müştəri də tapılır (`200`), sadəcə `position: null` olur və statusu görünür.

**Növbədən çıxmaq** — `DELETE /api/queue/3`. Müştəri silinmir, statusu `Cancelled` olur (tarixçə qalır). Yalnız `Waiting` müştəri çıxarıla bilər; artıq çağırılmış müştəri üçün `409 Conflict`.

## Database

PostgreSQL, bir cədvəl — `customers`:

| Sütun | Tip | Qeyd |
|---|---|---|
| `id` | `integer` identity | Primary key, talon nömrəsi |
| `name` | `varchar(100)` | Boş ola bilməz |
| `status` | `varchar(20)` | `Waiting`, `Serving`, `Completed`, `Cancelled` |
| `counter` | `integer` null | Müştərini çağıran operator |
| `created_at` | `timestamptz` | Növbəyə yazıldığı vaxt |
| `called_at` | `timestamptz` null | Çağırıldığı vaxt |
| `completed_at` | `timestamptz` null | Xidmətin bitdiyi vaxt |

**Növbədəki yer saxlanmır, hesablanır**: özündən əvvəl (`id` kiçik olan) neçə `Waiting` müştəri varsa + 1. Belə olanda kimsə növbədən çıxanda digərlərinin yerini yeniləmək lazım gəlmir və yer heç vaxt "köhnəlmir".

Qaydalar yalnız kodda yox, database-də də qorunur:

- `ux_customers_counter_serving` — `status = 'Serving'` olan sətirlər üçün `counter` üzrə **unique partial index**: bir counter eyni anda yalnız bir müştəriyə xidmət edə bilər.
- `ix_customers_waiting` — yalnız gözləyən müştərilər üzrə index: "ilk gözləyən" tez tapılır.
- Check constraint-lər: ad boş ola bilməz, status yalnız 4 dəyərdən biri, `Serving` müştərinin mütləq counter-i olmalıdır.

## `/next` üçün həll (concurrency)

**Problem:** iki operator eyni anda `/next` basır. Hər iki sorğu "ilk gözləyən müştəri"ni oxuyur, ikisi də eyni müştərini tapır və ikisi də onu çağırır.

**Həll:** müştəri seçimi database səviyyəsində, bir transaction içində, sətir kilidi ilə edilir:

```sql
SELECT * FROM customers
WHERE status = 'Waiting'
ORDER BY id
LIMIT 1
FOR UPDATE SKIP LOCKED;
```

- `FOR UPDATE` — tapılan müştəri sətri transaction bitənə qədər kilidlənir; başqa sorğu onu götürə bilmir.
- `SKIP LOCKED` — başqa sorğu kilidli sətri gözləmir, onu ötüb **növbəti** gözləyən müştərini götürür.

Nəticədə iki operator eyni anda bassa, biri 5 nömrəli, digəri 6 nömrəli müştərini alır — heç kim gözləmir və heç kim eyni müştərini almır. Kilid ancaq database-də olduğu üçün API bir neçə instansda işləsə də həll işləyir (`lock` kimi proses daxili həllərdən fərqli olaraq).

Əlavə qoruma:

1. **Eyni counter-in paralel çağırışları** (məs. operator düyməni iki dəfə basdı) `pg_advisory_xact_lock(counter)` ilə növbəyə düzülür. Fərqli counter-lər bir-birini gözləmir.
2. **`DELETE` ilə `/next` yarışı** — `DELETE` müştəri sətrini `FOR UPDATE` ilə kilidləyir, ona görə artıq çağırılmış müştəri "ləğv olunmuş" ola bilməz: ya `DELETE` qalib gəlir (`/next` o müştərini ötür), ya da `/next` (`DELETE` → `409`).
3. **Son müdafiə xətti** — yuxarıdakı unique partial index: kodda səhv olsa belə database bir counter-də iki `Serving` müştəriyə icazə vermir.

**Yoxlanılıb:** [ConcurrencyTests.cs](tests/SmartQueue.Tests/ConcurrencyTests.cs) real PostgreSQL üzərində 40 paralel `/next` göndərir və hər müştərinin yalnız bir dəfə çağırıldığını yoxlayır. Kilidlərdən hər hansı biri koddan silinəndə bu testlər yıxılır.

## Layihənin strukturu

```
src/SmartQueue.Api/
  Controllers/QueueController.cs   HTTP qatı: sorğu → servis → status kodu
  Services/QueueService.cs         Biznes məntiqi, /next transaction-u
  Models/Customer.cs               Müştəri və status keçidləri
  Data/                            DbContext, cədvəl konfiqurasiyası, migration-lar
  Contracts/                       Sorğu/cavab DTO-ları
tests/SmartQueue.Tests/            İnteqrasiya testləri (real PostgreSQL)
```
