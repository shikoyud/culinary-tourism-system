# REST API Design

This design is based on:

- `references/PRD_Quan4_Culinary_Tourism_System.docx`
- `references/abc.docx`
- `references/system-presentation-standalone.html`
- `docker/postgres/init.sql`

## Corrections To The Draft

- Use a versioned API prefix: `/api/v1`. The current unversioned `/api` routes can remain as temporary compatibility aliases.
- Public-facing `POI` maps to the `Zones` table in PostgreSQL. Keep `/pois` in the API because it is clearer for clients.
- `categories` are not a table in the SQL seed. They should be exposed as a fixed `ZoneType` catalog unless a real `Categories` table is added.
- `shops` and `shop-hours` must be part of the API because they are first-class tables and vendor use cases depend on them.
- `reviews` are product-planned, but not backed by the current SQL seed. They should stay marked as planned until a `Reviews` table exists.
- `analytics` is described in the references, but the current SQL seed does not create an analytics table. Either add the missing table or keep analytics endpoints behind a planned/disabled module.
- Fix query names: use `lng` for longitude, not `longtitude`.
- Vendor users can only manage POIs linked to shops they own through `UserShops`.

## API Structure

```text
/api/v1
  /auth
  /users
  /shops
  /categories
  /pois
  /tours
  /favorites
  /reviews        # planned, requires Reviews table
  /audio
  /qrcode
  /analytics      # planned unless Analytics table is added
  /admin
```

## Common Rules

### Actors

| Actor | Auth | Description |
| --- | --- | --- |
| Public | None | Can browse active POIs/tours, resolve QR codes, request public audio, and submit consented analytics. |
| Guest | `X-Guest-Id` header or `guestId` body field | Anonymous visitor identity for favorites/offline sync. |
| Vendor | JWT/cookie, `Users.Role = 1`, `IsActive = true` | Manages shops/POIs assigned through `UserShops`. |
| Admin | JWT/cookie, `Users.Role = 0`, `IsActive = true` | Full system management. |

### Standard Query Parameters

| Parameter | Meaning |
| --- | --- |
| `page`, `pageSize` | Pagination. Default `page=1`, `pageSize=20`. |
| `keyword` | Case-insensitive text search. |
| `lang` | Localization code, for example `vi`, `en`, `ja`, `ko`, `zh`. |
| `sort` | Sort field. Prefix with `-` for descending, for example `sort=-createdAt`. |
| `lat`, `lng`, `radius` | Nearby geo query. Radius is in meters. |

### Standard Responses

```json
{
  "data": {},
  "meta": {
    "page": 1,
    "pageSize": 20,
    "total": 0
  }
}
```

```json
{
  "error": {
    "code": "not_found",
    "message": "Resource not found",
    "details": {}
  }
}
```

### Status Codes

| Code | Use |
| --- | --- |
| `200` | Successful read/update. |
| `201` | Created. |
| `204` | Deleted or no response body. |
| `400` | Invalid request. |
| `401` | Missing/invalid authentication. |
| `403` | Authenticated but not allowed. |
| `404` | Resource not found. |
| `409` | Conflict, duplicate, stale update, or invalid state transition. |
| `422` | Valid JSON but invalid domain data. |
| `500` | Unexpected server error. |

## Data Mapping

| API Resource | SQL Table(s) |
| --- | --- |
| users | `Users` |
| shops | `Shops`, `UserShops`, `ShopHours` |
| categories | Derived from `Zones.ZoneType` |
| pois | `Zones`, `ZoneTranslations`, `Narrations`, `Shops` |
| tours | `Tours`, `TourZones`, `TourTranslations`, `Zones` |
| favorites | `GuestFavorites` |
| audio | `Narrations` |
| qrcode | `QrDeepLinks` |
| settings | `AppSettings` |
| reviews | Not in current seed; add `Reviews` table first |
| analytics | Not in current seed; add `Analytics` or event tables first |

