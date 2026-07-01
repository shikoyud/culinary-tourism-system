import { browser } from '$app/environment';
import { goto } from '$app/navigation';
import { api } from '$lib/api/client';
import type { AuthUserResponse, LoginResponse } from '$lib/types/api';

const ACCESS_KEY = 'cts.accessToken';
const REFRESH_KEY = 'cts.refreshToken';
const USER_KEY = 'cts.user';

class AuthState {
	accessToken = $state<string | null>(null);
	refreshToken = $state<string | null>(null);
	user = $state<AuthUserResponse | null>(null);
	loading = $state(false);
	error = $state<string | null>(null);
	initialized = $state(false);
	private initPromise: Promise<void> | null = null;

	get isAuthenticated() {
		return Boolean(this.accessToken && this.user);
	}

	get isAdmin() {
		return this.user?.role === 0;
	}

	get isVendor() {
		return this.user?.role === 1;
	}

	init(): Promise<void> {
		if (this.initPromise) return this.initPromise;
		this.initPromise = this.restore();
		return this.initPromise;
	}

	private async restore() {
		if (!browser) {
			this.initialized = true;
			return;
		}

		this.accessToken = localStorage.getItem(ACCESS_KEY);
		this.refreshToken = localStorage.getItem(REFRESH_KEY);
		const cachedUser = localStorage.getItem(USER_KEY);
		try {
			this.user = cachedUser ? JSON.parse(cachedUser) : null;
		} catch {
			this.user = null;
			localStorage.removeItem(USER_KEY);
		}

		try {
			if (this.accessToken) await this.me();
		} catch {
			this.clear();
		} finally {
			this.initialized = true;
		}
	}

	async login(username: string, password: string) {
		this.loading = true;
		this.error = null;
		try {
			const response = await api.post<LoginResponse>('/auth/login', { username, password });
			this.accessToken = response.accessToken;
			this.refreshToken = response.refreshToken;
			this.persistTokens();
			await this.me();
			return response;
		} catch (error) {
			this.error = error instanceof Error ? error.message : 'Không thể đăng nhập.';
			throw error;
		} finally {
			this.loading = false;
		}
	}

	async me() {
		if (!this.accessToken) return null;
		const user = await api.get<AuthUserResponse>('/auth/me');
		this.user = user;
		if (browser) localStorage.setItem(USER_KEY, JSON.stringify(user));
		return user;
	}

	async refresh() {
		if (!this.refreshToken) return null;
		const response = await api.post<LoginResponse>('/auth/refresh', { refreshToken: this.refreshToken });
		this.accessToken = response.accessToken;
		this.refreshToken = response.refreshToken;
		this.persistTokens();
		return response;
	}

	async logout() {
		try {
			await api.post('/auth/logout');
		} catch {
			// Always clear local credentials even when the API is unavailable.
		}
		this.clear();
		await goto('/login');
	}

	clear() {
		this.accessToken = null;
		this.refreshToken = null;
		this.user = null;
		this.error = null;
		if (!browser) return;
		localStorage.removeItem(ACCESS_KEY);
		localStorage.removeItem(REFRESH_KEY);
		localStorage.removeItem(USER_KEY);
	}

	private persistTokens() {
		if (!browser) return;
		if (this.accessToken) localStorage.setItem(ACCESS_KEY, this.accessToken);
		if (this.refreshToken) localStorage.setItem(REFRESH_KEY, this.refreshToken);
	}
}

export const auth = new AuthState();
