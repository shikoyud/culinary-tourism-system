import { browser } from '$app/environment';
import { api } from '$lib/api/client';
import type { FavoriteDto, Id } from '$lib/types/api';

const GUEST_KEY = 'cts.guestId';
const CONSENT_KEY = 'cts.analyticsConsent';
const LANG_KEY = 'cts.lang';
const SUPPORTED_LANGUAGES = new Set(['vi', 'en', 'ko', 'ja', 'ar', 'de', 'el', 'es', 'fr', 'id', 'it', 'ru']);

export function normalizeSupportedLanguage(value?: string | null) {
	if (!value) return null;
	const language = value.trim().toLowerCase().replace('_', '-').split('-')[0];
	return SUPPORTED_LANGUAGES.has(language) ? language : null;
}

function createGuestId() {
	if (typeof globalThis.crypto?.randomUUID === 'function') {
		return `guest-${globalThis.crypto.randomUUID()}`;
	}

	// Some browsers and non-secure development origins do not expose randomUUID.
	const bytes = new Uint8Array(16);
	if (typeof globalThis.crypto?.getRandomValues === 'function') {
		globalThis.crypto.getRandomValues(bytes);
	} else {
		for (let index = 0; index < bytes.length; index += 1) {
			bytes[index] = Math.floor(Math.random() * 256);
		}
	}

	return `guest-${Array.from(bytes, (byte) => byte.toString(16).padStart(2, '0')).join('')}`;
}

class GuestState {
	guestId = $state('guest-initializing');
	favorites = $state<FavoriteDto[]>([]);
	analyticsConsent = $state(false);
	lang = $state('vi');

	init() {
		if (!browser) return;
		this.guestId = localStorage.getItem(GUEST_KEY) ?? createGuestId();
		this.analyticsConsent = localStorage.getItem(CONSENT_KEY) === 'true';
		this.lang = localStorage.getItem(LANG_KEY) ?? 'vi';
		localStorage.setItem(GUEST_KEY, this.guestId);
		void this.loadFavorites();
	}

	async loadFavorites() {
		this.favorites = await api.get<FavoriteDto[]>('/favorites', { guestId: this.guestId, lang: this.lang });
	}

	isFavorite(poiId: Id) {
		return this.favorites.some((favorite) => favorite.poiId === poiId);
	}

	async toggleFavorite(poiId: Id) {
		const existing = this.favorites.find((favorite) => favorite.poiId === poiId);
		if (existing) {
			await api.delete(`/favorites/${existing.id}`);
		} else {
			await api.post<FavoriteDto>('/favorites', { guestId: this.guestId, poiId });
		}
		await this.loadFavorites();
	}

	setAnalyticsConsent(value: boolean) {
		this.analyticsConsent = value;
		if (browser) localStorage.setItem(CONSENT_KEY, String(value));
	}

	setLang(value: string) {
		const language = normalizeSupportedLanguage(value) ?? 'vi';
		this.lang = language;
		if (browser) localStorage.setItem(LANG_KEY, language);
	}

	detectBrowserLanguage() {
		if (!browser) return this.lang;
		const browserLanguages = [...(navigator.languages ?? []), navigator.language];
		const language = browserLanguages
			.map((value) => normalizeSupportedLanguage(value))
			.find((value): value is string => value !== null) ?? 'vi';
		this.setLang(language);
		return language;
	}

	async track(type: string, payload: Record<string, string | undefined | null> = {}) {
		if (!this.analyticsConsent) return;
		const poiId = payload.poiId ?? null;
		const shopId = payload.shopId ?? null;
		const tourId = payload.tourId ?? null;
		await api.post('/analytics/events', {
			anonymousId: this.guestId,
			sessionId: this.guestId,
			events: [
				{
					type,
					poiId,
					shopId,
					tourId,
					occurredAt: new Date().toISOString(),
					metadata: payload
				}
			]
		});
	}
}

export const guest = new GuestState();
