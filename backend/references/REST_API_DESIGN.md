# REST API Design

This design is based on the reference documents in `references/` and the PostgreSQL seed schema in `docker/postgres/init.sql`.

## API Structure

```text
/api
  /auth
  /users
  /categories
  /shops
  /shop-hours
  /pois
  /tours
  /favorites
  /reviews
  /audio
  /qrcode
  /analytics
  /admin
```

## Data Model Mapping

| API concept | PostgreSQL source | Notes |
| --- | --- | --- |
| User | `Users` | `Role`: `0 = Admin`, `1 = Vendor`. `IsActive` controls login/access. |
| Shop | `Shops` | Vendor business profile. A vendor can be linked to one or more shops through `UserShops`. |
| POI hours | `PoiHours` | Weekly opening hours by `PoiId` and `DayOfWeek`. Missing days are closed. |
| POI | `Zones` | Public-facing point of interest. The API keeps the PRD term `POI`, while persistence uses `Zones`. |
| POI translation | `ZoneTranslations` | Multilingual POI description by language. |
| Tour | `Tours` | Tour metadata. |
| Tour stop/order | `TourZones` | Ordered POIs in a tour. |
| Tour translation | `TourTranslations` | Multilingual tour name and description. |
| Audio/narration | `Narrations` | Narration text, generated audio URL, language, voice, and approval status. |
| Favorite | `GuestFavorites` | Guest favorites do not require a registered account. |
| QR code/deep link | `QrDeepLinks` | Token hash, target entity, usage limits, expiration, active state. |
| Settings | `AppSettings` | Runtime configuration. |
| Category | `Zones.ZoneType` | The SQL seed has no `Categories` table. Treat categories as a lookup/enum unless a table is added later. |
| Review | `Reviews` | Guest-submitted POI ratings/comments. Public submissions start unapproved and require Admin moderation. |
| Analytics | Not in seed | Analytics are in the PRD/reference docs but not in the current SQL schema. Keep endpoints as ingestion/read contracts and back them with future tables or event storage. |

## Common Rules

- Base URL: `/api`.
- Format: JSON request and response bodies.
- IDs: UUID path parameters.
- Authentication: JWT access token plus refresh token. Use httpOnly cookies for web clients or `Authorization: Bearer <token>` for API clients.
- Roles:
  - `Public`: no login required.
  - `Auth`: any active authenticated user.
  - `Vendor`: `Users.Role = 1`, active, and linked to the target shop through `UserShops`.
  - `Admin`: `Users.Role = 0` and active.
- Vendor ownership: vendors may only manage shops and POIs linked to their own shops.
- Public POI/tour queries return active, non-hidden content only: `Zones.IsActive = true`, `IsHidden = false`, and `IsLocked = false` unless explicitly requested by Admin.
- Multilingual content uses `lang={code}`. Suggested default: `vi`.
- Pagination uses `page`, `pageSize`; search/list endpoints may also use `sort`.

## 1. Authentication

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/auth/register` | Public | Register a vendor account. Creates `Users.Role = 1`. Recommended default: `IsActive = false` until Admin approval. |
| `POST` | `/api/auth/login` | Public | Login with username/password. Reject inactive users. |
| `POST` | `/api/auth/logout` | Auth | Revoke/clear current refresh token or auth cookies. |
| `GET` | `/api/auth/me` | Auth | Return current authenticated user and role. |
| `POST` | `/api/auth/refresh` | Public/Auth cookie | Issue a new access token from a valid refresh token. |

## 2. Users

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/users/me` | Auth | Get current user's profile. |
| `PUT` | `/api/users/me` | Auth | Update current user's `FullName`, `Email`, or password. |
| `GET` | `/api/users` | Admin | List users with filters: `role`, `isActive`, `keyword`, `page`, `pageSize`. |
| `POST` | `/api/users` | Admin | Create a user, including Admin accounts. |
| `GET` | `/api/users/{id}` | Admin | Get a user by ID. |
| `PUT` | `/api/users/{id}` | Admin | Update user profile, role, and shop assignments. |
| `PATCH` | `/api/users/{id}/activate` | Admin | Set `Users.IsActive = true`. |
| `PATCH` | `/api/users/{id}/deactivate` | Admin | Set `Users.IsActive = false`. |
| `PUT` | `/api/users/{id}/shops` | Admin | Replace shop assignments in `UserShops`. |
| `DELETE` | `/api/users/{id}` | Admin | Delete a user if business rules allow it. Prefer deactivate when historical records exist. |

