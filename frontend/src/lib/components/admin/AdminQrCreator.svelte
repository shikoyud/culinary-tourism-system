<script lang="ts">
	import { onMount } from 'svelte';
	import { api } from '$lib/api/client';
	import type { CreateQrCodeRequest, PagedResponse, QrCodeDto, ShopDto, TourDto } from '$lib/types/api';
	import { Plus, QrCode } from '@lucide/svelte';

	let { shops, qrs, onchanged } = $props<{ shops: ShopDto[]; qrs: QrCodeDto[]; onchanged: () => Promise<void> }>();
	let tours = $state<TourDto[]>([]);
	let targetType = $state<'shop' | 'tour'>('shop');
	let targetId = $state('');
	let label = $state('');
	let expiresAt = $state('');
	let maxUses = $state<number | null>(null);
	let working = $state(false);
	let message = $state<string | null>(null);
	let error = $state<string | null>(null);
	const options = $derived(targetType === 'shop' ? shops.map((item: ShopDto) => ({ id: item.id, name: item.name })) : tours.map((item: TourDto) => ({ id: item.id, name: item.localizedName ?? item.name })));
	const availableOptions = $derived(options.filter((item: { id: string; name: string }) => !qrs.some((qr: QrCodeDto) => qr.targetType === targetType && qr.targetId === item.id)));

	onMount(async () => {
		try {
			const page = await api.get<PagedResponse<TourDto>>('/tours', { pageSize: 100, lang: 'vi' });
			tours = page.items;
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không tải được danh sách tour.';
		}
	});

	function changeType() {
		targetId = '';
		label = '';
	}

	function chooseTarget() {
		const target = options.find((item: { id: string; name: string }) => item.id === targetId);
		if (target && !label.trim()) label = target.name;
	}

	async function createQr() {
		if (!targetId) return;
		working = true;
		message = null;
		error = null;
		try {
			const payload: CreateQrCodeRequest = {
				targetType,
				targetId,
				label: label.trim() || null,
				expiresAt: expiresAt ? new Date(expiresAt).toISOString() : null,
				maxUses: maxUses && maxUses > 0 ? Number(maxUses) : null
			};
			await api.post<QrCodeDto>('/qrcode', payload);
			message = 'Đã tạo QR.';
			targetId = '';
			label = '';
			expiresAt = '';
			maxUses = null;
			await onchanged();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không tạo được QR.';
		} finally {
			working = false;
		}
	}
</script>

<form class="card qr-create-form" onsubmit={(event) => { event.preventDefault(); void createQr(); }}>
	<div class="qr-create-heading"><span class="feature-icon"><QrCode size={22} /></span><div><h2 class="panel-title">Tạo QR cho cơ sở hoặc tour</h2><p class="muted">POI đã nhận QR chuẩn tự động khi được tạo.</p></div></div>
	{#if error}<div class="notice error">{error}</div>{/if}{#if message}<div class="notice success">{message}</div>{/if}
	<div class="grid two">
		<label>Loại target<select bind:value={targetType} onchange={changeType}><option value="shop">Cơ sở</option><option value="tour">Tour</option></select></label>
		<label>Target<select bind:value={targetId} onchange={chooseTarget} required><option value="" disabled>Chọn target chưa có QR</option>{#each availableOptions as option}<option value={option.id}>{option.name}</option>{/each}</select></label>
		<label>Nhãn QR<input bind:value={label} /></label>
		<label>Hết hạn<input bind:value={expiresAt} type="datetime-local" /></label>
		<label>Số lượt tối đa<input bind:value={maxUses} type="number" min="1" placeholder="Không giới hạn" /></label>
	</div>
	<div class="actions"><button class="primary" disabled={working || !targetId}><Plus size={17} /> Tạo QR</button>{#if availableOptions.length === 0}<span class="muted small">Tất cả {targetType === 'shop' ? 'cơ sở' : 'tour'} hiện đã có QR.</span>{/if}</div>
</form>
