CREATE TABLE "Shops" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "Name" text NOT NULL,
  "Address" text,
  "PhoneNumber" text,
  "ImageUrl" text,
  "CreatedAt" timestamptz DEFAULT (now())
);

CREATE TABLE "UserShops" (
  "UserId" uuid,
  "ShopId" uuid,
  PRIMARY KEY ("UserId", "ShopId")
);

CREATE TABLE "Users" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "Username" text UNIQUE NOT NULL,
  "PasswordHash" text NOT NULL,
  "FullName" text,
  "Email" text UNIQUE,
  "Role" int,
  "IsActive" boolean DEFAULT true,
  "CreatedAt" timestamptz DEFAULT (now())
);

CREATE TABLE "Zones" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "ShopId" uuid,
  "Name" text NOT NULL,
  "ImageUrl" text,
  "ImageContent" bytea,
  "ImageContentType" text,
  "ImageFileName" text,
  "ImageFileSizeBytes" bigint,
  "ImageUpdatedAt" timestamptz,
  "Latitude" decimal NOT NULL,
  "Longitude" decimal NOT NULL,
  "Radius" int,
  "OrderIndex" int,
  "ZoneType" int,
  "IsActive" boolean DEFAULT true,
  "IsMain" boolean DEFAULT false,
  "IsLocked" boolean DEFAULT false,
  "IsHidden" boolean DEFAULT false,
  "LockReason" text,
  "ActiveTime" int,
  "CreatedByUserId" uuid,
  "CreatedAt" timestamptz DEFAULT (now()),
  "UpdatedAt" timestamptz
);

CREATE TABLE "PoiHours" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "PoiId" uuid NOT NULL,
  "DayOfWeek" int NOT NULL,
  "OpenTime" time NOT NULL,
  "CloseTime" time NOT NULL,
  "CreatedAt" timestamptz DEFAULT (now()),
  UNIQUE ("PoiId", "DayOfWeek"),
  CHECK ("DayOfWeek" BETWEEN 0 AND 6),
  CHECK ("CloseTime" > "OpenTime")
);

CREATE TABLE "Tours" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "Name" text NOT NULL,
  "ImageUrl" text,
  "Duration" int,
  "CreatedAt" timestamptz DEFAULT (now()),
  "UpdatedAt" timestamptz
);

CREATE TABLE "TourZones" (
  "TourId" uuid,
  "ZoneId" uuid,
  "OrderIndex" int,
  PRIMARY KEY ("TourId", "ZoneId")
);

CREATE TABLE "ZoneTranslations" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "ZoneId" uuid,
  "Language" text,
  "Description" text,
  "SourceTextHash" text,
  "CreatedAt" timestamptz DEFAULT (now()),
  "UpdatedAt" timestamptz
);

CREATE TABLE "TourTranslations" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "TourId" uuid,
  "Language" text,
  "Name" text,
  "Description" text,
  "CreatedAt" timestamptz DEFAULT (now()),
  "UpdatedAt" timestamptz
);

CREATE TABLE "Narrations" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "ZoneId" uuid,
  "Language" text,
  "Text" text,
  "TextHash" text,
  "VoiceId" text,
  "FileUrl" text,
  "AudioContent" bytea,
  "ContentType" text,
  "FileName" text,
  "FileSizeBytes" bigint,
  "GeneratedAt" timestamptz,
  "GenerationError" text,
  "IsManualOverride" boolean DEFAULT false,
  "AudioStatus" text,
  "ApprovalStatus" text,
  "UpdatedBy" uuid,
  "UpdatedAt" timestamptz
);

CREATE TABLE "GuestFavorites" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "GuestId" text,
  "ZoneId" uuid,
  "CreatedAt" timestamptz DEFAULT (now())
);

CREATE TABLE "Reviews" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "GuestId" text,
  "ZoneId" uuid,
  "Rating" int,
  "Comment" text,
  "IsApproved" boolean DEFAULT false,
  "CreatedAt" timestamptz DEFAULT (now()),
  "UpdatedAt" timestamptz
);

CREATE TABLE "QrDeepLinks" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "TokenHash" text UNIQUE NOT NULL,
  "Token" text,
  "TargetType" text,
  "TargetId" uuid,
  "Label" text,
  "IsActive" boolean DEFAULT true,
  "ExpiresAt" timestamptz,
  "MaxUses" int,
  "CurrentUses" int DEFAULT 0,
  "CreatedAt" timestamptz DEFAULT (now()),
  "UpdatedAt" timestamptz,
  UNIQUE ("TargetType", "TargetId")
);

CREATE TABLE "QrScanEvents" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "QrCodeId" uuid NOT NULL,
  "TargetType" text,
  "TargetId" uuid,
  "GuestId" text,
  "SessionId" text,
  "UserAgent" text,
  "Language" text,
  "Referrer" text,
  "IpHash" text,
  "CreatedAt" timestamptz DEFAULT (now())
);

CREATE TABLE "QrLocationSessions" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "QrScanEventId" uuid NOT NULL UNIQUE,
  "TrackingTokenHash" text NOT NULL UNIQUE,
  "GuestId" text,
  "SessionId" text,
  "Status" text NOT NULL DEFAULT 'pending',
  "StartedAt" timestamptz NOT NULL DEFAULT (now()),
  "ExpiresAt" timestamptz NOT NULL,
  "LastReportedAt" timestamptz,
  "EndedAt" timestamptz
);

