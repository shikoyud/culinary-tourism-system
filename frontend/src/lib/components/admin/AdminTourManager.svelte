<script lang="ts">
	import { onMount } from 'svelte';
	import { api } from '$lib/api/client';
	import type { CreateTourRequest, PagedResponse, PoiDto, TourDto, TourTranslationDto } from '$lib/types/api';
	import { ArrowDown, ArrowUp, Languages, Plus, Trash2, X } from '@lucide/svelte';

	let { onchanged } = $props<{ onchanged: () => Promise<void> }>();
	let tours = $state<TourDto[]>([]);
	let allPois = $state<PoiDto[]>([]);
	let selectedId = $state('');
	let creating = $state(false);
	let form = $state<CreateTourRequest>({ name: '', imageUrl: '', duration: 90 });
	let assignedPoiIds = $state<string[]>([]);
	let translations = $state<TourTranslationDto[]>([]);
	let translationLanguage = $state('vi');
	let translationName = $state('');
	let translationDescription = $state('');
	let working = $state(false);
	let message = $state<string | null>(null);
	let error = $state<string | null>(null);
	const selected = $derived(tours.find((tour) => tour.id === selectedId) ?? null);
	const assignedPois = $derived(assignedPoiIds.map((id) => allPois.find((poi) => poi.id === id)).filter((poi): poi is PoiDto => Boolean(poi)));

	onMount(() => { void load(); });

	async function load(preferredId = selectedId) {
		try {
			const [tourPage, poiPage] = await Promise.all([
				api.get<PagedResponse<TourDto>>('/tours', { pageSize: 100, lang: 'vi', includePois: true }),
				api.get<PagedResponse<PoiDto>>('/pois/my', { pageSize: 100, lang: 'vi' })
			]);
			tours = tourPage.items;
			allPois = poiPage.items;
			if (preferredId && tourPage.items.some((tour) => tour.id === preferredId)) await selectTour(preferredId, false);
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không tải được tour.';
		}
	}

	function newTour() {
		creating = true;
		selectedId = '';
		form = { name: '', imageUrl: '', duration: 90 };
		assignedPoiIds = [];
		translations = [];
		translationLanguage = 'vi';
		translationName = '';
		translationDescription = '';
		message = null;
		error = null;
	}

	async function selectTour(id: string, clearFeedback = true) {
		working = true;
		if (clearFeedback) { message = null; error = null; }
		try {
			const [detail, translationRows] = await Promise.all([
				api.get<TourDto>(`/tours/${id}`, { lang: 'vi' }),
				api.get<TourTranslationDto[]>(`/tours/${id}/translations`)
			]);
			selectedId = id;
			creating = false;
			form = { name: detail.name, imageUrl: detail.imageUrl ?? '', duration: detail.duration ?? 90 };
			assignedPoiIds = detail.pois.map((poi) => poi.id);
			translations = translationRows;
			loadTranslationDraft(translationLanguage, translationRows);
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không tải được chi tiết tour.';
		} finally {
			working = false;
		}
	}

	async function saveTour() {
		if (!form.name.trim()) return;
		working = true;
		error = null;
		try {
			const payload = { name: form.name.trim(), imageUrl: form.imageUrl?.trim() || null, duration: form.duration == null ? null : Number(form.duration) };
			if (creating) {
				const created = await api.post<TourDto>('/tours', payload);
				creating = false;
				selectedId = created.id;
				message = 'Đã tạo tour.';
			} else if (selectedId) {
				await api.put(`/tours/${selectedId}`, payload);
				message = 'Đã cập nhật tour.';
			}
			await load(selectedId);
			await onchanged();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không lưu được tour.';
		} finally {
			working = false;
		}
	}

	function togglePoi(id: string, checked: boolean) {
		assignedPoiIds = checked ? [...assignedPoiIds, id] : assignedPoiIds.filter((poiId) => poiId !== id);
	}

	function movePoi(index: number, offset: number) {
		const nextIndex = index + offset;
		if (nextIndex < 0 || nextIndex >= assignedPoiIds.length) return;
		const next = [...assignedPoiIds];
		[next[index], next[nextIndex]] = [next[nextIndex], next[index]];
		assignedPoiIds = next;
	}

	async function savePoiOrder() {
		if (!selectedId) return;
		working = true;
		error = null;
		try {
			await api.put(`/tours/${selectedId}/pois`, { pois: assignedPoiIds.map((poiId, orderIndex) => ({ poiId, orderIndex })) });
			message = 'Đã lưu danh sách và thứ tự POI.';
			await load(selectedId);
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không lưu được POI của tour.';
		} finally {
			working = false;
		}
	}

	function loadTranslationDraft(language = translationLanguage, rows = translations) {
		translationLanguage = language;
		const row = rows.find((item) => item.language === language);
		translationName = row?.name ?? '';
		translationDescription = row?.description ?? '';
	}

	async function saveTranslation() {
		if (!selectedId) return;
		working = true;
		error = null;
		try {
			await api.put(`/tours/${selectedId}/translations/${translationLanguage}`, { name: translationName.trim(), description: translationDescription.trim() });
			message = `Đã lưu bản dịch ${translationLanguage.toUpperCase()}.`;
			translations = await api.get<TourTranslationDto[]>(`/tours/${selectedId}/translations`);
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không lưu được bản dịch.';
		} finally {
			working = false;
		}
	}

	async function deleteTranslation() {
		if (!selectedId || !translations.some((item) => item.language === translationLanguage)) return;
		if (!confirm(`Xóa bản dịch ${translationLanguage.toUpperCase()}?`)) return;
		working = true;
		try {
			await api.delete(`/tours/${selectedId}/translations/${translationLanguage}`);
			translations = await api.get<TourTranslationDto[]>(`/tours/${selectedId}/translations`);
			loadTranslationDraft(translationLanguage, translations);
			message = 'Đã xóa bản dịch.';
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không xóa được bản dịch.';
		} finally {
			working = false;
		}
	}

	async function deleteTour() {
		if (!selected || !confirm(`Xóa tour “${selected.name}”?`)) return;
		working = true;
		try {
			await api.delete(`/tours/${selected.id}`);
			selectedId = '';
			message = 'Đã xóa tour.';
			await load();
			await onchanged();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không xóa được tour.';
		} finally {
			working = false;
		}
	}
