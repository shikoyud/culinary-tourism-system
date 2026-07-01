export type Id = string;

export interface PagedResponse<T> {
	items: T[];
	page: number;
	pageSize: number;
	totalItems: number;
	totalPages: number;
}

export interface AuthUserResponse {
	id: Id;
	username: string;
	fullName: string;
	email: string;
	role: number;
	roleName: string;
	isActive: boolean;
}

export interface LoginResponse {
	accessToken: string;
	refreshToken: string;
	accessTokenExpiresAt: string;
	refreshTokenExpiresAt: string;
	tokenType: string;
	token: string;
	username: string;
	role: string;
}

export interface CategoryDto {
	id: number;
	name: string;
	icon?: string;
	description?: string;
	activePoiCount: number;
}

export interface ShopHourDto {
	id: Id;
	dayOfWeek: number | null;
	openTime: string | null;
	closeTime: string | null;
}

export interface AudioLanguageDto {
	code: string;
	name: string;
}

export interface NarrationDto {
	id: Id;
	language?: string | null;
	text?: string | null;
	voiceId?: string | null;
	fileUrl?: string | null;
	audioStatus?: string | null;
	approvalStatus?: string | null;
	generatedAt?: string | null;
	generationError?: string | null;
	isManualOverride?: boolean;
}

export interface PoiDto {
	id: Id;
	shopId?: Id | null;
	shopName?: string | null;
	shopAddress?: string | null;
	shopPhoneNumber?: string | null;
	name: string;
	imageUrl?: string | null;
	latitude: number;
	longitude: number;
	radius?: number | null;
	orderIndex?: number | null;
	zoneType?: number | null;
	isActive: boolean;
	isMain: boolean;
	isLocked: boolean;
	isHidden: boolean;
	lockReason?: string | null;
	activeTime?: number | null;
	language?: string | null;
	description?: string | null;
	distanceMeters?: number | null;
	createdAt: string;
	updatedAt?: string | null;
	shopHours: ShopHourDto[];
	narrations: NarrationDto[];
}

export interface CreatePoiRequest {
	shopId: Id;
	name: string;
	descriptionVi: string;
	imageUrl?: string | null;
	latitude: number;
	longitude: number;
	radius?: number | null;
	orderIndex?: number | null;
	zoneType?: number | null;
	isMain?: boolean;
	activeTime?: number | null;
	isActive?: boolean | null;
}

export interface UpdatePoiRequest {
	shopId?: Id | null;
	name?: string | null;
	descriptionVi?: string | null;
	imageUrl?: string | null;
	latitude?: number | null;
	longitude?: number | null;
	radius?: number | null;
	orderIndex?: number | null;
	zoneType?: number | null;
	isActive?: boolean | null;
	isMain?: boolean | null;
	activeTime?: number | null;
}

export interface QueueLocalizationResultDto {
	scope: string;
	poiId?: Id | null;
	narrationId?: Id | null;
	language?: string | null;
	status: string;
	forceManualOverride: boolean;
}

export interface BackfillLocalizationResultDto {
	queuedPois: number;
	status: string;
}

export interface ShopDto {
	id: Id;
	name: string;
	address?: string | null;
	phoneNumber?: string | null;
	imageUrl?: string | null;
	createdAt: string;
	poiCount: number;
	hours: ShopHourDto[];
	pois: PoiDto[];
}

export interface TourPoiDto {
	id: Id;
	orderIndex?: number | null;
	name: string;
	description?: string | null;
	language?: string | null;
	imageUrl?: string | null;
	latitude: number;
	longitude: number;
	radius?: number | null;
	zoneType?: number | null;
	shopId?: Id | null;
	shopName?: string | null;
}

export interface TourDto {
	id: Id;
	name: string;
	localizedName?: string | null;
	description?: string | null;
	language?: string | null;
	imageUrl?: string | null;
	duration?: number | null;
	poiCount: number;
	createdAt: string;
	updatedAt?: string | null;
	pois: TourPoiDto[];
}

export interface FavoriteDto {
	id: Id;
	guestId: string;
	poiId: Id;
	createdAt: string;
	poi?: PoiDto | null;
}

export interface ReviewDto {
	id: Id;
	guestId: string;
	poiId: Id;
	poiName?: string | null;
	rating: number;
	comment?: string | null;
	isApproved: boolean;
	createdAt: string;
	updatedAt?: string | null;
}

export interface AdminDashboardDto {
	totalUsers: number;
	activeUsers: number;
	pendingVendors: number;
	totalShops: number;
	totalPois: number;
	activePois: number;
	pendingPois: number;
	totalTours: number;
	totalFavorites: number;
	totalNarrations: number;
	pendingAudio: number;
	approvedAudio: number;
	totalQrCodes: number;
	activeQrCodes: number;
	totalQrScans: number;
	totalQrDevices: number;
	activeQrDevices: number;
}

export type AnalyticsOverviewDto = Omit<AdminDashboardDto, 'pendingVendors' | 'pendingPois' | 'pendingAudio' | 'approvedAudio' | 'totalQrDevices' | 'activeQrDevices'> & {
	approvedNarrations: number;
};

export interface PendingVendorDto {
	id: Id;
	username: string;
	fullName: string;
	email: string;
	createdAt: string;
}

export interface PendingPoiDto {
	id: Id;
	name: string;
	shopId?: Id | null;
	shopName?: string | null;
	isActive: boolean;
	isHidden: boolean;
	isLocked: boolean;
	lockReason?: string | null;
	createdAt: string;
	updatedAt?: string | null;
}

export interface PendingAudioDto {
	id: Id;
	poiId?: Id | null;
	poiName?: string | null;
	language?: string | null;
	text?: string | null;
	audioStatus?: string | null;
	approvalStatus?: string | null;
	updatedBy?: Id | null;
	updatedAt?: string | null;
	generatedAt?: string | null;
	generationError?: string | null;
	isManualOverride?: boolean;
}

export interface UserDto {
	id: Id;
	username: string;
	fullName: string;
	email: string;
	role: number;
	roleName: string;
	isActive: boolean;
	createdAt: string;
	shops: { id: Id; name: string; address?: string | null }[];
}

export interface QrCodeDto {
	id: Id;
	targetType?: string | null;
	targetId?: Id | null;
	targetRoute?: string | null;
	targetUrl?: string | null;
	scanUrl?: string | null;
	label?: string | null;
	isActive: boolean;
	expiresAt?: string | null;
	maxUses?: number | null;
	currentUses: number;
	createdAt: string;
	updatedAt?: string | null;
	token?: string;
}

export interface QrScanResponse {
	id: Id;
	targetType?: string | null;
	targetId?: Id | null;
	targetRoute?: string | null;
	targetUrl?: string | null;
	autoplay: boolean;
	scanEventId?: Id | null;
	label?: string | null;
	currentUses: number;
}

export interface QrScanEventDto {
	id: Id;
	qrCodeId: Id;
	label?: string | null;
	targetType?: string | null;
	targetId?: Id | null;
	guestId?: string | null;
	sessionId?: string | null;
	language?: string | null;
	userAgent?: string | null;
	createdAt: string;
}

export interface QrDeviceSessionDto {
	deviceKey: string;
	guestId?: string | null;
	sessionId?: string | null;
	language?: string | null;
	userAgent?: string | null;
	deviceSummary: string;
	scanCount: number;
	uniqueTargetCount: number;
	firstSeenAt: string;
	lastSeenAt: string;
	isActiveNow: boolean;
	recentTargets: string[];
}

export interface AppSettingDto {
	key: string;
	value?: string | null;
	updatedAt?: string | null;
}
