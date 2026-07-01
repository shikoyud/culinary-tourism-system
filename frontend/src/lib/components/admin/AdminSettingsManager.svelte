<script lang="ts">
	import { api } from '$lib/api/client';
	import type { AppSettingDto } from '$lib/types/api';
	import { Download, Plus, Save } from '@lucide/svelte';

	let { settings, onchanged } = $props<{ settings: AppSettingDto[]; onchanged: () => Promise<void> }>();
	let drafts = $state<Record<string, string>>({});
	let signature = '';
	let newKey = $state('');
	let newValue = $state('');
	let working = $state(false);
	let message = $state<string | null>(null);
	let error = $state<string | null>(null);

	$effect(() => {
		const nextSignature = settings.map((item: AppSettingDto) => `${item.key}:${item.value ?? ''}:${item.updatedAt ?? ''}`).join('|');
		if (nextSignature !== signature) {
			signature = nextSignature;
			drafts = Object.fromEntries(settings.map((item: AppSettingDto) => [item.key, item.value ?? '']));
		}
	});

	async function save(key: string, value: string) {
		working = true;
		message = null;
		error = null;
		try {
			await api.put(`/admin/settings/${encodeURIComponent(key)}`, { value });
			message = `Đã lưu ${key}.`;
			await onchanged();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không lưu được cấu hình.';
		} finally {
			working = false;
		}
	}

	async function createSetting() {
		const key = newKey.trim();
		if (!key) return;
		await save(key, newValue);
		newKey = '';
		newValue = '';
	}

	async function downloadExport(type: 'overview' | 'pois' | 'qr' | 'traffic') {
		working = true;
		error = null;
		try {
			const csv = await api.get<string>('/analytics/export', { type });
			const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
			const link = document.createElement('a');
			link.href = url;
			link.download = `analytics-${type}-${new Date().toISOString().slice(0, 10)}.csv`;
			link.click();
			URL.revokeObjectURL(url);
			message = `Đã xuất báo cáo ${type}.`;
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không xuất được báo cáo.';
		} finally {
			working = false;
		}
	}
</script>

{#if error}<div class="notice error">{error}</div>{/if}{#if message}<div class="notice success">{message}</div>{/if}
<div class="grid two settings-workspace">
	<section class="card manager-editor">
		<div><h2 class="panel-title">Cấu hình hệ thống</h2><p class="muted">Thay đổi giá trị runtime được lưu trong AppSettings.</p></div>
		<div class="setting-list">
			{#each settings as setting}
				<label class="setting-row"><span><strong>{setting.key}</strong><small>{setting.updatedAt ? new Date(setting.updatedAt).toLocaleString('vi-VN') : 'Chưa cập nhật'}</small></span><input value={drafts[setting.key] ?? ''} oninput={(event) => (drafts[setting.key] = (event.currentTarget as HTMLInputElement).value)} /><button class="icon-button" title={`Lưu ${setting.key}`} aria-label={`Lưu ${setting.key}`} disabled={working} onclick={() => void save(setting.key, drafts[setting.key] ?? '')}><Save size={17} /></button></label>
			{/each}
		</div>
		<form class="inline-create" onsubmit={(event) => { event.preventDefault(); void createSetting(); }}><input bind:value={newKey} placeholder="setting.key" aria-label="Khóa cấu hình mới" required /><input bind:value={newValue} placeholder="Giá trị" aria-label="Giá trị cấu hình mới" /><button class="primary" disabled={working}><Plus size={17} /> Thêm</button></form>
	</section>

	<section class="card manager-editor">
		<div><h2 class="panel-title">Xuất dữ liệu</h2><p class="muted">Tải CSV trực tiếp từ Analytics API để lưu trữ hoặc xử lý ngoài hệ thống.</p></div>
		<div class="export-grid">
			<button class="secondary" disabled={working} onclick={() => void downloadExport('overview')}><Download size={18} /> Tổng quan</button>
			<button class="secondary" disabled={working} onclick={() => void downloadExport('pois')}><Download size={18} /> POI</button>
			<button class="secondary" disabled={working} onclick={() => void downloadExport('qr')}><Download size={18} /> QR</button>
			<button class="secondary" disabled={working} onclick={() => void downloadExport('traffic')}><Download size={18} /> Lưu lượng</button>
		</div>
	</section>
</div>
