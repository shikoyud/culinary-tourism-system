import { env } from '$env/dynamic/public';
import { auth } from '$lib/state/auth.svelte';

export class ApiError extends Error {
	status: number;
	details: unknown;

	constructor(message: string, status: number, details?: unknown) {
		super(message);
		this.name = 'ApiError';
		this.status = status;
		this.details = details;
	}
}

const baseUrl = (env.PUBLIC_API_BASE_URL || (typeof window === 'undefined' ? 'http://localhost:5173' : window.location.origin)).replace(/\/$/, '');

function buildUrl(path: string, query?: Record<string, string | number | boolean | null | undefined>) {
	const url = new URL(path.startsWith('/api') ? `${baseUrl}${path}` : `${baseUrl}/api${path}`);
	if (query) {
		for (const [key, value] of Object.entries(query)) {
			if (value !== undefined && value !== null && value !== '') {
				url.searchParams.set(key, String(value));
			}
		}
	}
	return url;
}

function errorMessage(body: unknown, fallback: string) {
	if (typeof body === 'string' && body.trim()) return body;
	if (!body || typeof body !== 'object') return fallback;

	const problem = body as Record<string, unknown>;
	if (problem.errors && typeof problem.errors === 'object') {
		const messages = Object.values(problem.errors as Record<string, unknown>)
			.flatMap((value) => Array.isArray(value) ? value : [value])
			.filter((value): value is string => typeof value === 'string' && value.trim().length > 0);
		if (messages.length > 0) return messages.join(' ');
	}

	const error = problem.error;
	if (typeof error === 'string' && error.trim()) return error;
	if (error && typeof error === 'object') {
		const nestedMessage = (error as Record<string, unknown>).message;
		if (typeof nestedMessage === 'string' && nestedMessage.trim()) return nestedMessage;
	}

	for (const key of ['detail', 'message', 'title']) {
		const value = problem[key];
		if (typeof value === 'string' && value.trim()) return value;
	}

	return fallback;
}

async function parseResponse<T>(response: Response): Promise<T> {
	const text = await response.text();
	let body: any = null;
	if (text) {
		try {
			body = JSON.parse(text);
		} catch {
			body = text;
		}
	}
	if (!response.ok) {
		const message = errorMessage(body, response.statusText || 'Request failed');
		if (response.status === 401) auth.clear();
		throw new ApiError(message, response.status, body);
	}
	return body as T;
}

async function request<T>(method: string, path: string, body?: unknown, query?: Record<string, string | number | boolean | null | undefined>) {
	const headers: Record<string, string> = { Accept: 'application/json' };
	const isFormData = typeof FormData !== 'undefined' && body instanceof FormData;
	if (body !== undefined && !isFormData) headers['Content-Type'] = 'application/json';
	if (auth.accessToken) headers.Authorization = `Bearer ${auth.accessToken}`;

	const response = await fetch(buildUrl(path, query), {
		method,
		headers,
		body: body === undefined ? undefined : isFormData ? body : JSON.stringify(body)
	});

	return parseResponse<T>(response);
}

function mediaUrl(path?: string | null) {
	if (!path) return null;
	if (/^https?:\/\//i.test(path)) return path;
	if (path.startsWith('/')) return `${baseUrl}${path}`;
	return `${baseUrl}/${path}`;
}

export const api = {
	baseUrl,
	mediaUrl,
	get: <T>(path: string, query?: Record<string, string | number | boolean | null | undefined>) => request<T>('GET', path, undefined, query),
	post: <T>(path: string, body?: unknown, query?: Record<string, string | number | boolean | null | undefined>) => request<T>('POST', path, body, query),
	put: <T>(path: string, body?: unknown, query?: Record<string, string | number | boolean | null | undefined>) => request<T>('PUT', path, body, query),
	patch: <T>(path: string, body?: unknown, query?: Record<string, string | number | boolean | null | undefined>) => request<T>('PATCH', path, body, query),
	upload: <T>(path: string, formData: FormData, method = 'PUT') => request<T>(method, path, formData),
	delete: <T>(path: string, query?: Record<string, string | number | boolean | null | undefined>) => request<T>('DELETE', path, undefined, query)
};