CREATE TABLE "QrLocationSamples" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "LocationSessionId" uuid NOT NULL,
  "Latitude" decimal(9,6) NOT NULL,
  "Longitude" decimal(9,6) NOT NULL,
  "AccuracyMeters" double precision NOT NULL,
  "ClientRecordedAt" timestamptz NOT NULL,
  "CreatedAt" timestamptz NOT NULL DEFAULT (now())
);

CREATE TABLE "PoiVisitEvents" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "LocationSessionId" uuid NOT NULL,
  "PoiId" uuid NOT NULL,
  "LocationSampleId" uuid NOT NULL,
  "EnteredAt" timestamptz NOT NULL DEFAULT (now()),
  UNIQUE ("LocationSessionId", "PoiId")
);

CREATE TABLE "AnalyticsEvents" (
  "Id" uuid PRIMARY KEY DEFAULT (uuidv7()),
  "Type" text NOT NULL,
  "AnonymousId" text,
  "SessionId" text,
  "PoiId" uuid,
  "ShopId" uuid,
  "TourId" uuid,
  "MetadataJson" text,
  "OccurredAt" timestamptz NOT NULL,
  "CreatedAt" timestamptz NOT NULL DEFAULT (now())
);

CREATE TABLE "AppSettings" (
  "Key" text PRIMARY KEY,
  "Value" text,
  "UpdatedAt" timestamptz
);

COMMENT ON COLUMN "Users"."Role" IS '0: Admin, 1: Vendor';

ALTER TABLE "UserShops" ADD FOREIGN KEY ("UserId") REFERENCES "Users" ("Id");

ALTER TABLE "UserShops" ADD FOREIGN KEY ("ShopId") REFERENCES "Shops" ("Id");

ALTER TABLE "Zones" ADD FOREIGN KEY ("ShopId") REFERENCES "Shops" ("Id");
ALTER TABLE "Zones" ADD FOREIGN KEY ("CreatedByUserId") REFERENCES "Users" ("Id");

ALTER TABLE "PoiHours" ADD FOREIGN KEY ("PoiId") REFERENCES "Zones" ("Id") ON DELETE CASCADE;

ALTER TABLE "TourZones" ADD FOREIGN KEY ("TourId") REFERENCES "Tours" ("Id");

ALTER TABLE "TourZones" ADD FOREIGN KEY ("ZoneId") REFERENCES "Zones" ("Id");

ALTER TABLE "ZoneTranslations" ADD FOREIGN KEY ("ZoneId") REFERENCES "Zones" ("Id");

ALTER TABLE "TourTranslations" ADD FOREIGN KEY ("TourId") REFERENCES "Tours" ("Id");

ALTER TABLE "Narrations" ADD FOREIGN KEY ("ZoneId") REFERENCES "Zones" ("Id");

ALTER TABLE "Narrations" ADD FOREIGN KEY ("UpdatedBy") REFERENCES "Users" ("Id");

ALTER TABLE "GuestFavorites" ADD FOREIGN KEY ("ZoneId") REFERENCES "Zones" ("Id");

ALTER TABLE "Reviews" ADD FOREIGN KEY ("ZoneId") REFERENCES "Zones" ("Id");

ALTER TABLE "QrScanEvents" ADD FOREIGN KEY ("QrCodeId") REFERENCES "QrDeepLinks" ("Id");

ALTER TABLE "QrLocationSessions" ADD FOREIGN KEY ("QrScanEventId") REFERENCES "QrScanEvents" ("Id");

ALTER TABLE "QrLocationSamples" ADD FOREIGN KEY ("LocationSessionId") REFERENCES "QrLocationSessions" ("Id");

ALTER TABLE "PoiVisitEvents" ADD FOREIGN KEY ("LocationSessionId") REFERENCES "QrLocationSessions" ("Id");

ALTER TABLE "PoiVisitEvents" ADD FOREIGN KEY ("PoiId") REFERENCES "Zones" ("Id");

ALTER TABLE "PoiVisitEvents" ADD FOREIGN KEY ("LocationSampleId") REFERENCES "QrLocationSamples" ("Id");

CREATE INDEX "IX_QrLocationSamples_Session_CreatedAt" ON "QrLocationSamples" ("LocationSessionId", "CreatedAt");
CREATE UNIQUE INDEX "IX_ZoneTranslations_Zone_Language" ON "ZoneTranslations" ("ZoneId", "Language");
CREATE UNIQUE INDEX "IX_Narrations_Zone_Language" ON "Narrations" ("ZoneId", "Language");
CREATE INDEX "IX_AnalyticsEvents_Type_OccurredAt" ON "AnalyticsEvents" ("Type", "OccurredAt");
CREATE INDEX "IX_AnalyticsEvents_Poi_OccurredAt" ON "AnalyticsEvents" ("PoiId", "OccurredAt");

INSERT INTO "Users" ("Id", "Username", "PasswordHash", "FullName", "Email", "Role", "IsActive", "CreatedAt") VALUES
('00000000-0000-0000-0000-000000000001', 'admin', '$2a$11$ZGKSr7zftUGNGbelgu/veOImnzofIUKTwiuGDTF0gEU7HhFr1KJ1G', 'Quản trị hệ thống', 'admin@amthucquan4.vn', 0, true, now() - interval '30 days'),
('00000000-0000-0000-0000-000000000002', 'vendor_vinhkhanh', '$2a$11$Dh9ZnOrFyJXsvr9kJFaDMe8OOmvPZ2WTMvUNu1iMeGZ7t.AShNaCm', 'Chủ quán Vĩnh Khánh', 'vinhkhanh@amthucquan4.vn', 1, true, now() - interval '25 days'),
('00000000-0000-0000-0000-000000000003', 'vendor_pending', '$2a$11$Dh9ZnOrFyJXsvr9kJFaDMe8OOmvPZ2WTMvUNu1iMeGZ7t.AShNaCm', 'Đối tác đang chờ duyệt', 'doitac@amthucquan4.vn', 1, false, now() - interval '2 days');

