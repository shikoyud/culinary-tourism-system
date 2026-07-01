# Culinary Tourism System – Backend

## Prerequisites
- Make sure you have the following installed:
    - .NET SDK
    - Docker
## 1. Start the database
- The project uses Docker Compose to run a PostgreSQL database.
- Navigate to the compose directory and start the services:
```bash
cd docker/postgres
docker compose up -d
```
- This will:
    - Start a PostgreSQL container
    - Expose it on localhost:5432
    - Create a default database
## 2. Configurate the application
- Add the following configuration to `appsettings.Development.json`:
```json
{
  ...,
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=6767"
  }
}
```

## 3. Local setup

- Frontend dev origin is allowed from `http://localhost:5173`.
- OpenAPI is available in development at `/openapi/v1.json`.
- The Docker seed includes Vietnamese data for shops, POIs, tours, audio, reviews, favorites, QR links, and admin settings.
- Delete the existing Docker volume before re-seeding after schema/data changes:
```bash
cd docker/postgres
docker compose down -v
docker compose up -d
```

Seeded accounts:

| Role | Username | Password |
| --- | --- | --- |
| Admin | `admin` | `Admin@123` |
| Vendor | `vendor_vinhkhanh` | `Vendor@123` |
| Pending vendor | `vendor_pending` | `Vendor@123` |

Seeded QR scan tokens:

| Target | Token |
| --- | --- |
| POI: Pho oc Vinh Khanh | `poi-vinh-khanh-q4` |
| Tour: An vat Quan 4 | `tour-am-thuc-q4` |
| Shop: Cho Xom Chieu | `shop-xom-chieu-q4` |

Frontend clients should send authenticated requests with:
```http
Authorization: Bearer <accessToken>
```

## 3.1 Narration generation setup

The backend now supports async zone localization and narration generation.

Required runtime pieces:

- A translation API. The backend supports native Ollama `POST /api/chat` when `Translation:BaseUrl` is an Ollama root URL such as `http://localhost:11434`, and OpenAI-compatible `POST /chat/completions` when the base URL ends in `/v1`.
- A local `supertonic serve` instance for text-to-speech.

Relevant config:

```json
{
  "NarrationGeneration": {
    "Enabled": true,
    "SupertonicBaseUrl": "http://127.0.0.1:8000",
    "DefaultMediaType": "ogg",
    "DefaultVoiceId": "M1",
    "DefaultModel": "supertone"
  },
  "Translation": {
    "BaseUrl": "http://localhost:11434",
    "ApiKey": "",
    "Model": "gemma:latest"
  }
}
```

For OpenAI-compatible providers, use a `/v1` base URL instead:

```json
{
  "Translation": {
    "BaseUrl": "https://your-openai-compatible-host/v1",
    "ApiKey": "your-api-key",
    "Model": "your-translation-model"
  }
}
```

After resetting the Docker volume, use the admin-only localization backfill endpoint to queue narration generation for seeded POIs:

```http
POST /api/admin/localization/backfill
Authorization: Bearer <admin access token>
```

## 4. Project structure
```
.
├── Program.cs
├── src
│   ├── Domain
│   ├── Features
│   ├── Infrastructure
│   └── Shared
└── testing
```
### Domain
- Contains core business entities that typically map one-to-one with database tables.
### Features
- Organized by business capability (vertical slice architecture).
- Each feature contains everything it needs:
    - Controllers (API layer)
    - Services (business logic)
    - DTOs (request/response models)
    - Feature-specific entities
### Infrastructure
- Handles external systems and technical concerns.
   - Database access (AppDbContext)
   - EF Core configuration
   - Persistence layer
This layer connects the application to PostgreSQL.
### Shared
- Common utilities used across multiple features.
    - `Errors` → custom exceptions / error handling
    - `Extensions` → extension methods
    - `Helpers` → reusable helper classes
### Testing
- Contains HTTP-based integration tests.
### Program.cs
- Application entry point