## 3. Categories

The seed SQL has no category table. Categories should initially be exposed as a stable lookup over `Zones.ZoneType`.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/categories` | Public | List POI category values, labels, and icons. |
| `GET` | `/api/categories/{id}` | Public | Get one category lookup item. |

## 4. Shops

`Shops` represent vendor businesses. `Zones`/POIs belong to shops through `Zones.ShopId`.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/shops` | Public/Admin | Public list of active shops. Admin may include inactive/hidden related POIs through filters. |
| `GET` | `/api/shops/{id}` | Public | Get shop detail with hours and public POIs. |
| `GET` | `/api/shops/my` | Vendor | List shops assigned to the current vendor through `UserShops`. |
| `POST` | `/api/shops` | Admin | Create a shop. |
| `PUT` | `/api/shops/{id}` | Admin/Vendor owner | Update shop name, address, phone number, and image. |
| `DELETE` | `/api/shops/{id}` | Admin | Delete a shop if it has no required dependent records. |

## 5. POI Hours

Opening hours belong to each POI so locations under the same business can operate independently.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/pois/{poiId}/hours` | Public | Get the POI weekly schedule. |
| `PUT` | `/api/pois/{poiId}/hours` | Admin/POI creator | Replace the weekly schedule. |
| `POST` | `/api/pois/{poiId}/hours` | Admin/POI creator | Add one day. |
| `PUT` | `/api/poi-hours/{id}` | Admin/POI creator | Update one day. |
| `DELETE` | `/api/poi-hours/{id}` | Admin/POI creator | Remove one day. |

## 6. POIs

`/api/pois` is the public API name for the SQL `Zones` table.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/pois` | Public | List active POIs. Query filters: `keyword`, `categoryId`, `shopId`, `lang`, `page`, `pageSize`. |
| `GET` | `/api/pois/{id}` | Public | Get POI detail, translation, POI hours, canonical QR, and approved narration. |
| `GET` | `/api/pois?keyword={keyword}` | Public | Search by POI name, shop name, address, and translated description. |
| `GET` | `/api/pois?lat={latitude}&lng={longitude}&radius={radius}` | Public | Find POIs near a coordinate. Radius is meters. |
| `GET` | `/api/pois?lat={latitude}&lng={longitude}&sort=distance` | Public | Sort results by distance. `lat` and `lng` are required for distance sorting. |
| `GET` | `/api/pois/my` | Vendor | List POIs under shops owned by the current vendor. |
| `POST` | `/api/pois` | Vendor/Admin | Create a POI with optional weekly hours. Creates its canonical QR in the same transaction. Vendor POIs and QR codes start inactive. |
| `PUT` | `/api/pois/{id}` | Vendor owner/Admin | Update POI core fields: name, image, coordinates, radius, order, zone type, visibility flags. |
| `DELETE` | `/api/pois/{id}` | Vendor owner/Admin | Delete a POI if allowed. Prefer hiding/deactivation when analytics or favorites exist. |
| `GET` | `/api/pois/{id}/image` | Public | Stream the POI cover image stored in Postgres. |
| `PUT` | `/api/pois/{id}/image` | Vendor creator/Admin | Upload a JPEG, PNG, or WebP cover image up to 5 MB. |
| `DELETE` | `/api/pois/{id}/image` | Vendor creator/Admin | Remove the POI cover image. |
| `PATCH` | `/api/pois/{id}/activate` | Admin | Set `Zones.IsActive = true`. |
| `PATCH` | `/api/pois/{id}/deactivate` | Admin | Set `Zones.IsActive = false`. |
| `PATCH` | `/api/pois/{id}/lock` | Admin | Set `IsLocked = true` and optional `LockReason`. |
| `PATCH` | `/api/pois/{id}/unlock` | Admin | Set `IsLocked = false` and clear/update `LockReason`. |
| `PATCH` | `/api/pois/{id}/hide` | Admin | Set `IsHidden = true`. |
| `PATCH` | `/api/pois/{id}/show` | Admin | Set `IsHidden = false`. |

