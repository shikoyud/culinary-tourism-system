<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { api } from '$lib/api/client';
	import { auth } from '$lib/state/auth.svelte';
	import StatusBadge from '$lib/components/StatusBadge.svelte';
	import { Copy, Download, ImageUp, Trash2 } from '@lucide/svelte';
	import QRCode from 'qrcode';
	import type { CreatePoiRequest, PagedResponse, PoiDto, PoiHourRequest, QueueLocalizationResultDto, ShopDto } from '$lib/types/api';

	type HourRow = PoiHourRequest & { enabled: boolean };
	const dayNames = ['Chủ nhật', 'Thứ hai', 'Thứ ba', 'Thứ tư', 'Thứ năm', 'Thứ sáu', 'Thứ bảy'];
	let shops = $state<ShopDto[]>([]), pois = $state<PoiDto[]>([]);
	let selectedShopId = $state(''), selectedPoiId = $state('');
	let newPoiName = $state(''), descriptionVi = $state(''), updateDescriptionVi = $state(''), manualNarrationText = $state('');
	let latitude = $state(10.75821), longitude = $state(106.70534);
	let createHours = $state<HourRow[]>(emptyHours()), editHours = $state<HourRow[]>(emptyHours());
	let newImageFile = $state<File | null>(null), newImagePreview = $state<string | null>(null);
	let replacementImageFile = $state<File | null>(null), replacementImagePreview = $state<string | null>(null);
	let qrImages = $state<Record<string, string>>({});
	let message = $state<string | null>(null), error = $state<string | null>(null), working = $state(false);
	const selectedPoi = $derived(pois.find((poi) => poi.id === selectedPoiId) ?? pois[0]);

	onMount(async () => {
		await auth.init();
		if (!auth.isVendor && !auth.isAdmin) { await goto('/login'); return; }
		await load();
	});

	function emptyHours(): HourRow[] {
		return dayNames.map((_, dayOfWeek) => ({ dayOfWeek, enabled: false, openTime: '08:00', closeTime: '22:00' }));
	}
	function toEditor(hours: PoiDto['hours']): HourRow[] {
		return emptyHours().map((row) => {
			const saved = hours?.find((hour) => hour.dayOfWeek === row.dayOfWeek);
			return saved ? { dayOfWeek: row.dayOfWeek, enabled: true, openTime: saved.openTime.slice(0, 5), closeTime: saved.closeTime.slice(0, 5) } : row;
		});
	}
	function hourPayload(rows: HourRow[]): PoiHourRequest[] {
		return rows.filter((row) => row.enabled).map(({ dayOfWeek, openTime, closeTime }) => ({ dayOfWeek, openTime, closeTime }));
	}
	function selectPoi(poi: PoiDto) {
		selectedPoiId = poi.id; updateDescriptionVi = poi.description ?? ''; editHours = toEditor(poi.hours);
		replacementImageFile = null;
		if (replacementImagePreview) URL.revokeObjectURL(replacementImagePreview);
		replacementImagePreview = null;
	}
	async function load(preferredPoiId = selectedPoiId) {
		try {
			const [shopPage, poiPage] = await Promise.all([api.get<PagedResponse<ShopDto>>('/shops/my', { pageSize: 50 }), api.get<PagedResponse<PoiDto>>('/pois/my', { pageSize: 50 })]);
			shops = shopPage.items; pois = poiPage.items; selectedShopId ||= shops[0]?.id || '';
			const next = pois.find((poi) => poi.id === preferredPoiId) ?? pois[0]; if (next) selectPoi(next);
			await renderQrImages();
		} catch (err) { error = err instanceof Error ? err.message : 'Không tải được khu vực đối tác.'; }
	}
	async function createPoi() {
		if (!selectedShopId) { error = 'Tài khoản này chưa được gán cơ sở nào, nên chưa thể tạo POI.'; return; }
		working = true; error = null; message = null;
		try {
			const payload: CreatePoiRequest = { shopId: selectedShopId, name: newPoiName, descriptionVi, latitude, longitude, radius: 60, zoneType: 0, isMain: false, hours: hourPayload(createHours) };
			const created = await api.post<PoiDto>('/pois', payload);
			let imageFailed = false;
			if (newImageFile) { try { await uploadImage(created.id, newImageFile); } catch { imageFailed = true; } }
			message = imageFailed ? 'Đã tạo POI và QR, nhưng tải ảnh thất bại. Hãy tải lại ảnh bên dưới.' : 'Đã tạo POI, lịch mở cửa, QR và hàng đợi thuyết minh.';
			newPoiName = ''; descriptionVi = ''; createHours = emptyHours(); clearNewImage(); await load(created.id);
		} catch (err) { error = err instanceof Error ? err.message : 'Không tạo được POI.'; } finally { working = false; }
	}
	async function updateDescription() {
		if (!selectedPoiId) return; working = true; error = null;
		try { await api.put(`/pois/${selectedPoiId}`, { descriptionVi: updateDescriptionVi }); message = 'Đã cập nhật mô tả và xếp hàng tạo lại thuyết minh.'; await load(selectedPoiId); }
		catch (err) { error = err instanceof Error ? err.message : 'Không cập nhật mô tả.'; } finally { working = false; }
	}
	async function saveHours() {
		if (!selectedPoiId) return; working = true; error = null;
		try { await api.put(`/pois/${selectedPoiId}/hours`, { hours: hourPayload(editHours) }); message = 'Đã cập nhật lịch mở cửa.'; await load(selectedPoiId); }
		catch (err) { error = err instanceof Error ? err.message : 'Không cập nhật lịch mở cửa.'; } finally { working = false; }
	}
	async function queueLocalization() {
		if (!selectedPoiId) return; working = true;
		try { const result = await api.post<QueueLocalizationResultDto>(`/pois/${selectedPoiId}/generate-localization`, { forceManualOverride: true }); message = `Đã xếp hàng tạo thuyết minh (${result.status}).`; await load(selectedPoiId); }
		catch (err) { error = err instanceof Error ? err.message : 'Không xếp hàng tạo thuyết minh.'; } finally { working = false; }
	}
	async function submitManualNarration() {
		if (!selectedPoiId) return; working = true;
		try { await api.post(`/pois/${selectedPoiId}/audio`, { language: 'vi', text: manualNarrationText, voiceId: 'M1' }); manualNarrationText = ''; message = 'Đã gửi thuyết minh thủ công.'; await load(selectedPoiId); }
		catch (err) { error = err instanceof Error ? err.message : 'Không gửi được thuyết minh.'; } finally { working = false; }
	}
	async function selectImage(event: Event, target: 'new' | 'replacement') {
		const input = event.currentTarget as HTMLInputElement, source = input.files?.[0]; if (!source) return;
		try {
			const file = await normalizeImage(source), preview = URL.createObjectURL(file);
			if (target === 'new') { if (newImagePreview) URL.revokeObjectURL(newImagePreview); newImageFile = file; newImagePreview = preview; }
			else { if (replacementImagePreview) URL.revokeObjectURL(replacementImagePreview); replacementImageFile = file; replacementImagePreview = preview; }
		} catch (err) { error = err instanceof Error ? err.message : 'Không đọc được ảnh.'; }
		input.value = '';
	}
	async function normalizeImage(file: File): Promise<File> {
		if (!file.type.startsWith('image/')) throw new Error('Hãy chọn một tệp hình ảnh.');
		let source: ImageBitmap | HTMLImageElement;
		let sourceUrl: string | null = null;
		try { source = await createImageBitmap(file); }
		catch { sourceUrl = URL.createObjectURL(file); source = new Image(); source.src = sourceUrl; await source.decode(); }
		const width = source instanceof HTMLImageElement ? source.naturalWidth : source.width;
		const height = source instanceof HTMLImageElement ? source.naturalHeight : source.height;
		const scale = Math.min(1, 1600 / Math.max(width, height));
		const canvas = document.createElement('canvas'); canvas.width = Math.max(1, Math.round(width * scale)); canvas.height = Math.max(1, Math.round(height * scale));
		const context = canvas.getContext('2d'); if (!context) throw new Error('Trình duyệt không thể xử lý ảnh này.');
		context.drawImage(source, 0, 0, canvas.width, canvas.height);
		if (source instanceof ImageBitmap) source.close();
		if (sourceUrl) URL.revokeObjectURL(sourceUrl);
		const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.85));
		if (!blob || blob.size > 5 * 1024 * 1024) throw new Error('Ảnh sau xử lý phải nhỏ hơn 5 MB.');
		return new File([blob], `${file.name.replace(/\.[^.]+$/, '') || 'poi'}.jpg`, { type: 'image/jpeg' });
	}
	async function uploadImage(poiId: string, file: File) { const data = new FormData(); data.append('file', file); return api.upload<PoiDto>(`/pois/${poiId}/image`, data); }
	async function replaceImage() {
		if (!selectedPoiId || !replacementImageFile) return; working = true;
		try { await uploadImage(selectedPoiId, replacementImageFile); message = 'Đã cập nhật ảnh POI.'; await load(selectedPoiId); }
		catch (err) { error = err instanceof Error ? err.message : 'Không tải được ảnh.'; } finally { working = false; }
	}
	async function removeImage() {
		if (!selectedPoiId) return; working = true;
		try { await api.delete(`/pois/${selectedPoiId}/image`); message = 'Đã xóa ảnh POI.'; await load(selectedPoiId); }
		catch (err) { error = err instanceof Error ? err.message : 'Không xóa được ảnh.'; } finally { working = false; }
	}
	function clearNewImage() { if (newImagePreview) URL.revokeObjectURL(newImagePreview); newImagePreview = null; newImageFile = null; }
	function applyAll(rows: HourRow[]) { const source = rows.find((row) => row.enabled) ?? rows[1]; for (const row of rows) { row.enabled = source.enabled; row.openTime = source.openTime; row.closeTime = source.closeTime; } }
	function qrUrl(poi: PoiDto) { return poi.qrCode?.scanPath ? `${window.location.origin}${poi.qrCode.scanPath}` : poi.qrCode?.scanUrl ?? null; }
	async function renderQrImages() { const entries = await Promise.all(pois.filter(qrUrl).map(async (poi) => [poi.id, await QRCode.toDataURL(qrUrl(poi)!, { width: 260, margin: 1 })] as const)); qrImages = Object.fromEntries(entries); }
	async function copyQr(poi: PoiDto) { const url = qrUrl(poi); if (url) await navigator.clipboard.writeText(url); message = 'Đã sao chép liên kết QR.'; }
	function downloadQr(poi: PoiDto) { const href = qrImages[poi.id]; if (!href) return; const link = document.createElement('a'); link.href = href; link.download = `qr-${poi.id}.png`; link.click(); }
