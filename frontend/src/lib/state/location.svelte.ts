import { browser } from '$app/environment';
import { api } from '$lib/api/client';

const TOKEN_KEY = 'cts.locationToken';
const EXPIRES_KEY = 'cts.locationExpiresAt';
const STATUS_KEY = 'cts.locationStatus';
const MIN_SEND_INTERVAL = 60_000;
const HEARTBEAT_INTERVAL = 300_000;
const MIN_MOVEMENT_METERS = 30;

export type TouristLocation = { latitude: number; longitude: number; accuracy: number; recordedAt: string };

class LocationState {
	status = $state<'idle' | 'requesting' | 'granted' | 'denied' | 'unavailable' | 'stopped' | 'expired'>('idle');
	position = $state<TouristLocation | null>(null);
	error = $state<string | null>(null);
	expiresAt = $state<string | null>(null);
	private trackingToken: string | null = null;
	private watchId: number | null = null;
	private heartbeatId: number | null = null;
	private expiryId: number | null = null;
	private initialized = false;
	private lastSentAt = 0;
	private lastSentPosition: TouristLocation | null = null;

	init() {
		if (!browser || this.initialized) return;
		this.initialized = true;
		this.trackingToken = sessionStorage.getItem(TOKEN_KEY);
		this.expiresAt = sessionStorage.getItem(EXPIRES_KEY);
		if (sessionStorage.getItem(STATUS_KEY) === 'granted') this.status = 'granted';
		document.addEventListener('visibilitychange', this.handleVisibility);
		if (this.trackingToken && this.expiresAt && new Date(this.expiresAt) > new Date()) {
			this.scheduleExpiry();
			if (this.status === 'granted' && !document.hidden) this.startWatch();
		} else this.clearSession();
	}

	begin(trackingToken: string, expiresAt: string) {
		if (!browser) return;
		this.stopWatch();
		this.trackingToken = trackingToken;
		this.expiresAt = expiresAt;
		this.status = 'requesting';
		this.error = null;
		sessionStorage.setItem(TOKEN_KEY, trackingToken);
		sessionStorage.setItem(EXPIRES_KEY, expiresAt);
		sessionStorage.setItem(STATUS_KEY, this.status);
		this.scheduleExpiry();
		this.startWatch();
	}

	locateOnce() {
		if (!browser || !navigator.geolocation) {
			void this.handleUnavailable();
			return;
		}
		if (this.trackingToken) this.status = 'requesting';
		navigator.geolocation.getCurrentPosition(
			(position) => this.handlePosition(position, true),
			(error) => void this.handleError(error),
			{ enableHighAccuracy: false, maximumAge: 60_000, timeout: 15_000 }
		);
	}

	async stop() {
		this.stopWatch();
		if (this.trackingToken) await this.reportStatus('stopped');
		this.status = 'stopped';
		this.clearSession();
	}

	private startWatch() {
		if (!browser || this.watchId !== null || document.hidden) return;
		if (!navigator.geolocation) {
			void this.handleUnavailable();
			return;
		}
		this.watchId = navigator.geolocation.watchPosition(
			(position) => this.handlePosition(position),
			(error) => void this.handleError(error),
			{ enableHighAccuracy: false, maximumAge: 60_000, timeout: 15_000 }
		);
		this.heartbeatId ??= window.setInterval(() => {
			if (!document.hidden && this.position && this.trackingToken) void this.sendPosition(this.position, true);
		}, HEARTBEAT_INTERVAL);
	}

	private stopWatch() {
		if (this.watchId !== null && browser && navigator.geolocation) navigator.geolocation.clearWatch(this.watchId);
		if (this.heartbeatId !== null && browser) window.clearInterval(this.heartbeatId);
		this.watchId = null;
		this.heartbeatId = null;
	}

