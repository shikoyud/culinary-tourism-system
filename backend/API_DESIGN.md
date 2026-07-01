# REST API Design

Target base path: `/api/v1`

This contract is based on:
- `references/abc.docx`
- `references/PRD_Quan4_Culinary_Tourism_System.docx`
- `references/system-presentation-standalone.html`
- `docker/postgres/init.sql`

## Domain Mapping

The SQL seed uses different table names from the product language. The API should keep user-facing resource names while mapping them clearly to the database.

| API resource | Database table(s) | Notes |
| --- | --- | --- |
| users | `Users`, `UserShops` | Roles: `0 = Admin`, `1 = Vendor`. Vendors can own one or more shops. |
| shops | `Shops`, `ShopHours`, `UserShops` | A shop is the business/vendor location. |
| pois | `Zones`, `ZoneTranslations`, `Narrations` | A POI is a zone/stop on the public map. |
| tours | `Tours`, `TourTranslations`, `TourZones` | Ordered groups of POIs. |
| favorites | `GuestFavorites` | Guest-based favorites, keyed by `guestId`. |
| audio | `Narrations` | Text, generated audio URL, status, approval state. |
| qrcode | `QrDeepLinks` | QR tokens resolve to a tour, POI, shop, or other target. |
| settings | `AppSettings` | Admin-managed system settings. |

`/categories` is not backed by a table in the seed. If the UI needs category filters, expose derived zone/shop types as read-only metadata. Do not add category CRUD unless the database gets a `Categories` table.

`/reviews` is not backed by the seed. The current supported "review" flow is narration/content approval through `Narrations.ApprovalStatus`. User ratings/reviews should be treated as a future module unless a reviews table is added.

## Conventions

- IDs are UUID strings.
- Auth uses JWT access tokens plus refresh tokens. Web clients should prefer httpOnly cookies; API clients may use `Authorization: Bearer <token>`.
- Timestamps are ISO-8601 UTC.
- List endpoints support `page`, `pageSize`, `sort`, and `order` unless stated otherwise.
- Public endpoints return only active, visible records: `Zones.IsActive = true`, `IsHidden = false`, `IsLocked = false`.
- Vendor endpoints are scoped to shops linked through `UserShops`.
- Admin endpoints can access all records.

Common response envelope:

```json
{
  "data": {},
  "meta": {
    "page": 1,
    "pageSize": 20,
    "total": 100
  }
}
```

Common error response:

```json
{
  "error": {
    "code": "VALIDATION_ERROR",
    "message": "Human-readable message",
    "details": {}
  }
}
```

## API Structure

```text
/api/v1
  /auth
  /users
  /shops
  /shop-hours
  /categories
  /pois
  /tours
  /favorites
  /audio
  /qrcode
  /analytics
  /admin
  /settings
```

## 1. Authentication

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| POST | `/api/v1/auth/register` | Public | Register a vendor account. New vendors should be inactive until admin approval. |
| POST | `/api/v1/auth/login` | Public | Login with username/email and password. |
| POST | `/api/v1/auth/logout` | Authenticated | Revoke refresh token / clear auth cookies. |
| GET | `/api/v1/auth/me` | Authenticated | Return current user, role, shops, and permissions. |
| POST | `/api/v1/auth/refresh` | Refresh token | Issue a new access token. |
| POST | `/api/v1/auth/change-password` | Authenticated | Change current user's password. |

Register request:

```json
{
  "username": "vendor01",
  "password": "Secret123!",
  "fullName": "Nguyen Van A",
  "email": "vendor@example.com",
  "shopName": "Vinh Khanh Seafood",
  "shopAddress": "Street 48, District 4",
  "phoneNumber": "0900000000"
}
```

## 2. Users

### Current User

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/users/me` | Authenticated | Get current user profile. |
| PUT | `/api/v1/users/me` | Authenticated | Update own profile fields. |
| GET | `/api/v1/users/me/shops` | Vendor | List shops assigned to the current vendor. |

### Admin Only

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/users` | Admin | List users by role/status/search. |
| POST | `/api/v1/users` | Admin | Create an admin or vendor user. |
| GET | `/api/v1/users/{id}` | Admin | Get user detail. |
| PUT | `/api/v1/users/{id}` | Admin | Update user profile, role, or shop assignments. |
| PATCH | `/api/v1/users/{id}/activate` | Admin | Set `IsActive = true`. |
| PATCH | `/api/v1/users/{id}/deactivate` | Admin | Set `IsActive = false`. |
| DELETE | `/api/v1/users/{id}` | Admin | Delete or soft-delete a user. Prefer deactivate if related records exist. |