### POI Translations

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/pois/{id}/translations` | Public/Admin | List translations for a POI. Public may receive only published/available languages. |
| `GET` | `/api/pois/{id}/translations/{lang}` | Public | Get one POI translation. |
| `PUT` | `/api/pois/{id}/translations/{lang}` | Vendor owner/Admin | Upsert `ZoneTranslations.Description`. |
| `DELETE` | `/api/pois/{id}/translations/{lang}` | Admin | Delete a POI translation. |

## 7. Tours

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/tours` | Public | List tours with `lang`, `page`, `pageSize`. |
| `GET` | `/api/tours/{id}` | Public | Get tour detail with ordered POIs. |
| `POST` | `/api/tours` | Admin | Create a tour. |
| `PUT` | `/api/tours/{id}` | Admin | Update tour metadata: name, image, duration. |
| `DELETE` | `/api/tours/{id}` | Admin | Delete a tour and `TourZones` links. |
| `GET` | `/api/tours/{id}/pois` | Public | List ordered POIs in a tour. |
| `PUT` | `/api/tours/{id}/pois` | Admin | Replace ordered POI list in `TourZones`. |
| `POST` | `/api/tours/{id}/pois/{poiId}` | Admin | Add one POI to a tour with `orderIndex`. |
| `DELETE` | `/api/tours/{id}/pois/{poiId}` | Admin | Remove one POI from a tour. |
| `GET` | `/api/tours/{id}/translations` | Public/Admin | List tour translations. |
| `PUT` | `/api/tours/{id}/translations/{lang}` | Admin | Upsert translated tour name and description. |
| `DELETE` | `/api/tours/{id}/translations/{lang}` | Admin | Delete a tour translation. |

## 8. Favorites

Favorites are guest-based because the seed has `GuestFavorites` with `GuestId`, not `UserId`.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/favorites?guestId={guestId}` | Public | List favorite POIs for a guest device/session. |
| `POST` | `/api/favorites` | Public | Add favorite: `{ "guestId": "...", "poiId": "..." }`. |
| `DELETE` | `/api/favorites/{id}` | Public | Remove favorite by favorite ID. |
| `DELETE` | `/api/favorites?guestId={guestId}&poiId={poiId}` | Public | Remove favorite by guest and POI. |

## 9. Reviews

Reviews use the `Reviews` table added to the seed schema.

Table shape:

```sql
Reviews(Id, GuestId, ZoneId, Rating, Comment, IsApproved, CreatedAt, UpdatedAt)
```

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/pois/{poiId}/reviews` | Public | List approved reviews for a POI. |
| `POST` | `/api/pois/{poiId}/reviews` | Public | Submit a review for moderation. |
| `PUT` | `/api/reviews/{id}` | Admin | Update/moderate a review. |
| `PATCH` | `/api/reviews/{id}/approve` | Admin | Approve a review. |
| `PATCH` | `/api/reviews/{id}/reject` | Admin | Reject/hide a review. |
| `DELETE` | `/api/reviews/{id}` | Admin | Delete a review. |

## 10. Audio

Audio endpoints map to `Narrations`.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/audio/languages` | Public | Return supported language codes and labels. |
| `GET` | `/api/pois/{poiId}/audio` | Public | List approved narration/audio for a POI, optionally `lang`. |
| `GET` | `/api/audio/{id}` | Public | Get narration metadata and file URL if approved. |
| `POST` | `/api/pois/{poiId}/audio` | Vendor owner/Admin | Create or submit narration text for a POI/language. Suggested default: `ApprovalStatus = pending`. |
| `PUT` | `/api/audio/{id}` | Vendor owner/Admin | Update narration text, voice, or file URL. |
| `DELETE` | `/api/audio/{id}` | Admin | Delete narration. |
| `POST` | `/api/audio/{id}/generate` | Admin | Generate audio file from narration text and voice. |
| `PATCH` | `/api/audio/{id}/approve` | Admin | Set `ApprovalStatus = approved`. |
| `PATCH` | `/api/audio/{id}/reject` | Admin | Set `ApprovalStatus = rejected`. |
| `GET` | `/api/audio/pack-manifest?lang={lang}` | Public | Return approved audio files for offline download/cache. |

Optional runtime TTS from the reference docs:

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/audio/tts` | Public, rate-limited | Generate temporary speech audio from text. |