</script>

<div class="manager-toolbar"><div><h2 class="panel-title">Quản lý tour</h2><p class="muted">Tạo tour, sắp xếp điểm dừng và quản lý bản dịch.</p></div><button class="primary" onclick={newTour}><Plus size={17} /> Tạo tour</button></div>
{#if error}<div class="notice error">{error}</div>{/if}{#if message}<div class="notice success">{message}</div>{/if}

<div class="manager-layout">
	<section class="card manager-list">
		{#each tours as tour}
			<button class:active={selectedId === tour.id} class="manager-row-main manager-row-card" onclick={() => void selectTour(tour.id)}>
				<strong>{tour.localizedName ?? tour.name}</strong><span class="muted small">{tour.poiCount} POI · {tour.duration ?? 0} phút</span>
			</button>
		{/each}
		{#if tours.length === 0}<p class="muted">Chưa có tour nào.</p>{/if}
	</section>

	{#if creating || selected}
		<div class="grid manager-editor-stack">
			<form class="card manager-editor" onsubmit={(event) => { event.preventDefault(); void saveTour(); }}>
				<div class="section-heading"><h3>{creating ? 'Tour mới' : 'Thông tin tour'}</h3>{#if !creating}<button class="icon-button danger-icon" type="button" title="Xóa tour" onclick={() => void deleteTour()}><Trash2 size={18} /></button>{:else}<button class="icon-button" type="button" title="Đóng" onclick={() => (creating = false)}><X size={18} /></button>{/if}</div>
				<label>Tên tour<input bind:value={form.name} required maxlength="300" /></label>
				<div class="grid two"><label>Thời lượng (phút)<input bind:value={form.duration} min="0" type="number" /></label><label>URL hình ảnh<input bind:value={form.imageUrl} type="url" /></label></div>
				<button class="primary" disabled={working}>{creating ? 'Tạo tour' : 'Lưu thông tin'}</button>
			</form>

			{#if selectedId}
				<section class="card manager-editor">
					<h3>Điểm dừng trong tour</h3>
					<div class="ordered-list">
						{#each assignedPois as poi, index}
							<div class="ordered-row"><span><strong>{index + 1}. {poi.name}</strong><small>{poi.shopName ?? 'Chưa gắn cơ sở'}</small></span><div class="icon-actions"><button class="icon-button" disabled={index === 0} title="Đưa lên" onclick={() => movePoi(index, -1)}><ArrowUp size={17} /></button><button class="icon-button" disabled={index === assignedPois.length - 1} title="Đưa xuống" onclick={() => movePoi(index, 1)}><ArrowDown size={17} /></button></div></div>
						{/each}
						{#if assignedPois.length === 0}<p class="muted">Tour chưa có điểm dừng.</p>{/if}
					</div>
					<details class="selection-panel"><summary>Chọn POI</summary><div class="selection-list">{#each allPois as poi}<label><input type="checkbox" checked={assignedPoiIds.includes(poi.id)} onchange={(event) => togglePoi(poi.id, (event.currentTarget as HTMLInputElement).checked)} /><span>{poi.name}<small>{poi.shopName ?? 'Chưa gắn cơ sở'}</small></span></label>{/each}</div></details>
					<button class="primary" disabled={working} onclick={() => void savePoiOrder()}>Lưu thứ tự POI</button>
				</section>

				<form class="card manager-editor" onsubmit={(event) => { event.preventDefault(); void saveTranslation(); }}>
					<div class="section-heading"><h3><Languages size={19} /> Bản dịch tour</h3><select bind:value={translationLanguage} onchange={() => loadTranslationDraft()} aria-label="Ngôn ngữ bản dịch"><option value="vi">VI</option><option value="en">EN</option><option value="ko">KO</option><option value="ja">JA</option><option value="fr">FR</option><option value="de">DE</option><option value="es">ES</option><option value="it">IT</option><option value="id">ID</option><option value="ru">RU</option><option value="ar">AR</option><option value="el">EL</option></select></div>
					<label>Tên hiển thị<input bind:value={translationName} /></label><label>Mô tả<textarea bind:value={translationDescription} rows="4"></textarea></label>
					<div class="actions"><button class="primary" disabled={working}>Lưu bản dịch</button><button class="secondary" type="button" disabled={working || !translations.some((item) => item.language === translationLanguage)} onclick={() => void deleteTranslation()}>Xóa bản dịch</button></div>
				</form>
			{/if}
		</div>
	{:else}
		<section class="card empty-manager"><strong>Chọn một tour để quản lý</strong><span class="muted">Bạn có thể thay đổi thứ tự POI và nội dung từng ngôn ngữ.</span></section>
	{/if}
</div>
