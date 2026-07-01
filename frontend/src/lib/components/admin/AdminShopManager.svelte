<script lang="ts">
	import { api } from '$lib/api/client';
	import type { CreateShopRequest, ShopDto } from '$lib/types/api';
	import { Pencil, Plus, Trash2, X } from '@lucide/svelte';

	let { shops, onchanged } = $props<{ shops: ShopDto[]; onchanged: () => Promise<void> }>();
	let selectedId = $state('');
	let form = $state<CreateShopRequest>({ name: '', address: '', phoneNumber: '', imageUrl: '' });
	let creating = $state(false);
	let working = $state(false);
	let message = $state<string | null>(null);
	let error = $state<string | null>(null);
	const selected = $derived(shops.find((shop: ShopDto) => shop.id === selectedId) ?? null);

	function resetForm() {
		selectedId = '';
		creating = true;
		form = { name: '', address: '', phoneNumber: '', imageUrl: '' };
		message = null;
		error = null;
	}

	function edit(shop: ShopDto) {
		selectedId = shop.id;
		creating = false;
		form = {
			name: shop.name,
			address: shop.address ?? '',
			phoneNumber: shop.phoneNumber ?? '',
			imageUrl: shop.imageUrl ?? ''
		};
		message = null;
		error = null;
	}

	async function save() {
		if (!form.name.trim()) return;
		working = true;
		message = null;
		error = null;
		const payload = {
			name: form.name.trim(),
			address: form.address?.trim() || null,
			phoneNumber: form.phoneNumber?.trim() || null,
			imageUrl: form.imageUrl?.trim() || null
		};
		try {
			if (creating) {
				const created = await api.post<ShopDto>('/shops', payload);
				selectedId = created.id;
				creating = false;
				message = 'Đã tạo cơ sở.';
			} else if (selectedId) {
				await api.put(`/shops/${selectedId}`, payload);
				message = 'Đã cập nhật cơ sở.';
			}
			await onchanged();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không lưu được cơ sở.';
		} finally {
			working = false;
		}
	}

	async function remove(shop: ShopDto) {
		if (!confirm(`Xóa cơ sở “${shop.name}”? Thao tác sẽ bị từ chối nếu cơ sở còn POI.`)) return;
		working = true;
		error = null;
		try {
			await api.delete(`/shops/${shop.id}`);
			if (selectedId === shop.id) resetForm();
			message = 'Đã xóa cơ sở.';
			await onchanged();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không xóa được cơ sở.';
		} finally {
			working = false;
		}
	}
</script>

<div class="manager-toolbar">
	<div><h2 class="panel-title">Quản lý cơ sở</h2><p class="muted">Tạo và cập nhật Shop dùng để phân quyền Vendor và nhóm các POI.</p></div>
	<button class="primary" type="button" onclick={resetForm}><Plus size={17} /> Tạo cơ sở</button>
</div>
{#if error}<div class="notice error">{error}</div>{/if}
{#if message}<div class="notice success">{message}</div>{/if}

<div class="manager-layout">
	<section class="card manager-list">
		{#each shops as shop}
			<article class:active={selectedId === shop.id} class="manager-row">
				<button class="manager-row-main" type="button" onclick={() => edit(shop)}>
					<strong>{shop.name}</strong>
					<span class="muted small">{shop.address || 'Chưa có địa chỉ'} · {shop.poiCount} POI</span>
				</button>
				<div class="icon-actions">
					<button class="icon-button" title="Sửa cơ sở" aria-label={`Sửa ${shop.name}`} onclick={() => edit(shop)}><Pencil size={17} /></button>
					<button class="icon-button danger-icon" title="Xóa cơ sở" aria-label={`Xóa ${shop.name}`} disabled={working} onclick={() => void remove(shop)}><Trash2 size={17} /></button>
				</div>
			</article>
		{/each}
		{#if shops.length === 0}<p class="muted">Chưa có cơ sở nào.</p>{/if}
	</section>

	{#if creating || selected}
		<form class="card manager-editor" onsubmit={(event) => { event.preventDefault(); void save(); }}>
			<div class="section-heading"><h3>{creating ? 'Cơ sở mới' : 'Chỉnh sửa cơ sở'}</h3><button class="icon-button" type="button" title="Đóng" aria-label="Đóng form" onclick={() => { creating = false; selectedId = ''; }}><X size={18} /></button></div>
			<label>Tên cơ sở<input bind:value={form.name} required maxlength="300" /></label>
			<label>Địa chỉ<textarea bind:value={form.address} rows="3"></textarea></label>
			<div class="grid two">
				<label>Số điện thoại<input bind:value={form.phoneNumber} inputmode="tel" /></label>
				<label>URL hình ảnh<input bind:value={form.imageUrl} type="url" /></label>
			</div>
			<button class="primary" disabled={working}>{creating ? 'Tạo cơ sở' : 'Lưu thay đổi'}</button>
		</form>
	{:else}
		<section class="card empty-manager"><strong>Chọn một cơ sở để chỉnh sửa</strong><span class="muted">Hoặc tạo cơ sở mới để phân cho Vendor.</span></section>
	{/if}
</div>