## 11. QR Code

QR codes map to `QrDeepLinks`. `TokenHash` is used for lookup; `Token` is retained so authorized management and public POI detail responses can render the canonical QR again.

Each POI has one canonical QR. Its active state follows whether the POI is active, visible, and unlocked. The frontend renders `scanPath` against its current origin so LAN and tunnel deployments remain valid.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/qrcode` | Admin | Create a QR deep link for `targetType` and `targetId`. |
| `GET` | `/api/qrcode` | Admin | List QR deep links with filters: `targetType`, `isActive`, `page`, `pageSize`. |
| `GET` | `/api/qrcode/{id}` | Admin | Get QR deep link metadata. |
| `POST` | `/api/qrcode/scan` | Public | Resolve a QR token, validate active/expiration/usage limits, increment `CurrentUses`, and return target route. |
| `PATCH` | `/api/qrcode/{id}/activate` | Admin | Set `IsActive = true`. |
| `PATCH` | `/api/qrcode/{id}/deactivate` | Admin | Set `IsActive = false`. |
| `POST` | `/api/qrcode/{id}/regenerate` | Admin | Replace token hash and reset usage as needed. |
| `DELETE` | `/api/qrcode/{id}` | Admin | Delete a QR deep link. |

## 12. Analytics

The reference docs require dashboards, traffic monitoring, heatmaps, POI trends, favorites, audio plays, and QR scans. The current SQL seed does not define analytics tables, so these endpoints define the contract for a future analytics store.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `POST` | `/api/analytics/events` | Public, consent-gated | Ingest batched client events such as `poi_view`, `audio_play`, `favorite_add`, `qr_scan`, `search`, `location_ping`. |
| `GET` | `/api/analytics/overview` | Admin | Dashboard totals: POIs, shops, users, active visitors, audio plays, favorites, QR scans. |
| `GET` | `/api/analytics/traffic` | Admin | Time-series traffic by hour/day. |
| `GET` | `/api/analytics/pois` | Admin | POI popularity, views, audio plays, favorites, search hits. |
| `GET` | `/api/analytics/shops/{shopId}` | Admin/Vendor owner | Shop-level analytics. |
| `GET` | `/api/analytics/heatmap` | Admin | Heatmap points for map visualization. |
| `GET` | `/api/analytics/qr` | Admin | QR scan statistics by code and target. |
| `GET` | `/api/analytics/export` | Admin | Export analytics data as CSV/Excel. |

## 13. Admin

`/api/admin` groups operational endpoints that do not naturally belong to one resource.

| Method | Endpoint | Access | Description |
| --- | --- | --- | --- |
| `GET` | `/api/admin/dashboard` | Admin | Summary cards and charts from users, shops, POIs, narrations, favorites, QR, and analytics. |
| `GET` | `/api/admin/pending/vendors` | Admin | List inactive/pending vendor registrations. |
| `PATCH` | `/api/admin/vendors/{id}/approve` | Admin | Activate a vendor account. |
| `PATCH` | `/api/admin/vendors/{id}/reject` | Admin | Reject/deactivate a vendor account, with optional reason. |
| `GET` | `/api/admin/pending/pois` | Admin | List vendor-created POIs waiting for approval. |
| `PATCH` | `/api/admin/pois/{id}/approve` | Admin | Approve and activate a POI. |
| `PATCH` | `/api/admin/pois/{id}/reject` | Admin | Reject, hide, or lock a POI with reason. |
| `GET` | `/api/admin/pending/audio` | Admin | List narrations waiting for approval. |
| `GET` | `/api/admin/settings` | Admin | List `AppSettings`. |
| `PUT` | `/api/admin/settings/{key}` | Admin | Upsert one app setting. |
| `GET` | `/api/admin/audit-logs` | Admin | Planned endpoint for administrative activity logs. Requires an audit log table/store. |

## Recommended Implementation Order

1. Auth and users.
2. Shops and shop hours.
3. POIs with translations.
4. Tours and ordered tour POIs.
5. Favorites.
6. Audio/narration approval.
7. QR deep links.
8. Admin approval dashboards.
9. Analytics.
10. Reviews.