## 1. Authentication

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/v1/auth/register` | Public | Register a vendor account. Default vendor accounts should be inactive/pending until admin activation. |
| `POST` | `/api/v1/auth/login` | Public | Login by username/email and password. Reject inactive users. |
| `POST` | `/api/v1/auth/logout` | Authenticated | Revoke refresh token or clear auth cookies. |
| `GET` | `/api/v1/auth/me` | Authenticated | Return the current authenticated user and role. |
| `POST` | `/api/v1/auth/refresh` | Authenticated by refresh token | Rotate/refresh access token. |
| `POST` | `/api/v1/auth/change-password` | Authenticated | Change password for current user. |

### Register Request

```json
{
  "username": "vendor01",
  "password": "StrongPassword123!",
  "fullName": "Vendor Owner",
  "email": "vendor@example.com",
  "shop": {
    "name": "Vinh Khanh Food Stall",
    "address": "District 4, Ho Chi Minh City",
    "phoneNumber": "0900000000"
  }
}
```

## 2. Users

### Current User

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/users/me` | Authenticated | Get current user profile. |
| `PUT` | `/api/v1/users/me` | Authenticated | Update own `fullName`, `email`, and basic profile fields. |

### Admin Users

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/users` | Admin | List users. Supports `role`, `isActive`, `keyword`, pagination. |
| `POST` | `/api/v1/users/admins` | Admin | Create another admin account. |
| `GET` | `/api/v1/users/{id}` | Admin | Get one user. |
| `PUT` | `/api/v1/users/{id}` | Admin | Update user profile/role. |
| `PATCH` | `/api/v1/users/{id}/activate` | Admin | Activate account. Used for vendor approval. |
| `PATCH` | `/api/v1/users/{id}/deactivate` | Admin | Suspend account. |
| `DELETE` | `/api/v1/users/{id}` | Admin | Delete user if not blocked by related data. Prefer deactivate for auditability. |

## 3. Shops

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/shops` | Public/Admin | List shops. Public returns active shops with public POIs. Admin can include inactive/unassigned data. |
| `GET` | `/api/v1/shops/{id}` | Public/Admin/Vendor owner | Get shop details. |
| `GET` | `/api/v1/shops/my` | Vendor | List shops assigned to the current vendor through `UserShops`. |
| `POST` | `/api/v1/shops` | Admin | Create shop. |
| `PUT` | `/api/v1/shops/{id}` | Admin/Vendor owner | Update shop basic info. Vendor can update only assigned shops. |
| `DELETE` | `/api/v1/shops/{id}` | Admin | Delete shop if no dependent data, or require explicit reassignment. |

## 4. Shop Hours

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/shops/{shopId}/hours` | Public | Get weekly opening hours. |
| `PUT` | `/api/v1/shops/{shopId}/hours` | Admin/Vendor owner | Replace weekly schedule. |
| `PATCH` | `/api/v1/shops/{shopId}/hours/{id}` | Admin/Vendor owner | Update one day/time range. |
| `DELETE` | `/api/v1/shops/{shopId}/hours/{id}` | Admin/Vendor owner | Remove one schedule row. |

### Replace Hours Request

```json
{
  "hours": [
    { "dayOfWeek": 1, "openTime": "08:00", "closeTime": "22:00" },
    { "dayOfWeek": 2, "openTime": "08:00", "closeTime": "22:00" }
  ]
}
```

## 5. Categories

`categories` should expose the `Zones.ZoneType` catalog. No create/update/delete endpoints should exist unless a `Categories` table is added.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/categories` | Public | List fixed POI category/zone type values. |
| `GET` | `/api/v1/categories/{id}` | Public | Get one category/type. |

Example response:

```json
{
  "data": [
    { "id": 0, "code": "bar", "name": "Bar" },
    { "id": 1, "code": "restaurant", "name": "Restaurant" },
    { "id": 2, "code": "landmark", "name": "Landmark" }
  ]
}
```

## 6. POIs

`POI` is the API name for rows in `Zones`.

