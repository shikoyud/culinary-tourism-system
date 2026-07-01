<script lang="ts">
	import { onMount } from 'svelte';
	import { api } from '$lib/api/client';
	import StatusBadge from '$lib/components/StatusBadge.svelte';
	import type { CreatePoiRequest, PagedResponse, PoiDto, PoiHourRequest, QueueLocalizationResultDto, ShopDto, UpdatePoiRequest } from '$lib/types/api';
	import { ImageUp, Lock, Plus, RefreshCw, Trash2, Unlock } from '@lucide/svelte';

	type HourRow = PoiHourRequest & { enabled: boolean };
	const dayNames = ['Chủ nhật', 'Thứ hai', 'Thứ ba', 'Thứ tư', 'Thứ năm', 'Thứ sáu', 'Thứ bảy'];
	let { shops, onchanged } = $props<{ shops: ShopDto[]; onchanged: () => Promise<void> }>();
	let pois = $state<PoiDto[]>([]);
	let selectedId = $state('');
	let creating = $state(false);
	let createForm = $state(defaultCreate());
	let editForm = $state<UpdatePoiRequest>({});
	let createHours = $state<HourRow[]>(emptyHours());
	let editHours = $state<HourRow[]>(emptyHours());
	let newImage = $state<File | null>(null);
	let newImagePreview = $state<string | null>(null);
	let editImage = $state<File | null>(null);
	let editImagePreview = $state<string | null>(null);
	let working = $state(false);
	let message = $state<string | null>(null);
	let error = $state<string | null>(null);
	const selected = $derived(pois.find((poi) => poi.id === selectedId) ?? null);

	onMount(() => { void load(); });

	function defaultCreate(): CreatePoiRequest {
		return { shopId: shops[0]?.id ?? '', name: '', descriptionVi: '', latitude: 10.75821, longitude: 106.70534, radius: 60, zoneType: 0, isMain: false, activeTime: 30, isActive: true, hours: [] };
	}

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

	async function load(preferredId = selectedId) {
		try {
			const page = await api.get<PagedResponse<PoiDto>>('/pois/my', { pageSize: 100, lang: 'vi' });
			pois = page.items;
			if (preferredId) {
				const next = page.items.find((poi) => poi.id === preferredId);
				if (next) selectPoi(next, false);
			}
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không tải được POI.';
		}
	}

	function beginCreate() {
		creating = true;
		selectedId = '';
		createForm = defaultCreate();
		createForm.shopId ||= shops[0]?.id ?? '';
		createHours = emptyHours();
		clearPreview('new');
		message = null;
		error = null;
	}

	function selectPoi(poi: PoiDto, clearFeedback = true) {
		creating = false;
		selectedId = poi.id;
		editForm = {
			shopId: poi.shopId,
			name: poi.name,
			descriptionVi: poi.description ?? '',
			latitude: poi.latitude,
			longitude: poi.longitude,
			radius: poi.radius,
			orderIndex: poi.orderIndex,
			zoneType: poi.zoneType,
			isActive: poi.isActive,
			isMain: poi.isMain,
			activeTime: poi.activeTime
		};
		editHours = toEditor(poi.hours);
		clearPreview('edit');
		if (clearFeedback) { message = null; error = null; }
	}

	async function createPoi() {
		if (!createForm.shopId) { error = 'Hãy chọn cơ sở.'; return; }
		working = true;
		error = null;
		message = null;
		try {
			const created = await api.post<PoiDto>('/pois', { ...createForm, name: createForm.name.trim(), descriptionVi: createForm.descriptionVi.trim(), hours: hourPayload(createHours) });
			let imageFailed = false;
			if (newImage) { try { await uploadImage(created.id, newImage); } catch { imageFailed = true; } }
			message = imageFailed ? 'Đã tạo POI nhưng ảnh chưa tải được.' : 'Đã tạo POI, lịch mở cửa, QR và localization job.';
			creating = false;
			clearPreview('new');
			await load(created.id);
			await onchanged();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không tạo được POI.';
		} finally {
			working = false;
		}
	}

	async function savePoi() {
		if (!selectedId) return;
		working = true;
		error = null;
		try {
			await api.put(`/pois/${selectedId}`, editForm);
			await api.put(`/pois/${selectedId}/hours`, { hours: hourPayload(editHours) });
			if (editImage) await uploadImage(selectedId, editImage);
			message = 'Đã cập nhật POI, lịch mở cửa và nội dung liên quan.';
			await load(selectedId);
			await onchanged();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không cập nhật được POI.';
		} finally {
			working = false;
		}
	}

	async function stateAction(path: string, done: string, body?: unknown) {
		if (!selectedId) return;
		working = true;
		error = null;
		try {
			await api.patch(`/pois/${selectedId}/${path}`, body);
			message = done;
			await load(selectedId);
			await onchanged();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không đổi được trạng thái POI.';
		} finally {
			working = false;
		}
	}

	async function queueLocalization() {
		if (!selectedId) return;
		working = true;
		try {
			const result = await api.post<QueueLocalizationResultDto>(`/pois/${selectedId}/generate-localization`, { forceManualOverride: false });
			message = `Đã xếp hàng localization (${result.status}).`;
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không xếp hàng localization.';
		} finally {
			working = false;
		}
	}

	async function removeImage() {
		if (!selectedId || !confirm('Xóa ảnh POI hiện tại?')) return;
		working = true;
		try {
			await api.delete(`/pois/${selectedId}/image`);
			message = 'Đã xóa ảnh POI.';
			await load(selectedId);
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không xóa được ảnh.';
		} finally {
			working = false;
		}
	}

	async function deletePoi() {
		if (!selected || !confirm(`Xóa POI “${selected.name}”?`)) return;
		working = true;
		try {
			await api.delete(`/pois/${selected.id}`);
			selectedId = '';
			message = 'Đã xóa POI.';
			await load();
			await onchanged();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không xóa được POI.';
		} finally {
			working = false;
		}
	}

	function applyAll(rows: HourRow[]) {
		const source = rows.find((row) => row.enabled) ?? rows[1];
		for (const row of rows) { row.enabled = source.enabled; row.openTime = source.openTime; row.closeTime = source.closeTime; }
	}

	async function chooseImage(event: Event, target: 'new' | 'edit') {
		const input = event.currentTarget as HTMLInputElement;
		const source = input.files?.[0];
		if (!source) return;
		try {
			const file = await normalizeImage(source);
			const preview = URL.createObjectURL(file);
			clearPreview(target);
			if (target === 'new') { newImage = file; newImagePreview = preview; }
			else { editImage = file; editImagePreview = preview; }
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không đọc được ảnh.';
		}
		input.value = '';
	}

	async function normalizeImage(file: File): Promise<File> {
		if (!file.type.startsWith('image/')) throw new Error('Hãy chọn tệp hình ảnh.');
		let source: ImageBitmap | HTMLImageElement;
		let sourceUrl: string | null = null;
		try { source = await createImageBitmap(file); }
		catch { sourceUrl = URL.createObjectURL(file); source = new Image(); source.src = sourceUrl; await source.decode(); }
		const width = source instanceof HTMLImageElement ? source.naturalWidth : source.width;
		const height = source instanceof HTMLImageElement ? source.naturalHeight : source.height;
		const scale = Math.min(1, 1600 / Math.max(width, height));
		const canvas = document.createElement('canvas');
		canvas.width = Math.max(1, Math.round(width * scale));
		canvas.height = Math.max(1, Math.round(height * scale));
		const context = canvas.getContext('2d');
		if (!context) throw new Error('Trình duyệt không xử lý được ảnh.');
		context.drawImage(source, 0, 0, canvas.width, canvas.height);
		if (source instanceof ImageBitmap) source.close();
		if (sourceUrl) URL.revokeObjectURL(sourceUrl);
		const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.85));
		if (!blob || blob.size > 5 * 1024 * 1024) throw new Error('Ảnh sau xử lý phải nhỏ hơn 5 MB.');
		return new File([blob], `${file.name.replace(/\.[^.]+$/, '') || 'poi'}.jpg`, { type: 'image/jpeg' });
	}

	async function uploadImage(id: string, file: File) {
		const formData = new FormData();
		formData.append('file', file);
		return api.upload<PoiDto>(`/pois/${id}/image`, formData);
	}

	function clearPreview(target: 'new' | 'edit') {
		if (target === 'new') { if (newImagePreview) URL.revokeObjectURL(newImagePreview); newImagePreview = null; newImage = null; }
		else { if (editImagePreview) URL.revokeObjectURL(editImagePreview); editImagePreview = null; editImage = null; }
	}