## 3. Shops

Shops represent businesses. POIs/zones can be linked to shops by `Zones.ShopId`.

### Public

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/shops` | Public | List active shops, optionally with open status. |
| GET | `/api/v1/shops/{id}` | Public | Get shop details, hours, and public POIs. |

Query parameters:
- `keyword`
- `lat`, `lng`, `radius`
- `openNow`
- `page`, `pageSize`

### Vendor

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/shops/my` | Vendor | List shops owned by current vendor. |
| PUT | `/api/v1/shops/{id}` | Vendor owner/Admin | Update shop profile fields. |
| POST | `/api/v1/shops/{id}/image` | Vendor owner/Admin | Upload or replace shop image. |

### Admin

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| POST | `/api/v1/shops` | Admin | Create a shop and optionally assign vendors. |
| PUT | `/api/v1/shops/{id}` | Admin | Update any shop. |
| DELETE | `/api/v1/shops/{id}` | Admin | Delete shop if no dependent POIs, or archive in implementation. |
| POST | `/api/v1/shops/{id}/vendors/{userId}` | Admin | Assign vendor to shop. |
| DELETE | `/api/v1/shops/{id}/vendors/{userId}` | Admin | Remove vendor assignment. |

## 4. Shop Hours

Backed by `ShopHours`.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/shops/{shopId}/hours` | Public | List weekly hours for a shop. |
| PUT | `/api/v1/shops/{shopId}/hours` | Vendor owner/Admin | Replace full weekly schedule. |
| POST | `/api/v1/shops/{shopId}/hours` | Vendor owner/Admin | Add one opening interval. |
| PUT | `/api/v1/shop-hours/{id}` | Vendor owner/Admin | Update one interval. |
| DELETE | `/api/v1/shop-hours/{id}` | Vendor owner/Admin | Delete one interval. |

Hour payload:

```json
{
  "dayOfWeek": 1,
  "openTime": "08:00:00",
  "closeTime": "22:00:00"
}
```

`dayOfWeek`: `0 = Sunday`, `1 = Monday`, ..., `6 = Saturday`.

## 5. Categories

There is no `Categories` table in `init.sql`. Keep this as a read-only compatibility endpoint if the UI needs filters.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/categories` | Public | Return derived POI category/zone type options. |
| GET | `/api/v1/categories/{id}` | Public | Return one derived option. |

Recommended response source:
- `Zones.ZoneType`
- `Zones.IsMain`
- optional static labels in `AppSettings`

Do not implement:
- `POST /categories`
- `PUT /categories/{id}`
- `DELETE /categories/{id}`

## 6. POIs

API POIs map to `Zones`. Public POIs should include shop data, translations, and narration status when needed.

### Public

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/pois` | Public | List/search public POIs. |
| GET | `/api/v1/pois/{id}` | Public | Get POI detail. |
| GET | `/api/v1/pois/load-all` | Public | Offline-first snapshot for PWA clients. |
| GET | `/api/v1/pois/nearby` | Public | Nearby POIs by coordinates. |

Supported query parameters for `GET /pois`:
- `keyword`
- `lat`, `lng`, `radius`
- `sort=distance|name|createdAt|orderIndex`
- `shopId`
- `zoneType`
- `isMain`
- `lang`
- `page`, `pageSize`

Use `lng`, not `longtitude`.

Example:

```http
GET /api/v1/pois?keyword=seafood&lat=10.758&lng=106.706&radius=500&sort=distance&lang=en
```

### Vendor

Vendors can manage only POIs whose `ShopId` belongs to one of their assigned shops.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/pois/my` | Vendor | List POIs owned by current vendor. |
| POST | `/api/v1/pois` | Vendor/Admin | Create a POI for an owned shop. Vendor-created POIs may start inactive or pending approval. |
| PUT | `/api/v1/pois/{id}` | Vendor owner/Admin | Update POI fields. |
| DELETE | `/api/v1/pois/{id}` | Vendor owner/Admin | Delete or request deletion depending on moderation rules. |