</script>

<section class="page-header workspace-header"><div><span class="eyebrow">Khu vực đối tác</span><h1>Quản lý nội dung</h1><p>Cập nhật địa điểm, giờ hoạt động, hình ảnh và thuyết minh.</p></div></section>
{#if error}<div class="notice error">{error}</div>{/if}{#if message}<div class="notice success">{message}</div>{/if}

<div class="grid two vendor-layout">
	<section class="grid">
		<div class="card"><h2 class="panel-title">Cơ sở của tôi</h2><div class="list">{#each shops as shop}<article class="item"><header><h3>{shop.name}</h3><span class="badge">{shop.poiCount} POI</span></header><p>{shop.address}</p><p>{shop.phoneNumber}</p></article>{/each}</div></div>
		<div class="card">
			<h2 class="panel-title">POI của tôi</h2>
			<div class="mobile-card-list">
				{#each pois as poi}
					<button type="button" class="item selectable poi-manage-row" class:active={selectedPoiId === poi.id} onclick={() => selectPoi(poi)}>
						{#if poi.imageUrl}<img src={api.mediaUrl(poi.imageUrl) ?? undefined} alt="" />{/if}
						<div><header><h3>{poi.name}</h3><StatusBadge value={poi.isActive} /></header><p>{poi.shopName}</p><p class="small muted">{poi.description ?? 'Chưa có mô tả.'}</p><div class="actions compact-status"><span class="badge">{poi.hours?.length ?? 0} ngày</span><span class="badge">{poi.narrations?.length ?? 0} audio</span><StatusBadge value={poi.qrCode?.isActive ? 'QR active' : 'QR inactive'} /></div></div>
					</button>
				{/each}
				{#if pois.length === 0}<p class="muted">Bạn chưa tạo POI nào.</p>{/if}
			</div>
		</div>
	</section>

	<aside class="grid sticky-tools">
		<form class="card" onsubmit={(event) => { event.preventDefault(); void createPoi(); }}>
			<h2 class="panel-title">Tạo POI mới</h2>
			<label>Cơ sở<select bind:value={selectedShopId}>{#each shops as shop}<option value={shop.id}>{shop.name}</option>{/each}</select></label>
			<label>Tên POI<input bind:value={newPoiName} required /></label>
			<label>Mô tả tiếng Việt<textarea bind:value={descriptionVi} required></textarea></label>
			<label class="image-picker">Ảnh bìa<input type="file" accept="image/*" onchange={(event) => void selectImage(event, 'new')} />{#if newImagePreview}<img src={newImagePreview} alt="Xem trước ảnh" />{/if}</label>
			<div class="form-grid"><label>Vĩ độ<input type="number" step="0.000001" bind:value={latitude} /></label><label>Kinh độ<input type="number" step="0.000001" bind:value={longitude} /></label></div>
			<div class="hours-editor"><div class="section-heading"><strong>Giờ mở cửa</strong><button class="secondary compact-button" type="button" onclick={() => applyAll(createHours)}>Áp dụng tất cả</button></div>{#each createHours as hour}<div class="hour-row"><label class="hour-toggle"><input type="checkbox" bind:checked={hour.enabled} /> {dayNames[hour.dayOfWeek]}</label><input aria-label={`Mở ${dayNames[hour.dayOfWeek]}`} type="time" bind:value={hour.openTime} disabled={!hour.enabled} /><input aria-label={`Đóng ${dayNames[hour.dayOfWeek]}`} type="time" bind:value={hour.closeTime} disabled={!hour.enabled} /></div>{/each}</div>
			<button class="primary full-width" disabled={working || !selectedShopId}>Tạo POI</button>
		</form>

		{#if selectedPoi}
			<section class="card qr-manage-card"><h2 class="panel-title">QR của {selectedPoi.name}</h2>{#if qrImages[selectedPoi.id]}<img class="qr-image" src={qrImages[selectedPoi.id]} alt={`QR ${selectedPoi.name}`} /><StatusBadge value={selectedPoi.qrCode?.isActive ? 'active' : 'pending'} /><div class="actions"><button class="secondary" type="button" onclick={() => void copyQr(selectedPoi)}><Copy size={17} /> Sao chép</button><button class="secondary" type="button" onclick={() => downloadQr(selectedPoi)}><Download size={17} /> Tải PNG</button></div>{/if}</section>

			<section class="card"><h2 class="panel-title">Ảnh POI</h2>{#if replacementImagePreview || selectedPoi.imageUrl}<img class="media" src={replacementImagePreview ?? api.mediaUrl(selectedPoi.imageUrl) ?? undefined} alt={selectedPoi.name} />{/if}<label class="secondary upload-field"><ImageUp size={18} /> Chọn ảnh<input class="visually-hidden" type="file" accept="image/*" onchange={(event) => void selectImage(event, 'replacement')} /></label><div class="actions"><button class="primary" type="button" disabled={working || !replacementImageFile} onclick={() => void replaceImage()}>Lưu ảnh</button><button class="danger" type="button" disabled={working || !selectedPoi.imageUrl} onclick={() => void removeImage()}><Trash2 size={17} /> Xóa</button></div></section>

			<form class="card" onsubmit={(event) => { event.preventDefault(); void saveHours(); }}><div class="section-heading"><h2 class="panel-title">Lịch mở cửa</h2><button class="secondary compact-button" type="button" onclick={() => applyAll(editHours)}>Áp dụng tất cả</button></div><div class="hours-editor">{#each editHours as hour}<div class="hour-row"><label class="hour-toggle"><input type="checkbox" bind:checked={hour.enabled} /> {dayNames[hour.dayOfWeek]}</label><input aria-label={`Mở ${dayNames[hour.dayOfWeek]}`} type="time" bind:value={hour.openTime} disabled={!hour.enabled} /><input aria-label={`Đóng ${dayNames[hour.dayOfWeek]}`} type="time" bind:value={hour.closeTime} disabled={!hour.enabled} /></div>{/each}</div><button class="primary full-width" disabled={working}>Lưu lịch</button></form>

			<form class="card" onsubmit={(event) => { event.preventDefault(); void updateDescription(); }}><h2 class="panel-title">Nguồn thuyết minh</h2><label>Mô tả tiếng Việt<textarea bind:value={updateDescriptionVi}></textarea></label><div class="actions"><button class="primary" disabled={working}>Lưu & tạo lại</button><button class="secondary" type="button" disabled={working} onclick={() => void queueLocalization()}>Tạo thuyết minh</button></div></form>

			<form class="card" onsubmit={(event) => { event.preventDefault(); void submitManualNarration(); }}><h2 class="panel-title">Thuyết minh thủ công</h2><label>Nội dung<textarea bind:value={manualNarrationText}></textarea></label><button class="secondary full-width" disabled={working || !manualNarrationText.trim()}>Gửi để duyệt</button></form>
		{/if}
	</aside>
</div>
