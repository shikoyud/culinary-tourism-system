<script lang="ts">
	import { browser } from '$app/environment';
	import { goto } from '$app/navigation';
	import { onDestroy, onMount, tick } from 'svelte';
	import { api } from '$lib/api/client';
	import { guest } from '$lib/state/guest.svelte';
	import { touristLocation } from '$lib/state/location.svelte';
	import { Camera, ImageUp, Keyboard, ScanLine, ShieldAlert } from '@lucide/svelte';
	import type { QrScanResponse } from '$lib/types/api';
	import jsQR from 'jsqr';

	type BarcodeDetectionResultLike = { rawValue?: string | null };
	type BarcodeDetectorLike = {
		detect(source: ImageBitmapSource): Promise<BarcodeDetectionResultLike[]>;
	};
	type BarcodeDetectorConstructor = new (options?: { formats?: string[] }) => BarcodeDetectorLike;

	let token = $state('');
	let error = $state<string | null>(null);
	let cameraMessage = $state<string | null>(null);
	let decoding = $state(false);
	let secureCameraContext = $state(false);
	let cameraSupported = $state(false);
	let cameraState = $state<'idle' | 'starting' | 'live' | 'blocked' | 'unsupported'>('idle');
	let videoElement = $state<HTMLVideoElement | null>(null);
	let canvasElement = $state<HTMLCanvasElement | null>(null);

	let stream: MediaStream | null = null;
	let loopHandle: number | null = null;
	let detector: BarcodeDetectorLike | null = null;
	let scanLocked = false;
	let lastDetectedToken = '';
	let lastDetectedAt = 0;
	let destroyed = false;

	function extractToken(value: string) {
		const trimmed = value.trim();
		try {
			const url = new URL(trimmed, browser ? window.location.origin : 'http://localhost:5173');
			return url.searchParams.get('token')?.trim() || trimmed;
		} catch {
			return trimmed;
		}
	}

	function isSecureCameraOrigin() {
		if (!browser) return false;
		return window.isSecureContext || ['localhost', '127.0.0.1'].includes(window.location.hostname);
	}

	function getBarcodeDetectorConstructor(): BarcodeDetectorConstructor | null {
		const candidate = (globalThis as { BarcodeDetector?: BarcodeDetectorConstructor }).BarcodeDetector;
		return typeof candidate === 'function' ? candidate : null;
	}

	onMount(() => {
		secureCameraContext = isSecureCameraOrigin();
		cameraSupported = browser && typeof navigator.mediaDevices?.getUserMedia === 'function';

		if (!cameraSupported) {
			cameraState = 'unsupported';
			cameraMessage = 'Trình duyệt này không hỗ trợ camera trực tiếp.';
		} else if (!secureCameraContext) {
			cameraState = 'unsupported';
			cameraMessage = 'Camera trong trình duyệt cần HTTPS hoặc localhost. Bạn vẫn có thể chụp ảnh mã QR hoặc nhập mã.';
		} else {
			void startCamera();
		}
	});

	onDestroy(() => {
		destroyed = true;
		stopCamera();
	});

	async function startCamera() {
		if (!browser || !secureCameraContext || !cameraSupported) return;
		stopCamera(false);
		cameraState = 'starting';
		cameraMessage = null;
		scanLocked = false;

		try {
			await tick();
			const nextStream = await navigator.mediaDevices.getUserMedia({
				video: {
					facingMode: { ideal: 'environment' },
					width: { ideal: 1280 },
					height: { ideal: 720 }
				},
				audio: false
			});
			if (destroyed) {
				nextStream.getTracks().forEach((track) => track.stop());
				return;
			}

			stream = nextStream;
			await tick();
			const video = videoElement;
			if (!video) throw new Error('Không khởi tạo được vùng xem camera.');
			video.muted = true;
			video.autoplay = true;
			video.playsInline = true;
			video.setAttribute('playsinline', 'true');
			video.srcObject = nextStream;
			await video.play();

			const BarcodeDetectorCtor = getBarcodeDetectorConstructor();
			detector = BarcodeDetectorCtor ? new BarcodeDetectorCtor({ formats: ['qr_code'] }) : null;
			cameraState = 'live';
			cameraMessage = detector
				? 'Đưa mã QR vào khung để quét tự động.'
				: 'Đang quét liên tục bằng chế độ tương thích.';
			scheduleNextFrame();
		} catch (err) {
			stopCamera();
			cameraState = 'blocked';
			cameraMessage = err instanceof Error ? err.message : 'Không thể truy cập camera.';
		}
	}

	function stopCamera(updateState = true) {
		if (loopHandle !== null) {
			window.clearTimeout(loopHandle);
			loopHandle = null;
		}

		if (videoElement) {
			videoElement.pause();
			videoElement.srcObject = null;
		}

		stream?.getTracks().forEach((track) => track.stop());
		stream = null;
		detector = null;

		if (updateState && (cameraState === 'live' || cameraState === 'starting')) {
			cameraState = 'idle';
		}
	}

	function scheduleNextFrame() {
		if (!browser) return;
		if (loopHandle !== null) window.clearTimeout(loopHandle);
		loopHandle = window.setTimeout(() => void scanFrame(), detector ? 220 : 320);
	}

	async function scanFrame() {
		if (cameraState !== 'live' || !videoElement || !canvasElement || decoding || scanLocked) {
			if (cameraState === 'live') scheduleNextFrame();
			return;
		}

		try {
			const detected = detector ? await detectWithBarcodeDetector() : detectWithJsQr();
			if (!detected) {
				scheduleNextFrame();
				return;
			}

			const normalizedToken = extractToken(detected);
			const now = Date.now();
			if (!normalizedToken || (normalizedToken === lastDetectedToken && now - lastDetectedAt < 2500)) {
				scheduleNextFrame();
				return;
			}

			lastDetectedToken = normalizedToken;
			lastDetectedAt = now;
			scanLocked = true;
			stopCamera();
			await scan(normalizedToken, detector ? 'live_barcode_detector' : 'live_jsqr');
		} catch (err) {
			cameraMessage = err instanceof Error ? err.message : 'Quét QR thất bại.';
			if (!scanLocked) scheduleNextFrame();
		}
	}

	async function detectWithBarcodeDetector() {
		if (!detector || !videoElement) return null;
		const results = await detector.detect(videoElement);
		return results.find((item) => item.rawValue?.trim())?.rawValue?.trim() ?? null;
	}

	function detectWithJsQr() {
		if (!videoElement || !canvasElement) return null;
		const width = videoElement.videoWidth;
		const height = videoElement.videoHeight;
		if (!width || !height) return null;

		canvasElement.width = width;
		canvasElement.height = height;
		const context = canvasElement.getContext('2d', { willReadFrequently: true });
		if (!context) return null;

		context.drawImage(videoElement, 0, 0, width, height);
		const image = context.getImageData(0, 0, width, height);
		const decoded = jsQR(image.data, image.width, image.height);
		return decoded?.data?.trim() ?? null;
	}

	async function scan(scannedToken = token, source = 'manual_entry') {
		if (!scannedToken.trim() || decoding) return;
		decoding = true;
		error = null;

		try {
			const detectedLanguage = guest.detectBrowserLanguage();
			const result = await api.post<QrScanResponse>('/qrcode/scan', {
				token: extractToken(scannedToken),
				guestId: guest.guestId,
				sessionId: guest.guestId,
				language: detectedLanguage,
				referrer: browser ? document.referrer : null,
				metadata: {
					source,
					viewport: browser ? `${window.innerWidth}x${window.innerHeight}` : null
				}
			});

			if (result.locationTrackingToken && result.locationExpiresAt) {
				touristLocation.begin(result.locationTrackingToken, result.locationExpiresAt);
			}

			await guest.track('qr_scan_redirect', {
				qrScanId: result.scanEventId,
				targetType: result.targetType,
				targetId: result.targetId
			});

			if (result.targetType === 'poi' && result.targetId) {
				await goto(`/pois/${result.targetId}?autoplay=1&lang=${detectedLanguage}&qrScanId=${result.scanEventId ?? ''}`);
			} else if (result.targetType === 'tour' && result.targetId) {
				await goto(`/tours/${result.targetId}?lang=${detectedLanguage}`);
			} else {
				await goto('/');
			}
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không thể mở mã QR.';
			scanLocked = false;
			if (secureCameraContext && cameraSupported) {
				await startCamera();
			}
		} finally {
			decoding = false;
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
			if (!context) throw new Error('Không thể đọc hình ảnh.');

			context.drawImage(bitmap, 0, 0);
			const image = context.getImageData(0, 0, canvas.width, canvas.height);
			const decoded = jsQR(image.data, image.width, image.height);
			if (!decoded?.data) throw new Error('Không tìm thấy mã QR trong ảnh.');
			await scan(decoded.data, 'image_upload');
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không đọc được mã QR.';
		} finally {
			decoding = false;
			input.value = '';
		}
	}