### Public POIs

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/pois` | Public | List active, non-hidden POIs. Supports `keyword`, `categoryId`, `shopId`, `lang`, `lat`, `lng`, `radius`, `sort`. |
| `GET` | `/api/v1/pois/{id}` | Public | Get active POI details with shop, translations, and approved narration summary. |
| `GET` | `/api/v1/pois/nearby` | Public | Nearby query. Equivalent to `/pois?lat=&lng=&radius=` but clearer for clients. |
| `GET` | `/api/v1/pois/snapshot` | Public | Offline-first snapshot. Supports `lang`, `updatedAfter`, and ETag/`If-None-Match`. |

Recommended sort values:

| Value | Meaning |
| --- | --- |
| `distance` | Requires `lat` and `lng`. |
| `name` | Alphabetical. |
| `orderIndex` | Route/display order. |
| `createdAt` | Oldest first. |
| `-createdAt` | Newest first. |

### Vendor POIs

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/pois/my` | Vendor | List POIs linked to the vendor's shops. |
| `POST` | `/api/v1/pois` | Vendor/Admin | Create POI. Vendor can only use owned `shopId`; created POIs can default to inactive/pending if approval is required. |
| `PUT` | `/api/v1/pois/{id}` | Vendor owner/Admin | Replace editable POI fields. |
| `PATCH` | `/api/v1/pois/{id}` | Vendor owner/Admin | Partial update editable POI fields. |
| `DELETE` | `/api/v1/pois/{id}` | Vendor owner/Admin | Delete POI. Vendor delete can mean submit/delete request if approval workflow is enabled. |

### Admin POI Controls

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `PATCH` | `/api/v1/pois/{id}/activate` | Admin | Set `IsActive = true`. |
| `PATCH` | `/api/v1/pois/{id}/deactivate` | Admin | Set `IsActive = false`. |
| `PATCH` | `/api/v1/pois/{id}/hide` | Admin | Set `IsHidden = true`. |
| `PATCH` | `/api/v1/pois/{id}/unhide` | Admin | Set `IsHidden = false`. |
| `PATCH` | `/api/v1/pois/{id}/lock` | Admin | Set `IsLocked = true` and `LockReason`. |
| `PATCH` | `/api/v1/pois/{id}/unlock` | Admin | Clear lock state. |

### POI Request

```json
{
  "shopId": "uuid",
  "name": "Oc Vinh Khanh",
  "imageUrl": "https://cdn.example.com/pois/oc-vinh-khanh.jpg",
  "latitude": 10.7601,
  "longitude": 106.7069,
  "radius": 9,
  "orderIndex": 1,
  "zoneType": 1,
  "isMain": true,
  "activeTime": 0,
  "translations": [
    { "language": "vi", "description": "Mo ta tieng Viet" },
    { "language": "en", "description": "English description" }
  ]
}
```

## 7. Tours

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/tours` | Public | List public tours with localized title/summary. Supports `lang`, `keyword`. |
| `GET` | `/api/v1/tours/{id}` | Public | Tour detail with ordered POIs. |
| `GET` | `/api/v1/tours/{id}/pois` | Public | Ordered POIs for a tour. |
| `POST` | `/api/v1/tours` | Admin | Create tour, translations, and optional ordered POIs. |
| `PUT` | `/api/v1/tours/{id}` | Admin | Update tour details/translations. |
| `DELETE` | `/api/v1/tours/{id}` | Admin | Delete tour and `TourZones` links. |
| `PUT` | `/api/v1/tours/{id}/pois` | Admin | Replace ordered POI list. |
| `POST` | `/api/v1/tours/{id}/qrcode` | Admin | Create QR deep link for the tour. |

### Replace Tour POIs Request

```json
{
  "pois": [
    { "poiId": "uuid", "orderIndex": 1 },
    { "poiId": "uuid", "orderIndex": 2 }
  ]
}
```

## 8. Favorites

Favorites are anonymous guest data backed by `GuestFavorites`.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/favorites` | Guest | List favorites for `X-Guest-Id` or `guestId`. |
| `POST` | `/api/v1/favorites` | Guest | Add a POI favorite. Idempotent; do not create duplicates. |
| `DELETE` | `/api/v1/favorites/{poiId}` | Guest | Remove favorite for guest. |
| `POST` | `/api/v1/favorites/sync` | Guest | Flush offline favorite add/remove operations. |

