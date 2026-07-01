<script lang="ts">
	import { browser } from '$app/environment';
	import { goto } from '$app/navigation';
	import { page } from '$app/state';
	import { onMount } from 'svelte';
	import { api } from '$lib/api/client';
	import { guest } from '$lib/state/guest.svelte';
	import { touristLocation } from '$lib/state/location.svelte';
	import type { QrScanResponse } from '$lib/types/api';
	let error = $state<string | null>(null), label = $state('Đang mở mã QR...');
	onMount(() => { void resolveScan(); });
	async function resolveScan() {
		const token = page.url.searchParams.get('token')?.trim();
		if (!token) { error = 'Đường dẫn QR không hợp lệ.'; return; }
		try {
			const detectedLanguage = guest.detectBrowserLanguage();
			const result = await api.post<QrScanResponse>('/qrcode/scan', {
				token, guestId: guest.guestId, sessionId: guest.guestId, language: detectedLanguage,
				referrer: browser ? document.referrer : null,
				metadata: { source: 'mobile_camera_scan', viewport: browser ? `${window.innerWidth}x${window.innerHeight}` : null }
			});
			label = result.label ?? 'Đã nhận mã QR';
			if (result.locationTrackingToken && result.locationExpiresAt) touristLocation.begin(result.locationTrackingToken, result.locationExpiresAt);
			await guest.track('qr_scan_redirect', { qrScanId: result.scanEventId, targetType: result.targetType, targetId: result.targetId });
			if (result.targetType === 'poi' && result.targetId) await goto(`/pois/${result.targetId}?autoplay=1&lang=${detectedLanguage}&qrScanId=${result.scanEventId ?? ''}`, { replaceState: true });
			else if (result.targetType === 'tour' && result.targetId) await goto(`/tours/${result.targetId}?lang=${detectedLanguage}`, { replaceState: true });
			else await goto('/', { replaceState: true });
		} catch (err) { error = err instanceof Error ? err.message : 'Không mở được mã QR.'; }
	}
</script>
<section class="scan-screen"><div class="scan-card"><span class="scan-loader"></span><h1>{label}</h1>{#if error}<p class="notice error">{error}</p><a class="button primary" href="/qr">Quét mã khác</a>{:else}<p class="muted">Đang chuyển đến nội dung thuyết minh phù hợp.</p>{/if}</div></section>