INSERT INTO "Shops" ("Id", "Name", "Address", "PhoneNumber", "ImageUrl", "CreatedAt") VALUES
('10000000-0000-0000-0000-000000000001', 'Phố ốc Vĩnh Khánh', 'Đường Vĩnh Khánh, Phường 8, Quận 4, TP. Hồ Chí Minh', '0909000001', 'https://images.unsplash.com/photo-1559847844-5315695dadae', now() - interval '24 days'),
('10000000-0000-0000-0000-000000000002', 'Chợ Xóm Chiếu', 'Lê Quốc Hưng, Phường 12, Quận 4, TP. Hồ Chí Minh', '0909000002', 'https://images.unsplash.com/photo-1504674900247-0877df9cc836', now() - interval '24 days'),
('10000000-0000-0000-0000-000000000003', 'Bến Nhà Rồng', 'Số 1 Nguyễn Tất Thành, Phường 12, Quận 4, TP. Hồ Chí Minh', '0909000003', 'https://images.unsplash.com/photo-1528127269322-539801943592', now() - interval '24 days');

INSERT INTO "UserShops" ("UserId", "ShopId") VALUES
('00000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000001'),
('00000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000002');

INSERT INTO "Zones" ("Id", "ShopId", "Name", "ImageUrl", "Latitude", "Longitude", "Radius", "OrderIndex", "ZoneType", "IsActive", "IsMain", "IsLocked", "IsHidden", "LockReason", "ActiveTime", "CreatedByUserId", "CreatedAt", "UpdatedAt") VALUES
('20000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', 'Cổng phố ốc Vĩnh Khánh', 'https://images.unsplash.com/photo-1553621042-f6e147245754', 10.759080, 106.704620, 80, 1, 1, true, true, false, false, null, 45, '00000000-0000-0000-0000-000000000002', now() - interval '18 days', now() - interval '5 days'),
('20000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000001', 'Hẻm hải sản Vĩnh Khánh', 'https://images.unsplash.com/photo-1565680018434-b513d5e5fd47', 10.758540, 106.704980, 70, 2, 1, true, false, false, false, null, 35, '00000000-0000-0000-0000-000000000002', now() - interval '18 days', now() - interval '5 days'),
('20000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000002', 'Chợ Xóm Chiếu', 'https://images.unsplash.com/photo-1533900298318-6b8da08a523e', 10.761640, 106.707620, 100, 3, 8, true, true, false, false, null, 50, '00000000-0000-0000-0000-000000000002', now() - interval '18 days', now() - interval '5 days'),
('20000000-0000-0000-0000-000000000004', '10000000-0000-0000-0000-000000000002', 'Khu ăn vặt Xóm Chiếu', 'https://images.unsplash.com/photo-1504674900247-0877df9cc836', 10.760980, 106.707220, 75, 4, 0, true, false, false, false, null, 30, '00000000-0000-0000-0000-000000000002', now() - interval '18 days', now() - interval '5 days'),
('20000000-0000-0000-0000-000000000005', '10000000-0000-0000-0000-000000000003', 'Bến Nhà Rồng', 'https://images.unsplash.com/photo-1528127269322-539801943592', 10.768640, 106.706760, 120, 5, 9, true, true, false, false, null, 40, '00000000-0000-0000-0000-000000000001', now() - interval '18 days', now() - interval '5 days'),
('20000000-0000-0000-0000-000000000006', '10000000-0000-0000-0000-000000000001', 'Điểm thử món mới chờ duyệt', 'https://images.unsplash.com/photo-1555939594-58d7cb561ad1', 10.758210, 106.705340, 60, 6, 0, false, false, false, false, null, 25, '00000000-0000-0000-0000-000000000002', now() - interval '1 day', now() - interval '1 day');

INSERT INTO "PoiHours" ("PoiId", "DayOfWeek", "OpenTime", "CloseTime", "CreatedAt")
SELECT poi_id, day_of_week,
  CASE WHEN day_of_week = 6 THEN '15:00'::time ELSE '16:00'::time END,
  CASE WHEN day_of_week = 6 THEN '23:59'::time ELSE '23:30'::time END,
  now() - interval '20 days'
FROM (VALUES
  ('20000000-0000-0000-0000-000000000001'::uuid),
  ('20000000-0000-0000-0000-000000000002'::uuid)
) AS pois(poi_id)
CROSS JOIN generate_series(1, 6) AS days(day_of_week);

INSERT INTO "PoiHours" ("PoiId", "DayOfWeek", "OpenTime", "CloseTime", "CreatedAt")
SELECT '20000000-0000-0000-0000-000000000003'::uuid, day_of_week, '06:00'::time, '18:00'::time, now() - interval '20 days'
FROM generate_series(0, 6) AS days(day_of_week)
UNION ALL
SELECT '20000000-0000-0000-0000-000000000004'::uuid, day_of_week, '14:00'::time, '22:00'::time, now() - interval '20 days'
FROM generate_series(0, 6) AS days(day_of_week)
UNION ALL
SELECT '20000000-0000-0000-0000-000000000005'::uuid, day_of_week, '07:30'::time, '18:00'::time, now() - interval '20 days'
FROM generate_series(0, 6) AS days(day_of_week)
UNION ALL
SELECT '20000000-0000-0000-0000-000000000006'::uuid, day_of_week, '16:00'::time, '22:00'::time, now() - interval '1 day'
FROM generate_series(0, 6) AS days(day_of_week);