	private handlePosition(position: GeolocationPosition, force = false) {
		const next = { latitude: position.coords.latitude, longitude: position.coords.longitude, accuracy: position.coords.accuracy, recordedAt: new Date(position.timestamp).toISOString() };
		this.position = next;
		this.error = null;
		if (this.trackingToken) {
			this.status = 'granted';
			sessionStorage.setItem(STATUS_KEY, this.status);
			void this.sendPosition(next, force);
		}
	}

	private async sendPosition(position: TouristLocation, force = false) {
		if (!this.trackingToken) return;
		const now = Date.now();
		const moved = this.lastSentPosition ? distanceMeters(this.lastSentPosition, position) : Number.POSITIVE_INFINITY;
		if (!force && this.lastSentAt && (now - this.lastSentAt < MIN_SEND_INTERVAL || moved < MIN_MOVEMENT_METERS)) return;
		try {
			const response = await api.post<{ accepted: boolean }>('/qrcode/location', {
				trackingToken: this.trackingToken, latitude: position.latitude, longitude: position.longitude,
				accuracyMeters: position.accuracy, clientRecordedAt: position.recordedAt
			});
			if (response.accepted) {
				this.lastSentAt = now;
				this.lastSentPosition = position;
			}
		} catch (error) {
			this.error = error instanceof Error ? error.message : 'Không gửi được vị trí.';
		}
	}

	private async handleError(error: GeolocationPositionError) {
		const status = error.code === error.PERMISSION_DENIED ? 'denied' : 'unavailable';
		this.status = status;
		this.error = error.code === error.PERMISSION_DENIED ? 'Bạn đã từ chối chia sẻ vị trí.' : 'Không thể lấy vị trí hiện tại.';
		this.stopWatch();
		if (this.trackingToken) await this.reportStatus(status);
	}

	private async handleUnavailable() {
		this.status = 'unavailable';
		this.error = window.isSecureContext ? 'Trình duyệt không hỗ trợ định vị.' : 'Định vị cần kết nối HTTPS.';
		if (this.trackingToken) await this.reportStatus('unavailable');
	}

	private async reportStatus(status: 'denied' | 'unavailable' | 'stopped' | 'expired') {
		if (!this.trackingToken) return;
		try { await api.patch('/qrcode/location/status', { trackingToken: this.trackingToken, status }); } catch { /* best effort */ }
	}

	private scheduleExpiry() {
		if (!browser || !this.expiresAt) return;
		if (this.expiryId !== null) window.clearTimeout(this.expiryId);
		this.expiryId = window.setTimeout(() => {
			this.stopWatch();
			this.status = 'expired';
			void this.reportStatus('expired');
			this.clearSession();
		}, Math.max(0, new Date(this.expiresAt).getTime() - Date.now()));
	}

	private handleVisibility = () => {
		if (document.hidden) this.stopWatch();
		else if (this.trackingToken && this.status === 'granted') this.startWatch();
	};

	private clearSession() {
		if (!browser) return;
		sessionStorage.removeItem(TOKEN_KEY);
		sessionStorage.removeItem(EXPIRES_KEY);
		sessionStorage.removeItem(STATUS_KEY);
		this.trackingToken = null;
		this.expiresAt = null;
		if (this.expiryId !== null) window.clearTimeout(this.expiryId);
		this.expiryId = null;
	}
}

function distanceMeters(a: TouristLocation, b: TouristLocation) {
	const radius = 6_371_000;
	const lat1 = a.latitude * Math.PI / 180;
	const lat2 = b.latitude * Math.PI / 180;
	const deltaLat = (b.latitude - a.latitude) * Math.PI / 180;
	const deltaLng = (b.longitude - a.longitude) * Math.PI / 180;
	const value = Math.sin(deltaLat / 2) ** 2 + Math.cos(lat1) * Math.cos(lat2) * Math.sin(deltaLng / 2) ** 2;
	return radius * 2 * Math.atan2(Math.sqrt(value), Math.sqrt(1 - value));
}

export const touristLocation = new LocationState();
