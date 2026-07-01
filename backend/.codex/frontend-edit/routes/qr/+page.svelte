<script lang="ts">
	import { browser } from '$app/environment';
	import { goto } from '$app/navigation';
	import { api } from '$lib/api/client';
	import { guest } from '$lib/state/guest.svelte';
	import type { QrScanResponse } from '$lib/types/api';
	import QRCode from 'qrcode';
	import jsQR from 'jsqr';

	type DemoQr = {
		label: string;
		description: string;
		token: string;
		scanUrl: string;
		imageUrl: string;
	};

	const seeds = [
		{ label: 'POI: Phố ốc Vĩnh Khánh', description: 'Mở ngay điểm dừng nổi bật nhất của tuyến demo.', token: 'demo-poi-vinh-khanh' },
		{ label: 'Tour: Ăn vặt Quận 4', description: 'Đi thẳng vào tour đêm có nhiều điểm dừng nhất.', token: 'demo-tour-quan-4' },
		{ label: 'Shop: Chợ Xóm Chiếu', description: 'Đi đến shop/chợ đại diện cho khu Xóm Chiếu.', token: 'demo-shop-xom-chieu' }
	] as const;

	let token = $state('demo-poi-vinh-khanh');
	let result = $state<QrScanResponse | null>(null);
	let error = $state<string | null>(null);
	let decoding = $state(false);
	let demos = $state<DemoQr[]>([]);

	$effect(() => {
		if (!browser) return;
		void Promise.all(
			seeds.map(async (seed) => ({
				...seed,
				scanUrl: scanUrl(seed.token),
				imageUrl: await QRCode.toDataURL(scanUrl(seed.token), {
					margin: 1,
					width: 220,
					color: { dark: '#0f2e24', light: '#fffdf8' }
				})
			}))
		).then((items) => (demos = items));
	});

	function scanUrl(seedToken: string) {
		const origin = browser ? window.location.origin : 'http://localhost:5173';
		return `${origin}/qr/scan?token=${encodeURIComponent(seedToken)}`;
	}

	function extractToken(value: string) {
		const trimmed = value.trim();
		try {
			const url = new URL(trimmed, browser ? window.location.origin : 'http://localhost:5173');
			return url.searchParams.get('token')?.trim() || trimmed;
		} catch {
			return trimmed;
		}
	}

	async function scan(scannedToken = token) {
		error = null;
		try {
			result = await api.post<QrScanResponse>('/qrcode/scan', {
				token: extractToken(scannedToken),
				guestId: guest.guestId,
				sessionId: guest.guestId,
				language: guest.lang,
				referrer: browser ? document.referrer : null,
				metadata: {
					source: 'frontend_qr_page',
					viewport: browser ? `${window.innerWidth}x${window.innerHeight}` : null
				}
			});
			await guest.track('qr_scan_redirect', { qrScanId: result.scanEventId, targetType: result.targetType, targetId: result.targetId });
			if (result.targetType === 'poi' && result.targetId) await goto(`/pois/${result.targetId}?autoplay=1&qrScanId=${result.scanEventId ?? ''}`);
			else if (result.targetType === 'tour' && result.targetId) await goto(`/tours/${result.targetId}`);
			else if (result.targetType === 'shop' && result.targetId) await goto('/');
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không quét được QR.';
		}
	}

	async function decodeImage(event: Event) {
		const input = event.currentTarget as HTMLInputElement;
		const file = input.files?.[0];
		if (!file) return;
		decoding = true;
		error = null;
		try {
			const bitmap = await createImageBitmap(file);
			const canvas = document.createElement('canvas');
			canvas.width = bitmap.width;
			canvas.height = bitmap.height;
			const context = canvas.getContext('2d');
			if (!context) throw new Error('Không khởi tạo được canvas để đọc ảnh QR.');
			context.drawImage(bitmap, 0, 0);
			const image = context.getImageData(0, 0, canvas.width, canvas.height);
			const decoded = jsQR(image.data, image.width, image.height);
			if (!decoded?.data) throw new Error('Không nhận ra mã QR trong ảnh đã tải lên.');
			token = decoded.data.trim();
			await scan(token);
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không đọc được QR từ ảnh.';
		} finally {
			decoding = false;
			input.value = '';
		}
	}
</script>

<section class="hero">
	<h1>QR demo</h1>
	<p>Quét bằng cách chọn một QR mẫu thật, tải ảnh QR lên, hoặc nhập token thủ công nếu cần fallback.</p>
</section>

<section class="card">
	<h2 class="panel-title">QR mẫu</h2>
	<div class="qr-grid">
		{#each demos as demo}
			<article class="qr-card">
				<img class="qr-image" src={demo.imageUrl} alt={demo.label} />
				<h3>{demo.label}</h3>
				<p>{demo.description}</p>
				<p class="small muted break-link">{demo.scanUrl}</p>
				<div class="actions">
					<button class="primary" type="button" onclick={() => { token = demo.token; void scan(demo.token); }}>Mở ngay</button>
					<button class="secondary" type="button" onclick={() => (token = demo.scanUrl)}>Dùng link</button>
				</div>
			</article>
		{/each}
	</div>
</section>

<form class="card" onsubmit={(event) => { event.preventDefault(); void scan(); }} style="margin-top: 1rem;">
	<h2 class="panel-title">Đọc QR từ ảnh hoặc token</h2>
	<div class="form-grid">
		<label>
			Tải ảnh QR
			<input type="file" accept="image/*" onchange={(event) => void decodeImage(event)} />
		</label>
		<label>
			Link hoặc token thủ công
			<input bind:value={token} placeholder="http://localhost:5173/qr/scan?token=demo-poi-vinh-khanh" />
		</label>
	</div>
	<div class="actions" style="margin-top: .75rem;">
		<button class="primary" type="submit">Mở QR</button>
		{#if decoding}<span class="muted">Đang đọc ảnh QR...</span>{/if}
	</div>
	{#if error}<p class="error">{error}</p>{/if}
	{#if result}<p class="success">Đã đọc: {result.label} · {result.targetRoute}</p>{/if}
</form>