INSERT INTO "ZoneTranslations" ("Id", "ZoneId", "Language", "Description", "CreatedAt", "UpdatedAt") VALUES
('21000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000001', 'vi', 'Điểm bắt đầu lý tưởng cho tour ẩm thực đêm Quận 4, nổi bật với các quán ốc, sò, nghêu và không khí đường phố sôi động.', now() - interval '17 days', now() - interval '4 days'),
('21000000-0000-0000-0000-000000000002', '20000000-0000-0000-0000-000000000002', 'vi', 'Một đoạn hẻm nhỏ gần Vĩnh Khánh với nhiều món hải sản nướng, nước chấm đậm vị và bàn ghế vỉa hè đặc trưng Sài Gòn.', now() - interval '17 days', now() - interval '4 days'),
('21000000-0000-0000-0000-000000000003', '20000000-0000-0000-0000-000000000003', 'vi', 'Chợ Xóm Chiếu là điểm ghé quen thuộc của người dân Quận 4, phù hợp để khám phá món ăn sáng, đồ khô, trái cây và quà vặt.', now() - interval '17 days', now() - interval '4 days'),
('21000000-0000-0000-0000-000000000004', '20000000-0000-0000-0000-000000000004', 'vi', 'Khu ăn vặt quanh Xóm Chiếu có bánh tráng nướng, há cảo, súp cua và nhiều món nhanh cho nhóm bạn trẻ.', now() - interval '17 days', now() - interval '4 days'),
('21000000-0000-0000-0000-000000000005', '20000000-0000-0000-0000-000000000005', 'vi', 'Bến Nhà Rồng là điểm dừng văn hóa bên sông Sài Gòn, thích hợp kết hợp kể chuyện lịch sử trước hoặc sau hành trình ẩm thực.', now() - interval '17 days', now() - interval '4 days'),
('21000000-0000-0000-0000-000000000006', '20000000-0000-0000-0000-000000000001', 'en', 'A lively starting point for a District 4 night food walk, known for seafood, snails, and street-side dining.', now() - interval '17 days', now() - interval '4 days');

INSERT INTO "ZoneTranslations" ("Id", "ZoneId", "Language", "Description", "CreatedAt", "UpdatedAt") VALUES
('21000000-0000-0000-0000-000000000007', '20000000-0000-0000-0000-000000000006', 'vi', 'Điểm mới đang chờ kích hoạt, dùng để kiểm tra quy trình tạo bản dịch và thuyết minh tự động.', now() - interval '1 day', now() - interval '1 day');

INSERT INTO "Tours" ("Id", "Name", "ImageUrl", "Duration", "CreatedAt", "UpdatedAt") VALUES
('30000000-0000-0000-0000-000000000001', 'Tour ăn vặt Quận 4 buổi tối', 'https://images.unsplash.com/photo-1514933651103-005eec06c04b', 120, now() - interval '16 days', now() - interval '4 days'),
('30000000-0000-0000-0000-000000000002', 'Một vòng văn hóa và chợ Quận 4', 'https://images.unsplash.com/photo-1528127269322-539801943592', 90, now() - interval '16 days', now() - interval '4 days');

INSERT INTO "TourZones" ("TourId", "ZoneId", "OrderIndex") VALUES
('30000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000005', 1),
('30000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000001', 2),
('30000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000002', 3),
('30000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000004', 4),
('30000000-0000-0000-0000-000000000002', '20000000-0000-0000-0000-000000000005', 1),
('30000000-0000-0000-0000-000000000002', '20000000-0000-0000-0000-000000000003', 2);

INSERT INTO "TourTranslations" ("Id", "TourId", "Language", "Name", "Description", "CreatedAt", "UpdatedAt") VALUES
('31000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000001', 'vi', 'Tour ăn vặt Quận 4 buổi tối', 'Lộ trình đi bộ khoảng 2 giờ, bắt đầu từ Bến Nhà Rồng rồi ghé phố ốc Vĩnh Khánh và khu ăn vặt Xóm Chiếu.', now() - interval '15 days', now() - interval '4 days'),
('31000000-0000-0000-0000-000000000002', '30000000-0000-0000-0000-000000000002', 'vi', 'Một vòng văn hóa và chợ Quận 4', 'Hành trình nhẹ nhàng kết hợp Bến Nhà Rồng, chợ Xóm Chiếu và câu chuyện đời sống địa phương.', now() - interval '15 days', now() - interval '4 days');

INSERT INTO "Narrations" ("Id", "ZoneId", "Language", "Text", "VoiceId", "FileUrl", "AudioContent", "ContentType", "FileName", "FileSizeBytes", "GeneratedAt", "GenerationError", "IsManualOverride", "AudioStatus", "ApprovalStatus", "UpdatedBy", "UpdatedAt") VALUES
('40000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000001', 'vi', 'Bạn đang đứng ở phố ốc Vĩnh Khánh, một trong những khu ăn đêm nổi tiếng của Quận 4. Hãy thử gọi một phần ốc len xào dừa hoặc sò điệp nướng mỡ hành.', 'M1', 'https://cdn.example.com/audio/vinh-khanh.mp3', null, null, null, null, now() - interval '3 days', null, false, 'ready', 'approved', '00000000-0000-0000-0000-000000000001', now() - interval '3 days'),
('40000000-0000-0000-0000-000000000002', '20000000-0000-0000-0000-000000000003', 'vi', 'Chợ Xóm Chiếu phản ánh nhịp sống thường ngày của Quận 4, từ bữa sáng bình dân đến những món quà vặt quen thuộc.', 'M1', 'https://cdn.example.com/audio/xom-chieu.mp3', null, null, null, null, now() - interval '3 days', null, false, 'ready', 'approved', '00000000-0000-0000-0000-000000000001', now() - interval '3 days'),
('40000000-0000-0000-0000-000000000003', '20000000-0000-0000-0000-000000000006', 'vi', 'Bản thuyết minh này đang chờ quản trị viên duyệt trước khi phát hành cho khách tham quan.', 'M1', null, null, null, null, null, null, null, true, 'pending', 'pending', '00000000-0000-0000-0000-000000000002', now() - interval '1 day');