</script>

<div class="manager-toolbar"><div><h2 class="panel-title">Danh mục POI</h2><p class="muted">Admin có thể tạo, chỉnh sửa, thay đổi trạng thái và xóa mọi POI.</p></div><button class="primary" onclick={beginCreate}><Plus size={17} /> Tạo POI</button></div>
{#if error}<div class="notice error">{error}</div>{/if}{#if message}<div class="notice success">{message}</div>{/if}

<div class="manager-layout poi-admin-layout">
	<section class="card manager-list">
		{#each pois as poi}
			<button class:active={selectedId === poi.id} class="manager-row-main manager-row-card" onclick={() => selectPoi(poi)}>
				<span class="manager-row-title"><strong>{poi.name}</strong><span class="compact-status"><StatusBadge value={poi.isActive} />{#if poi.isLocked}<StatusBadge value="locked" />{/if}{#if poi.isHidden}<StatusBadge value="hidden" />{/if}</span></span>
				<span class="muted small">{poi.shopName ?? 'Chưa gắn cơ sở'} · {poi.narrations.length} audio</span>
			</button>
		{/each}
		{#if pois.length === 0}<p class="muted">Chưa có POI nào.</p>{/if}
	</section>

	{#if creating}
		<form class="card manager-editor" onsubmit={(event) => { event.preventDefault(); void createPoi(); }}>
			<h3>Tạo POI mới</h3>
			<label>Cơ sở<select bind:value={createForm.shopId} required><option value="" disabled>Chọn cơ sở</option>{#each shops as shop}<option value={shop.id}>{shop.name}</option>{/each}</select></label>
			<label>Tên POI<input bind:value={createForm.name} required maxlength="300" /></label>
			<label>Mô tả tiếng Việt<textarea bind:value={createForm.descriptionVi} rows="5" required></textarea></label>
			<div class="grid two"><label>Vĩ độ<input bind:value={createForm.latitude} type="number" step="0.000001" min="-90" max="90" /></label><label>Kinh độ<input bind:value={createForm.longitude} type="number" step="0.000001" min="-180" max="180" /></label><label>Bán kính (m)<input bind:value={createForm.radius} type="number" min="0" /></label><label>Thời gian tham quan (phút)<input bind:value={createForm.activeTime} type="number" min="0" /></label><label>Loại POI<input bind:value={createForm.zoneType} type="number" /></label><label class="checkbox-row"><input bind:checked={createForm.isMain} type="checkbox" /> POI chính</label><label class="checkbox-row"><input bind:checked={createForm.isActive} type="checkbox" /> Kích hoạt ngay</label></div>
			<label class="image-picker">Ảnh bìa<input type="file" accept="image/jpeg,image/png,image/webp" onchange={(event) => void chooseImage(event, 'new')} />{#if newImagePreview}<img src={newImagePreview} alt="Xem trước ảnh POI" />{/if}</label>
			<div class="hours-editor"><div class="section-heading"><strong>Giờ mở cửa</strong><button class="secondary compact-button" type="button" onclick={() => applyAll(createHours)}>Áp dụng tất cả</button></div>{#each createHours as hour}<div class="hour-row"><label class="hour-toggle"><input bind:checked={hour.enabled} type="checkbox" /> {dayNames[hour.dayOfWeek]}</label><input bind:value={hour.openTime} aria-label={`Giờ mở ${dayNames[hour.dayOfWeek]}`} type="time" disabled={!hour.enabled} /><input bind:value={hour.closeTime} aria-label={`Giờ đóng ${dayNames[hour.dayOfWeek]}`} type="time" disabled={!hour.enabled} /></div>{/each}</div>
			<button class="primary" disabled={working || !createForm.shopId}>Tạo POI</button>
		</form>
	{:else if selected}
		<div class="grid manager-editor-stack">
			<form class="card manager-editor" onsubmit={(event) => { event.preventDefault(); void savePoi(); }}>
				<div class="section-heading"><div><h3>{selected.name}</h3><p class="muted small">{selected.id}</p></div><button class="icon-button danger-icon" type="button" title="Xóa POI" onclick={() => void deletePoi()}><Trash2 size={18} /></button></div>
				<label>Cơ sở<select bind:value={editForm.shopId}>{#each shops as shop}<option value={shop.id}>{shop.name}</option>{/each}</select></label>
				<label>Tên POI<input bind:value={editForm.name} required /></label><label>Mô tả tiếng Việt<textarea bind:value={editForm.descriptionVi} rows="5"></textarea></label>
				<div class="grid two"><label>Vĩ độ<input bind:value={editForm.latitude} type="number" step="0.000001" /></label><label>Kinh độ<input bind:value={editForm.longitude} type="number" step="0.000001" /></label><label>Bán kính (m)<input bind:value={editForm.radius} type="number" min="0" /></label><label>Thời gian tham quan<input bind:value={editForm.activeTime} type="number" min="0" /></label><label>Loại POI<input bind:value={editForm.zoneType} type="number" /></label><label class="checkbox-row"><input bind:checked={editForm.isMain} type="checkbox" /> POI chính</label></div>
				<div class="image-admin-row">{#if editImagePreview || selected.imageUrl}<img src={editImagePreview ?? api.mediaUrl(selected.imageUrl) ?? undefined} alt={selected.name} />{/if}<div class="actions"><label class="secondary upload-field"><ImageUp size={17} /> Chọn ảnh<input class="visually-hidden" type="file" accept="image/jpeg,image/png,image/webp" onchange={(event) => void chooseImage(event, 'edit')} /></label><button class="secondary" type="button" disabled={working || !selected.imageUrl} onclick={() => void removeImage()}>Xóa ảnh</button></div></div>
				<div class="hours-editor"><div class="section-heading"><strong>Giờ mở cửa</strong><button class="secondary compact-button" type="button" onclick={() => applyAll(editHours)}>Áp dụng tất cả</button></div>{#each editHours as hour}<div class="hour-row"><label class="hour-toggle"><input bind:checked={hour.enabled} type="checkbox" /> {dayNames[hour.dayOfWeek]}</label><input bind:value={hour.openTime} aria-label={`Giờ mở ${dayNames[hour.dayOfWeek]}`} type="time" disabled={!hour.enabled} /><input bind:value={hour.closeTime} aria-label={`Giờ đóng ${dayNames[hour.dayOfWeek]}`} type="time" disabled={!hour.enabled} /></div>{/each}</div>
				<button class="primary" disabled={working}>Lưu POI</button>
			</form>
			<section class="card manager-editor"><h3>Trạng thái và tác vụ</h3><div class="status-command-grid"><button class="secondary" disabled={working || selected.isActive} onclick={() => void stateAction('activate', 'Đã kích hoạt POI.')}>Kích hoạt</button><button class="secondary" disabled={working || !selected.isActive} onclick={() => void stateAction('deactivate', 'Đã tắt POI.')}>Vô hiệu hóa</button><button class="secondary" disabled={working || selected.isLocked} onclick={() => void stateAction('lock', 'Đã khóa POI.', { reason: 'Khóa bởi quản trị viên.' })}><Lock size={17} /> Khóa</button><button class="secondary" disabled={working || !selected.isLocked} onclick={() => void stateAction('unlock', 'Đã mở khóa POI.')}><Unlock size={17} /> Mở khóa</button><button class="secondary" disabled={working || selected.isHidden} onclick={() => void stateAction('hide', 'Đã ẩn POI.')}>Ẩn</button><button class="secondary" disabled={working || !selected.isHidden} onclick={() => void stateAction('show', 'Đã hiển thị POI.')}>Hiển thị</button><button class="secondary" disabled={working} onclick={() => void queueLocalization()}><RefreshCw size={17} /> Localization</button></div></section>
		</div>
	{:else}
		<section class="card empty-manager"><strong>Chọn một POI để quản lý</strong><span class="muted">Admin có thể chỉnh sửa đầy đủ nội dung, ảnh, giờ và trạng thái.</span></section>
	{/if}
</div>