Create/update payload:

```json
{
  "shopId": "uuid",
  "name": "Grilled Seafood Stop",
  "imageUrl": "https://example.com/image.jpg",
  "latitude": 10.758,
  "longitude": 106.706,
  "radius": 30,
  "orderIndex": 1,
  "zoneType": 1,
  "isMain": true,
  "isHidden": false,
  "translations": [
    {
      "language": "vi",
      "description": "Mo ta tieng Viet"
    },
    {
      "language": "en",
      "description": "English description"
    }
  ]
}
```

### Admin

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| PATCH | `/api/v1/pois/{id}/activate` | Admin | Set `IsActive = true`. |
| PATCH | `/api/v1/pois/{id}/deactivate` | Admin | Set `IsActive = false`. |
| PATCH | `/api/v1/pois/{id}/lock` | Admin | Set `IsLocked = true` and store `LockReason`. |
| PATCH | `/api/v1/pois/{id}/unlock` | Admin | Clear locked state. |
| PATCH | `/api/v1/pois/{id}/hide` | Admin | Set `IsHidden = true`. |
| PATCH | `/api/v1/pois/{id}/show` | Admin | Set `IsHidden = false`. |
| PUT | `/api/v1/pois/{id}/translations/{language}` | Admin | Upsert localized description. |

## 7. Tours

Tours are ordered collections of POIs, backed by `Tours`, `TourTranslations`, and `TourZones`.

### Public

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/tours` | Public | List tours. |
| GET | `/api/v1/tours/{id}` | Public | Get tour detail with ordered POIs. |
| GET | `/api/v1/tours/{id}/pois` | Public | Get POIs in tour order. |

Query parameters:
- `keyword`
- `lang`
- `durationMin`
- `durationMax`

### Admin

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| POST | `/api/v1/tours` | Admin | Create tour. |
| PUT | `/api/v1/tours/{id}` | Admin | Update tour base fields. |
| DELETE | `/api/v1/tours/{id}` | Admin | Delete tour and `TourZones` links. |
| PUT | `/api/v1/tours/{id}/translations/{language}` | Admin | Upsert localized tour name/description. |
| PUT | `/api/v1/tours/{id}/pois` | Admin | Replace ordered POI list. |
| POST | `/api/v1/tours/{id}/pois/{poiId}` | Admin | Add one POI to a tour. |
| PATCH | `/api/v1/tours/{id}/pois/{poiId}` | Admin | Update `OrderIndex`. |
| DELETE | `/api/v1/tours/{id}/pois/{poiId}` | Admin | Remove POI from tour. |

Tour POI order payload:

```json
{
  "items": [
    { "poiId": "uuid", "orderIndex": 1 },
    { "poiId": "uuid", "orderIndex": 2 }
  ]
}
```

## 8. Favorites

Backed by `GuestFavorites`. Guests do not need login; clients must send a stable anonymous `guestId`.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/favorites` | Guest | List favorite POIs for `guestId`. |
| POST | `/api/v1/favorites` | Guest | Add a POI to favorites. |
| DELETE | `/api/v1/favorites/{poiId}` | Guest | Remove a POI from favorites. |
| POST | `/api/v1/favorites/sync` | Guest | Sync offline favorite mutations. |

Required header or query:
- `X-Guest-Id: <guest-id>`
- or `?guestId=<guest-id>`

Create payload:

```json
{
  "poiId": "uuid"
}
```

Offline sync payload:

```json
{
  "guestId": "device-generated-id",
  "operations": [
    {
      "type": "add",
      "poiId": "uuid",
      "clientTimestamp": "2026-06-24T00:00:00Z"
    }
  ]
}
```

## 9. Reviews

No reviews table exists in `init.sql`, so do not expose user review/rating CRUD in the current API.

Use these supported alternatives:

| Need | Endpoint |
| --- | --- |
| Admin approves/rejects narration | `/api/v1/audio/narrations/{id}/approve`, `/reject` |
| Vendor/admin edits content | `/api/v1/pois/{id}` and `/api/v1/audio/narrations/{id}` |
| Analytics for interest/popularity | `/api/v1/analytics/*` |