INSERT INTO "GuestFavorites" ("Id", "GuestId", "ZoneId", "CreatedAt") VALUES
('50000000-0000-0000-0000-000000000001', 'guest-visitor-001', '20000000-0000-0000-0000-000000000001', now() - interval '2 days'),
('50000000-0000-0000-0000-000000000002', 'guest-visitor-001', '20000000-0000-0000-0000-000000000003', now() - interval '2 days'),
('50000000-0000-0000-0000-000000000003', 'guest-visitor-002', '20000000-0000-0000-0000-000000000004', now() - interval '1 day');

INSERT INTO "Reviews" ("Id", "GuestId", "ZoneId", "Rating", "Comment", "IsApproved", "CreatedAt", "UpdatedAt") VALUES
('60000000-0000-0000-0000-000000000001', 'guest-visitor-001', '20000000-0000-0000-0000-000000000001', 5, 'Không khí rất vui, món ốc tươi và phục vụ nhanh.', true, now() - interval '2 days', now() - interval '1 day'),
('60000000-0000-0000-0000-000000000002', 'guest-visitor-002', '20000000-0000-0000-0000-000000000003', 4, 'Chợ đông nhưng nhiều món ngon, nên đi buổi sáng.', true, now() - interval '2 days', now() - interval '1 day'),
('60000000-0000-0000-0000-000000000003', 'guest-visitor-003', '20000000-0000-0000-0000-000000000004', 5, 'Bánh tráng nướng và súp cua hợp khẩu vị.', true, now() - interval '1 day', now() - interval '12 hours'),
('60000000-0000-0000-0000-000000000004', 'guest-visitor-004', '20000000-0000-0000-0000-000000000002', 3, 'Nội dung đánh giá đang chờ duyệt.', false, now() - interval '6 hours', null);

INSERT INTO "QrDeepLinks" ("Id", "TokenHash", "Token", "TargetType", "TargetId", "Label", "IsActive", "ExpiresAt", "MaxUses", "CurrentUses", "CreatedAt", "UpdatedAt") VALUES
('70000000-0000-0000-0000-000000000001', '439bcf7678a5d68bc64ee408b3a02eb2bb3b1b53e9df0d9f78f0e9bf65e9e1df', 'poi-vinh-khanh-q4', 'poi', '20000000-0000-0000-0000-000000000001', 'Phố ốc Vĩnh Khánh', true, null, null, 12, now() - interval '5 days', now() - interval '1 day'),
('70000000-0000-0000-0000-000000000002', '96dfe82bf3f23ae8474bcb29ab78e8d4d64ca12a03297fdaa108379cae6e07b6', 'tour-am-thuc-q4', 'tour', '30000000-0000-0000-0000-000000000001', 'Tour ăn vặt Quận 4', true, null, null, 8, now() - interval '5 days', now() - interval '1 day'),
('70000000-0000-0000-0000-000000000003', 'be4ce47ec8c1e139185c83ee7a7c46f3208ba6ff6e8275eec540149b88f1b3c8', 'shop-xom-chieu-q4', 'shop', '10000000-0000-0000-0000-000000000002', 'Chợ Xóm Chiếu', true, null, null, 5, now() - interval '5 days', now() - interval '1 day'),
('70000000-0000-0000-0000-000000000004', 'ea4eebb9dc1ca84d4c49e53b2a0085022d834aa80e6ce01c797f2e71f51e0868', 'poi-hem-hai-san-q4', 'poi', '20000000-0000-0000-0000-000000000002', 'Hẻm hải sản Vĩnh Khánh', true, null, null, 0, now() - interval '5 days', null),
('70000000-0000-0000-0000-000000000005', '474bd42572b33b2da68f7c0b2d3a547e4631016b49b8f68b745bde8b17773118', 'poi-cho-xom-chieu-q4', 'poi', '20000000-0000-0000-0000-000000000003', 'Chợ Xóm Chiếu', true, null, null, 0, now() - interval '5 days', null),
('70000000-0000-0000-0000-000000000006', '95dbc119e103bcff2d3a08dd680e4e799a49b3eb373f475e4f4bce52611f13c3', 'poi-an-vat-xom-chieu-q4', 'poi', '20000000-0000-0000-0000-000000000004', 'Khu ăn vặt Xóm Chiếu', true, null, null, 0, now() - interval '5 days', null),
('70000000-0000-0000-0000-000000000007', 'ecf90949adc05a3178f3ff0fb90035c14bcfbeb54a44c094c59c3c3ef1431c24', 'poi-ben-nha-rong-q4', 'poi', '20000000-0000-0000-0000-000000000005', 'Bến Nhà Rồng', true, null, null, 0, now() - interval '5 days', null),
('70000000-0000-0000-0000-000000000008', 'a89f436ba7099fc1b2c41392aa19168db79b268940a0f0337b62579141f94177', 'poi-mon-moi-q4', 'poi', '20000000-0000-0000-0000-000000000006', 'Điểm thử món mới chờ duyệt', false, null, null, 0, now() - interval '1 day', null);