### Sync Request

```json
{
  "guestId": "guest-uuid",
  "operations": [
    { "op": "add", "poiId": "uuid", "clientCreatedAt": "2026-06-24T00:00:00Z" },
    { "op": "remove", "poiId": "uuid", "clientCreatedAt": "2026-06-24T00:01:00Z" }
  ]
}
```

## 9. Reviews

This module is not backed by `docker/postgres/init.sql`. Add a table before implementing:

```sql
CREATE TABLE "Reviews" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "GuestId" text,
  "ZoneId" uuid NOT NULL REFERENCES "Zones" ("Id"),
  "Rating" int NOT NULL,
  "Comment" text,
  "Status" text DEFAULT 'pending',
  "CreatedAt" timestamptz DEFAULT (now()),
  "UpdatedAt" timestamptz
);
```

Planned endpoints:

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/pois/{poiId}/reviews` | Public | List approved reviews. |
| `POST` | `/api/v1/pois/{poiId}/reviews` | Guest | Create review. |
| `PUT` | `/api/v1/reviews/{id}` | Guest owner/Admin | Update review while pending or owned. |
| `DELETE` | `/api/v1/reviews/{id}` | Guest owner/Admin | Delete review. |
| `PATCH` | `/api/v1/reviews/{id}/approve` | Admin | Approve review. |
| `PATCH` | `/api/v1/reviews/{id}/reject` | Admin | Reject review. |

## 10. Audio

Audio is backed by `Narrations`.

### Public Audio

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/audio/languages` | Public | Supported language catalog. |
| `GET` | `/api/v1/pois/{poiId}/audio` | Public | Get approved narration/audio for a POI by `lang`. |
| `GET` | `/api/v1/audio/pack-manifest` | Public | Offline audio pack manifest by `lang` and optional `tourId`. |
| `POST` | `/api/v1/audio/tts` | Public, rate-limited | Generate temporary TTS audio if static narration is unavailable. |

### Vendor/Admin Narrations

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/pois/{poiId}/narrations` | Vendor owner/Admin | List narrations for a POI. |
| `POST` | `/api/v1/pois/{poiId}/narrations` | Vendor owner/Admin | Create narration draft. |
| `PUT` | `/api/v1/narrations/{id}` | Vendor owner/Admin | Update narration text/voice/language. |
| `PATCH` | `/api/v1/narrations/{id}/approve` | Admin | Set `ApprovalStatus = Approved` and queue/generate audio. |
| `PATCH` | `/api/v1/narrations/{id}/reject` | Admin | Set `ApprovalStatus = Rejected`. |
| `POST` | `/api/v1/narrations/{id}/regenerate-audio` | Admin | Regenerate audio file for current text. |

### Narration Request

```json
{
  "language": "en",
  "text": "Welcome to Vinh Khanh food street...",
  "voiceId": "en-US-JennyNeural"
}
```

## 11. QR Code

Backed by `QrDeepLinks`.

### Public QR

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/v1/qrcode/resolve` | Public | Resolve scanned token, validate expiry/max uses/active status, increment `CurrentUses`, and return target route. |