Future review module, only after adding a table:

```text
GET    /api/v1/reviews?poiId={id}
POST   /api/v1/reviews
PUT    /api/v1/reviews/{id}
DELETE /api/v1/reviews/{id}
PATCH  /api/v1/reviews/{id}/approve
PATCH  /api/v1/reviews/{id}/reject
```

## 10. Audio and Narrations

Backed by `Narrations`.

### Public

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/audio/languages` | Public | Supported narration languages. |
| GET | `/api/v1/audio/pois/{poiId}` | Public | Get approved narrations/audio URLs for a POI. |
| GET | `/api/v1/audio/pack-manifest` | Public | Offline audio pack manifest. |
| POST | `/api/v1/audio/tts` | Public rate-limited | Generate temporary TTS audio from text. |

TTS payload:

```json
{
  "text": "Welcome to Vinh Khanh food street.",
  "language": "en",
  "voiceId": "en-US-AriaNeural"
}
```

### Vendor/Admin

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/audio/narrations` | Vendor/Admin | List narrations by POI, language, audio status, approval status. |
| GET | `/api/v1/audio/narrations/{id}` | Vendor owner/Admin | Get narration detail. |
| POST | `/api/v1/audio/narrations` | Vendor owner/Admin | Create narration text for a POI/language. |
| PUT | `/api/v1/audio/narrations/{id}` | Vendor owner/Admin | Update narration text or voice. Set approval pending if vendor edits. |
| POST | `/api/v1/audio/narrations/{id}/generate` | Vendor owner/Admin | Generate or regenerate audio file. |
| DELETE | `/api/v1/audio/narrations/{id}` | Admin | Delete narration. |

### Admin Approval

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| PATCH | `/api/v1/audio/narrations/{id}/approve` | Admin | Set `ApprovalStatus = approved`. |
| PATCH | `/api/v1/audio/narrations/{id}/reject` | Admin | Set `ApprovalStatus = rejected`, with note if implemented. |
| PATCH | `/api/v1/audio/narrations/{id}/mark-processing` | Admin/System | Set `AudioStatus = processing`. |
| PATCH | `/api/v1/audio/narrations/{id}/mark-failed` | Admin/System | Set `AudioStatus = failed`. |

Narration payload:

```json
{
  "poiId": "uuid",
  "language": "en",
  "text": "English narration text",
  "voiceId": "en-US-AriaNeural"
}
```

## 11. QR Code

Backed by `QrDeepLinks`. Tokens should be stored as hashes only.

### Public

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/qrcode/resolve/{token}` | Public | Resolve a QR token to target type/id and increment usage if valid. |
| POST | `/api/v1/qrcode/scan` | Public | Resolve token and optionally submit scan analytics context. |

Resolve response:

```json
{
  "targetType": "tour",
  "targetId": "uuid",
  "label": "Vinh Khanh Main Tour",
  "isActive": true
}
```

### Admin

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/qrcode` | Admin | List QR deep links. |
| POST | `/api/v1/qrcode` | Admin | Create a QR deep link and return the raw token once. |
| GET | `/api/v1/qrcode/{id}` | Admin | Get QR metadata. |
| PATCH | `/api/v1/qrcode/{id}` | Admin | Update label, expiry, max uses, or target. |
| PATCH | `/api/v1/qrcode/{id}/activate` | Admin | Set `IsActive = true`. |
| PATCH | `/api/v1/qrcode/{id}/deactivate` | Admin | Set `IsActive = false`. |
| POST | `/api/v1/qrcode/{id}/rotate` | Admin | Generate a new token hash for the same QR record. |
| DELETE | `/api/v1/qrcode/{id}` | Admin | Delete or deactivate QR record. |

Create payload:

```json
{
  "targetType": "tour",
  "targetId": "uuid",
  "label": "Main tour QR",
  "expiresAt": "2026-12-31T23:59:59Z",
  "maxUses": 10000
}
```

## 12. Analytics

The PRD requires dashboard metrics, heatmaps, access logs, favorite/audio interest, QR scans, and active-user monitoring. The SQL seed does not include analytics tables, so these endpoints are target design. Implement with additional tables, event storage, or read models.