INSERT INTO "QrScanEvents" ("Id", "QrCodeId", "TargetType", "TargetId", "GuestId", "SessionId", "UserAgent", "Language", "Referrer", "IpHash", "CreatedAt") VALUES
('71000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000001', 'poi', '20000000-0000-0000-0000-000000000001', 'guest-location-android-vi', 'session-location-001', 'Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 Chrome/126.0 Mobile Safari/537.36', 'vi', 'https://amthucquan4.vn/qr', 'mock-ip-hash-01', now() - interval '10 minutes'),
('71000000-0000-0000-0000-000000000002', '70000000-0000-0000-0000-000000000002', 'tour', '30000000-0000-0000-0000-000000000001', 'guest-location-iphone-en', 'session-location-002', 'Mozilla/5.0 (iPhone; CPU iPhone OS 17_5 like Mac OS X) AppleWebKit/605.1.15 Version/17.5 Mobile/15E148 Safari/604.1', 'en', 'https://amthucquan4.vn/qr', 'mock-ip-hash-02', now() - interval '14 minutes'),
('71000000-0000-0000-0000-000000000003', '70000000-0000-0000-0000-000000000003', 'shop', '10000000-0000-0000-0000-000000000002', 'guest-location-android-ko', 'session-location-003', 'Mozilla/5.0 (Linux; Android 13) AppleWebKit/537.36 Chrome/125.0 Mobile Safari/537.36', 'ko', null, 'mock-ip-hash-03', now() - interval '7 minutes'),
('71000000-0000-0000-0000-000000000004', '70000000-0000-0000-0000-000000000002', 'tour', '30000000-0000-0000-0000-000000000001', 'guest-route-japanese', 'session-location-004', 'Mozilla/5.0 (iPhone; CPU iPhone OS 17_4 like Mac OS X) AppleWebKit/605.1.15 Mobile/15E148 Safari/604.1', 'ja', null, 'mock-ip-hash-04', now() - interval '1 day'),
('71000000-0000-0000-0000-000000000005', '70000000-0000-0000-0000-000000000001', 'poi', '20000000-0000-0000-0000-000000000001', 'guest-desktop-fr', 'session-location-005', 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/126.0 Safari/537.36', 'fr', null, 'mock-ip-hash-05', now() - interval '5 hours'),
('71000000-0000-0000-0000-000000000006', '70000000-0000-0000-0000-000000000002', 'tour', '30000000-0000-0000-0000-000000000001', 'guest-route-german', 'session-location-006', 'Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 Chrome/126.0 Mobile Safari/537.36', 'de', null, 'mock-ip-hash-06', now() - interval '3 days'),
('71000000-0000-0000-0000-000000000007', '70000000-0000-0000-0000-000000000003', 'shop', '10000000-0000-0000-0000-000000000002', 'guest-route-spanish', 'session-location-007', 'Mozilla/5.0 (iPhone; CPU iPhone OS 16_7 like Mac OS X) AppleWebKit/605.1.15 Mobile/15E148 Safari/604.1', 'es', null, 'mock-ip-hash-07', now() - interval '2 days'),
('71000000-0000-0000-0000-000000000008', '70000000-0000-0000-0000-000000000001', 'poi', '20000000-0000-0000-0000-000000000001', 'guest-location-pending', 'session-location-008', 'Mozilla/5.0 (Linux; Android 12) AppleWebKit/537.36 Chrome/124.0 Mobile Safari/537.36', 'vi', null, 'mock-ip-hash-08', now() - interval '3 minutes');

INSERT INTO "QrLocationSessions" ("Id", "QrScanEventId", "TrackingTokenHash", "GuestId", "SessionId", "Status", "StartedAt", "ExpiresAt", "LastReportedAt", "EndedAt") VALUES
('72000000-0000-0000-0000-000000000001', '71000000-0000-0000-0000-000000000001', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa1', 'guest-location-android-vi', 'session-location-001', 'granted', now() - interval '10 minutes', now() + interval '20 minutes', now() - interval '1 minute', null),
('72000000-0000-0000-0000-000000000002', '71000000-0000-0000-0000-000000000002', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa2', 'guest-location-iphone-en', 'session-location-002', 'granted', now() - interval '14 minutes', now() + interval '16 minutes', now() - interval '2 minutes', null),
('72000000-0000-0000-0000-000000000003', '71000000-0000-0000-0000-000000000003', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa3', 'guest-location-android-ko', 'session-location-003', 'denied', now() - interval '7 minutes', now() + interval '23 minutes', null, now() - interval '7 minutes'),
('72000000-0000-0000-0000-000000000004', '71000000-0000-0000-0000-000000000004', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa4', 'guest-route-japanese', 'session-location-004', 'expired', now() - interval '1 day', now() - interval '23 hours 30 minutes', now() - interval '23 hours 31 minutes', now() - interval '23 hours 30 minutes'),
('72000000-0000-0000-0000-000000000005', '71000000-0000-0000-0000-000000000005', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa5', 'guest-desktop-fr', 'session-location-005', 'unavailable', now() - interval '5 hours', now() - interval '4 hours 30 minutes', null, now() - interval '5 hours'),
('72000000-0000-0000-0000-000000000006', '71000000-0000-0000-0000-000000000006', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa6', 'guest-route-german', 'session-location-006', 'expired', now() - interval '3 days', now() - interval '2 days 23 hours 30 minutes', now() - interval '2 days 23 hours 31 minutes', now() - interval '2 days 23 hours 30 minutes'),
('72000000-0000-0000-0000-000000000007', '71000000-0000-0000-0000-000000000007', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa7', 'guest-route-spanish', 'session-location-007', 'stopped', now() - interval '2 days', now() - interval '1 day 23 hours 30 minutes', now() - interval '1 day 23 hours 42 minutes', now() - interval '1 day 23 hours 41 minutes'),
('72000000-0000-0000-0000-000000000008', '71000000-0000-0000-0000-000000000008', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa8', 'guest-location-pending', 'session-location-008', 'pending', now() - interval '3 minutes', now() + interval '27 minutes', null, null);

INSERT INTO "QrLocationSamples" ("Id", "LocationSessionId", "Latitude", "Longitude", "AccuracyMeters", "ClientRecordedAt", "CreatedAt") VALUES
('73000000-0000-0000-0000-000000000001', '72000000-0000-0000-0000-000000000001', 10.759080, 106.704620, 18, now() - interval '9 minutes', now() - interval '9 minutes'),
('73000000-0000-0000-0000-000000000002', '72000000-0000-0000-0000-000000000001', 10.758810, 106.704790, 20, now() - interval '5 minutes', now() - interval '5 minutes'),
('73000000-0000-0000-0000-000000000003', '72000000-0000-0000-0000-000000000001', 10.758540, 106.704980, 16, now() - interval '1 minute', now() - interval '1 minute'),
('73000000-0000-0000-0000-000000000004', '72000000-0000-0000-0000-000000000002', 10.768640, 106.706760, 24, now() - interval '12 minutes', now() - interval '12 minutes'),
('73000000-0000-0000-0000-000000000005', '72000000-0000-0000-0000-000000000002', 10.764900, 106.707200, 28, now() - interval '7 minutes', now() - interval '7 minutes'),
('73000000-0000-0000-0000-000000000006', '72000000-0000-0000-0000-000000000002', 10.761640, 106.707620, 19, now() - interval '2 minutes', now() - interval '2 minutes'),
('73000000-0000-0000-0000-000000000007', '72000000-0000-0000-0000-000000000004', 10.768640, 106.706760, 15, now() - interval '23 hours 58 minutes', now() - interval '23 hours 58 minutes'),
('73000000-0000-0000-0000-000000000008', '72000000-0000-0000-0000-000000000004', 10.759080, 106.704620, 18, now() - interval '23 hours 50 minutes', now() - interval '23 hours 50 minutes'),
('73000000-0000-0000-0000-000000000009', '72000000-0000-0000-0000-000000000004', 10.758540, 106.704980, 17, now() - interval '23 hours 44 minutes', now() - interval '23 hours 44 minutes'),
('73000000-0000-0000-0000-000000000010', '72000000-0000-0000-0000-000000000004', 10.760980, 106.707220, 22, now() - interval '23 hours 34 minutes', now() - interval '23 hours 34 minutes'),
('73000000-0000-0000-0000-000000000011', '72000000-0000-0000-0000-000000000006', 10.768640, 106.706760, 21, now() - interval '2 days 23 hours 58 minutes', now() - interval '2 days 23 hours 58 minutes'),
('73000000-0000-0000-0000-000000000012', '72000000-0000-0000-0000-000000000006', 10.759080, 106.704620, 19, now() - interval '2 days 23 hours 51 minutes', now() - interval '2 days 23 hours 51 minutes'),
('73000000-0000-0000-0000-000000000013', '72000000-0000-0000-0000-000000000006', 10.758540, 106.704980, 18, now() - interval '2 days 23 hours 45 minutes', now() - interval '2 days 23 hours 45 minutes'),
('73000000-0000-0000-0000-000000000014', '72000000-0000-0000-0000-000000000006', 10.760980, 106.707220, 26, now() - interval '2 days 23 hours 36 minutes', now() - interval '2 days 23 hours 36 minutes'),
('73000000-0000-0000-0000-000000000015', '72000000-0000-0000-0000-000000000007', 10.761640, 106.707620, 14, now() - interval '1 day 23 hours 55 minutes', now() - interval '1 day 23 hours 55 minutes'),
('73000000-0000-0000-0000-000000000016', '72000000-0000-0000-0000-000000000007', 10.760980, 106.707220, 16, now() - interval '1 day 23 hours 42 minutes', now() - interval '1 day 23 hours 42 minutes');

INSERT INTO "PoiVisitEvents" ("Id", "LocationSessionId", "PoiId", "LocationSampleId", "EnteredAt") VALUES
('74000000-0000-0000-0000-000000000001', '72000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000001', '73000000-0000-0000-0000-000000000001', now() - interval '9 minutes'),
('74000000-0000-0000-0000-000000000002', '72000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000002', '73000000-0000-0000-0000-000000000003', now() - interval '1 minute'),
('74000000-0000-0000-0000-000000000003', '72000000-0000-0000-0000-000000000002', '20000000-0000-0000-0000-000000000005', '73000000-0000-0000-0000-000000000004', now() - interval '12 minutes'),
('74000000-0000-0000-0000-000000000004', '72000000-0000-0000-0000-000000000002', '20000000-0000-0000-0000-000000000003', '73000000-0000-0000-0000-000000000006', now() - interval '2 minutes'),
('74000000-0000-0000-0000-000000000005', '72000000-0000-0000-0000-000000000004', '20000000-0000-0000-0000-000000000005', '73000000-0000-0000-0000-000000000007', now() - interval '23 hours 58 minutes'),
('74000000-0000-0000-0000-000000000006', '72000000-0000-0000-0000-000000000004', '20000000-0000-0000-0000-000000000001', '73000000-0000-0000-0000-000000000008', now() - interval '23 hours 50 minutes'),
('74000000-0000-0000-0000-000000000007', '72000000-0000-0000-0000-000000000004', '20000000-0000-0000-0000-000000000002', '73000000-0000-0000-0000-000000000009', now() - interval '23 hours 44 minutes'),
('74000000-0000-0000-0000-000000000008', '72000000-0000-0000-0000-000000000004', '20000000-0000-0000-0000-000000000004', '73000000-0000-0000-0000-000000000010', now() - interval '23 hours 34 minutes'),
('74000000-0000-0000-0000-000000000009', '72000000-0000-0000-0000-000000000006', '20000000-0000-0000-0000-000000000005', '73000000-0000-0000-0000-000000000011', now() - interval '2 days 23 hours 58 minutes'),
('74000000-0000-0000-0000-000000000010', '72000000-0000-0000-0000-000000000006', '20000000-0000-0000-0000-000000000001', '73000000-0000-0000-0000-000000000012', now() - interval '2 days 23 hours 51 minutes'),
('74000000-0000-0000-0000-000000000011', '72000000-0000-0000-0000-000000000006', '20000000-0000-0000-0000-000000000002', '73000000-0000-0000-0000-000000000013', now() - interval '2 days 23 hours 45 minutes'),
('74000000-0000-0000-0000-000000000012', '72000000-0000-0000-0000-000000000006', '20000000-0000-0000-0000-000000000004', '73000000-0000-0000-0000-000000000014', now() - interval '2 days 23 hours 36 minutes'),
('74000000-0000-0000-0000-000000000013', '72000000-0000-0000-0000-000000000007', '20000000-0000-0000-0000-000000000003', '73000000-0000-0000-0000-000000000015', now() - interval '1 day 23 hours 55 minutes'),
('74000000-0000-0000-0000-000000000014', '72000000-0000-0000-0000-000000000007', '20000000-0000-0000-0000-000000000004', '73000000-0000-0000-0000-000000000016', now() - interval '1 day 23 hours 42 minutes');

INSERT INTO "AnalyticsEvents" ("Id", "Type", "AnonymousId", "SessionId", "PoiId", "ShopId", "TourId", "MetadataJson", "OccurredAt", "CreatedAt") VALUES
('75000000-0000-0000-0000-000000000001', 'audio_play_attempt', 'guest-location-android-vi', 'session-location-001', '20000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', null, '{"language":"vi","source":"qr"}', now() - interval '8 minutes', now() - interval '8 minutes'),
('75000000-0000-0000-0000-000000000002', 'audio_play_attempt', 'guest-location-android-vi', 'session-location-001', '20000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000001', null, '{"language":"vi","source":"qr"}', now() - interval '45 seconds', now() - interval '45 seconds'),
('75000000-0000-0000-0000-000000000003', 'audio_play_attempt', 'guest-location-iphone-en', 'session-location-002', '20000000-0000-0000-0000-000000000005', '10000000-0000-0000-0000-000000000003', null, '{"language":"en","source":"qr"}', now() - interval '11 minutes', now() - interval '11 minutes'),
('75000000-0000-0000-0000-000000000004', 'audio_play_attempt', 'guest-location-iphone-en', 'session-location-002', '20000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000002', null, '{"language":"en","source":"qr"}', now() - interval '90 seconds', now() - interval '90 seconds'),
('75000000-0000-0000-0000-000000000005', 'audio_play_attempt', 'guest-route-japanese', 'session-location-004', '20000000-0000-0000-0000-000000000005', '10000000-0000-0000-0000-000000000003', null, '{"language":"ja","source":"qr"}', now() - interval '23 hours 57 minutes', now() - interval '23 hours 57 minutes'),
('75000000-0000-0000-0000-000000000006', 'audio_play_attempt', 'guest-route-japanese', 'session-location-004', '20000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', null, '{"language":"ja","source":"qr"}', now() - interval '23 hours 49 minutes', now() - interval '23 hours 49 minutes'),
('75000000-0000-0000-0000-000000000007', 'audio_play_attempt', 'guest-route-german', 'session-location-006', '20000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', null, '{"language":"de","source":"qr"}', now() - interval '2 days 23 hours 50 minutes', now() - interval '2 days 23 hours 50 minutes'),
('75000000-0000-0000-0000-000000000008', 'audio_play_attempt', 'guest-route-german', 'session-location-006', '20000000-0000-0000-0000-000000000004', '10000000-0000-0000-0000-000000000002', null, '{"language":"de","source":"qr"}', now() - interval '2 days 23 hours 35 minutes', now() - interval '2 days 23 hours 35 minutes'),
('75000000-0000-0000-0000-000000000009', 'poi_view_from_qr', 'guest-location-android-vi', 'session-location-001', '20000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', null, '{"qrScanId":"71000000-0000-0000-0000-000000000001"}', now() - interval '9 minutes', now() - interval '9 minutes'),
('75000000-0000-0000-0000-000000000010', 'poi_view_from_qr', 'guest-location-iphone-en', 'session-location-002', '20000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000002', null, '{"qrScanId":"71000000-0000-0000-0000-000000000002"}', now() - interval '3 minutes', now() - interval '3 minutes');

INSERT INTO "AppSettings" ("Key", "Value", "UpdatedAt") VALUES
('frontend.origin', 'http://localhost:5173', now() - interval '1 day'),
('tour.default_language', 'vi', now() - interval '1 day'),
('audio.default_voice', 'M1', now() - interval '1 day');