### Admin QR

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/qrcode` | Admin | List QR deep links. Supports `targetType`, `isActive`, pagination. |
| `GET` | `/api/v1/qrcode/{id}` | Admin | Get QR details. |
| `POST` | `/api/v1/qrcode` | Admin | Create QR deep link for `tour` or `zone`. |
| `PATCH` | `/api/v1/qrcode/{id}/deactivate` | Admin | Disable QR. |
| `PATCH` | `/api/v1/qrcode/{id}/activate` | Admin | Re-enable QR. |
| `POST` | `/api/v1/qrcode/{id}/regenerate` | Admin | Generate a new token hash for the same target. |
| `DELETE` | `/api/v1/qrcode/{id}` | Admin | Delete QR record. Prefer deactivate if historical scans matter. |

### Create QR Request

```json
{
  "targetType": "tour",
  "targetId": "uuid",
  "label": "Main walking tour poster",
  "expiresAt": "2026-12-31T23:59:59Z",
  "maxUses": 10000
}
```

### Resolve QR Response

```json
{
  "data": {
    "targetType": "tour",
    "targetId": "uuid",
    "route": "/tours/uuid"
  }
}
```

## 12. Analytics

The references describe analytics for heatmaps, dwell time, audio plays, favorites, QR scans, and dashboards. The current SQL seed does not create analytics storage. Add this minimal table before implementing:

```sql
CREATE TABLE "AnalyticsEvents" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "GuestId" text,
  "SessionId" text,
  "ZoneId" uuid REFERENCES "Zones" ("Id"),
  "EventType" text NOT NULL,
  "Latitude" decimal,
  "Longitude" decimal,
  "DwellTimeSeconds" int,
  "MetadataJson" jsonb,
  "CreatedAt" timestamptz DEFAULT (now())
);
```

Planned endpoints:

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/v1/analytics/collect` | Public, consented | Batch ingest anonymous events from mobile/PWA. |
| `GET` | `/api/v1/analytics/dashboard` | Admin | System KPI summary. |
| `GET` | `/api/v1/analytics/heatmap` | Admin | Heatmap points by date range/event type. |
| `GET` | `/api/v1/analytics/pois/top` | Admin | Top POIs by views, dwell time, audio plays, favorites. |
| `GET` | `/api/v1/analytics/activity` | Admin | Recent activity stream. |
| `GET` | `/api/v1/analytics/shops/my` | Vendor | KPI summary for current vendor's shops/POIs. |

### Collect Request

```json
{
  "guestId": "guest-uuid",
  "sessionId": "session-uuid",
  "events": [
    {
      "eventType": "enter_zone",
      "poiId": "uuid",
      "latitude": 10.7601,
      "longitude": 106.7069,
      "createdAt": "2026-06-24T00:00:00Z"
    },
    {
      "eventType": "play_narration",
      "poiId": "uuid",
      "metadata": { "language": "en", "source": "static_audio" },
      "createdAt": "2026-06-24T00:00:10Z"
    }
  ]
}
```

## 13. Admin

`/admin` should contain admin dashboard and system operations only. Resource CRUD should remain in its resource path (`/users`, `/pois`, `/tours`, `/qrcode`) with admin authorization.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/v1/admin/dashboard` | Admin | Dashboard summary from users, POIs, narrations, favorites, QR, and analytics if enabled. |
| `GET` | `/api/v1/admin/settings` | Admin | List `AppSettings`. |
| `PUT` | `/api/v1/admin/settings/{key}` | Admin | Upsert one setting. |
| `GET` | `/api/v1/admin/vendors/pending` | Admin | List inactive/pending vendor users. |
| `PATCH` | `/api/v1/admin/vendors/{id}/approve` | Admin | Activate vendor and optionally assign shops. |
| `PATCH` | `/api/v1/admin/vendors/{id}/reject` | Admin | Keep inactive and record rejection reason if rejection storage is added. |
| `GET` | `/api/v1/admin/audio/pending` | Admin | List narrations awaiting approval. |
| `GET` | `/api/v1/admin/health` | Admin | Database/application health check. |

## Recommended Implementation Order

1. Auth and users: login/register/me/refresh, role checks, active-user enforcement.
2. Shops and shop hours: needed for vendor ownership.
3. POIs: map `/pois` to `Zones`, including translations and vendor scoping.
4. Tours and tour POI ordering.
5. Favorites with offline sync.
6. Narrations/audio approval flow.
7. QR deep links.
8. Admin dashboard from existing tables.
9. Add missing tables for analytics and reviews, then enable those modules.