### Public Collection

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| POST | `/api/v1/analytics/collect` | Public consented | Submit batched client events. |
| POST | `/api/v1/analytics/location` | Public consented | Submit coarse location/heartbeat for heatmap if consented. |

Event payload:

```json
{
  "guestId": "anonymous-device-id",
  "sessionId": "session-id",
  "events": [
    {
      "type": "poi_view",
      "targetId": "uuid",
      "timestamp": "2026-06-24T00:00:00Z",
      "metadata": {
        "source": "map"
      }
    }
  ]
}
```

Recommended event types:
- `app_open`
- `poi_view`
- `tour_view`
- `favorite_add`
- `favorite_remove`
- `audio_play`
- `audio_complete`
- `qr_scan`
- `search`
- `location_ping`

### Admin Read Models

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/analytics/dashboard` | Admin | KPI summary: POIs, audio plays, favorites, QR scans, active users. |
| GET | `/api/v1/analytics/traffic` | Admin | Visits by day/hour. |
| GET | `/api/v1/analytics/pois/trending` | Admin | Top POIs by views, favorites, audio plays. |
| GET | `/api/v1/analytics/heatmap` | Admin | Heatmap points for map view. |
| GET | `/api/v1/analytics/qr-scans` | Admin | QR scan metrics. |
| GET | `/api/v1/analytics/vendor-registrations` | Admin | Vendor registration counts by day/month. |
| GET | `/api/v1/analytics/activity-log` | Admin | Recent user/system activity. |

### Vendor Read Models

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/analytics/my/shops` | Vendor | KPI summary for owned shops. |
| GET | `/api/v1/analytics/my/pois` | Vendor | Views/favorites/audio plays for owned POIs. |

## 13. Admin

Admin endpoints group operational workflows that span multiple resources. CRUD should still live under its resource where possible.

### Dashboard

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/admin/dashboard` | Admin | Aggregated admin dashboard. |
| GET | `/api/v1/admin/activity` | Admin | Activity/audit feed. |

### Vendor Approval

The current SQL seed has `Users.IsActive`, but no registration approval table. Use inactive vendor users as the minimal implementation.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/admin/vendors/pending` | Admin | List inactive vendor registrations. |
| PATCH | `/api/v1/admin/vendors/{userId}/approve` | Admin | Activate vendor and optionally assign/create shop. |
| PATCH | `/api/v1/admin/vendors/{userId}/reject` | Admin | Reject vendor registration. Minimal implementation may deactivate/delete. |

### Content Moderation

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/admin/pois/pending` | Admin | List vendor-created or locked POIs awaiting review. |
| PATCH | `/api/v1/admin/pois/{id}/approve` | Admin | Approve and activate POI. |
| PATCH | `/api/v1/admin/pois/{id}/reject` | Admin | Reject or lock POI with reason. |
| GET | `/api/v1/admin/narrations/pending` | Admin | List pending narrations. |

### Settings

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/settings` | Admin | List app settings. |
| GET | `/api/v1/settings/{key}` | Admin | Get one app setting. |
| PUT | `/api/v1/settings/{key}` | Admin | Upsert setting value. |
| DELETE | `/api/v1/settings/{key}` | Admin | Delete setting. |

## Implementation Priority

1. Auth and users: `/auth/*`, `/users/me`, admin user activation.
2. Core content: `/shops`, `/shop-hours`, `/pois`, `/tours`.
3. Guest experience: `/favorites`, `/audio/languages`, `/audio/pois/{poiId}`, `/qrcode/resolve/{token}`.
4. Admin operations: activation/deactivation, vendor approval, narration approval.
5. Analytics: collect events first, then dashboard/read-model endpoints.
6. Future modules: user reviews/ratings, category CRUD, notifications, AI enhancement, server-side geofence.

## Corrections From Original Draft

- Use `/api/v1` for versioning.
- Add `/shops`; shops are first-class in the database.
- Keep `/pois` as the API name, but map it to `Zones`.
- Add `/shop-hours`; it is a real table and vendor use case.
- Make `/categories` read-only metadata because the seed has no category table.
- Remove current `/reviews` CRUD because the seed has no reviews table.
- Use `lng` / `longitude`; avoid the typo `longtitude`.
- Separate public, vendor-owned, and admin-only POI operations.
- Add missing tour, favorite, audio/narration, QR, analytics, and settings endpoints.