</script>

<section class="page-header qr-header">
	<div>
		<span class="eyebrow">Truy cập nhanh</span>
		<h1>Quét mã QR</h1>
		<p>Mở nội dung thuyết minh tại điểm tham quan bằng camera điện thoại hoặc trình duyệt.</p>
	</div>
</section>

<div class="scan-workspace">
	<section class="camera-panel">
		<div class="camera-preview-shell">
			<video bind:this={videoElement} class="camera-preview" class:camera-preview-hidden={cameraState !== 'live' && cameraState !== 'starting'} autoplay muted playsinline></video>
			{#if cameraState === 'live' || cameraState === 'starting'}
				<div class="camera-overlay" aria-hidden="true"><span></span></div>
			{:else}
				<div class="camera-action">
					<span class="camera-icon">
						{#if secureCameraContext && cameraSupported}
							<Camera size={32} />
						{:else}
							<ShieldAlert size={32} />
						{/if}
					</span>
					<strong>
						{#if cameraState === 'blocked'}
							Camera chưa sẵn sàng
						{:else if !secureCameraContext}
							Cần kết nối bảo mật
						{:else if !cameraSupported}
							Trình duyệt không hỗ trợ camera
						{:else}
							Quét trực tiếp bằng camera
						{/if}
					</strong>
					<span>{cameraMessage ?? 'Bạn vẫn có thể quét từ ảnh hoặc nhập mã truy cập.'}</span>
				</div>
			{/if}
			<canvas bind:this={canvasElement} class="visually-hidden"></canvas>
		</div>

		<div class="camera-toolbar">
			<div class="camera-status">
				<ScanLine size={18} />
				<span>{cameraMessage ?? 'Đưa mã QR vào khung để quét.'}</span>
			</div>
			{#if secureCameraContext && cameraSupported}
				<button class="secondary" type="button" disabled={decoding} onclick={() => void (cameraState === 'live' ? stopCamera() : startCamera())}>
					{cameraState === 'live' ? 'Dừng camera' : 'Mở camera'}
				</button>
			{/if}
		</div>

		<label class="secondary upload-field">
			<ImageUp size={18} />
			<span>{decoding ? 'Đang nhận diện ảnh...' : 'Quét từ ảnh QR'}</span>
			<input class="visually-hidden" type="file" accept="image/*" capture="environment" onchange={(event) => void decodeImage(event)} disabled={decoding} />
		</label>
	</section>

	<form class="code-entry" onsubmit={(event) => { event.preventDefault(); void scan(); }}>
		<div class="code-entry-title">
			<Keyboard size={22} />
			<div>
				<h2>Nhập mã truy cập</h2>
				<p>Dùng khi camera không khả dụng hoặc mã đã được gửi dưới dạng liên kết.</p>
			</div>
		</div>
		<label>
			Mã hoặc đường dẫn
			<input bind:value={token} autocomplete="off" placeholder="Nhập mã tại đây" />
		</label>
		<button class="primary full-width" type="submit" disabled={!token.trim() || decoding}>Mở nội dung</button>
	</form>
</div>

{#if error}
	<div class="notice error"><ImageUp size={18} /> {error}</div>
{/if}
