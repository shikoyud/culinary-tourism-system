<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { api } from '$lib/api/client';
	import { auth } from '$lib/state/auth.svelte';
	import StatusBadge from '$lib/components/StatusBadge.svelte';
	import type { AdminDashboardDto, AnalyticsOverviewDto, AppSettingDto, BackfillLocalizationResultDto, PagedResponse, PendingAudioDto, PendingPoiDto, PendingVendorDto, QrCodeDto, QrDeviceSessionDto, QrScanEventDto, QueueLocalizationResultDto, UserDto } from '$lib/types/api';
	import QRCode from 'qrcode';

	let tab = $state('overview');
	let dashboard = $state<AdminDashboardDto | null>(null);
	let analytics = $state<AnalyticsOverviewDto | null>(null);
	let vendors = $state<PendingVendorDto[]>([]);
	let pendingPois = $state<PendingPoiDto[]>([]);
	let pendingAudio = $state<PendingAudioDto[]>([]);
	let users = $state<UserDto[]>([]);
	let qrs = $state<QrCodeDto[]>([]);
	let qrScans = $state<QrScanEventDto[]>([]);
	let qrDevices = $state<QrDeviceSessionDto[]>([]);
	let qrImages = $state<Record<string, string>>({});
	let settings = $state<AppSettingDto[]>([]);
	let message = $state<string | null>(null);
	let error = $state<string | null>(null);
	let working = $state(false);

	const stats = $derived(dashboard ? [
		['Thiết bị QR đang hoạt động', dashboard.activeQrDevices], ['Tổng thiết bị QR', dashboard.totalQrDevices], ['Lượt quét QR', dashboard.totalQrScans],
		['POI hoạt động', dashboard.activePois], ['Audio chờ duyệt', dashboard.pendingAudio], ['Vendor chờ duyệt', dashboard.pendingVendors]
	] : []);

	const activeQrDevices = $derived(qrDevices.filter((device) => device.isActiveNow));

	onMount(async () => {
		if (!auth.isAdmin) {
			await goto('/login');
			return;
		}
		await loadAll();
	});

	async function loadAll() {
		error = null;
		try {
			const [dash, overview, vendorList, poiList, audioList, userPage, qrPage, scanRows, deviceRows, settingList] = await Promise.all([
				api.get<AdminDashboardDto>('/admin/dashboard'),
				api.get<AnalyticsOverviewDto>('/analytics/overview'),
				api.get<PendingVendorDto[]>('/admin/pending/vendors'),
				api.get<PendingPoiDto[]>('/admin/pending/pois'),
				api.get<PendingAudioDto[]>('/admin/pending/audio'),
				api.get<PagedResponse<UserDto>>('/users', { pageSize: 50 }),
				api.get<PagedResponse<QrCodeDto>>('/qrcode', { pageSize: 50 }),
				api.get<QrScanEventDto[]>('/analytics/qr/scans', { limit: 20 }),
				api.get<QrDeviceSessionDto[]>('/analytics/qr/devices', { limit: 50 }),
				api.get<AppSettingDto[]>('/admin/settings')
			]);
			dashboard = dash;
			analytics = overview;
			vendors = vendorList;
			pendingPois = poiList;
			pendingAudio = audioList;
			users = userPage.items;
			qrs = qrPage.items;
			qrScans = scanRows;
			qrDevices = deviceRows;
			settings = settingList;
			await renderQrImages(qrPage.items);
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không tải được admin dashboard.';
		}
	}

	async function action(task: Promise<unknown>, done = 'Đã cập nhật.') {
		message = null;
		error = null;
		working = true;
		try {
			await task;
			message = done;
			await loadAll();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Thao tác thất bại.';
		} finally {
			working = false;
		}
	}

	async function queueBackfill() {
		const result = await api.post<BackfillLocalizationResultDto>('/admin/localization/backfill');
		message = `Đã xếp hàng tạo thuyết minh cho ${result.queuedPois} POI.`;
		await loadAll();
	}

	async function generateAudio(id: string) {
		const result = await api.post<QueueLocalizationResultDto>(`/audio/${id}/generate`, { forceManualOverride: true });
		message = `Đã xếp hàng tạo audio ${result.language ?? ''}.`;
		await loadAll();
	}

	async function renderQrImages(rows: QrCodeDto[]) {
		const entries = await Promise.all(
			rows
				.filter((qr) => qr.scanUrl)
				.map(async (qr) => [
					qr.id,
					await QRCode.toDataURL(qr.scanUrl!, {
						margin: 1,
						width: 132,
						color: { dark: '#0f2e24', light: '#fffdf8' }
					})
				] as const)
		);
		qrImages = Object.fromEntries(entries);
	}

	async function copyScanLink(qr: QrCodeDto) {
		if (!qr.scanUrl) return;
		await navigator.clipboard.writeText(qr.scanUrl);
		message = 'Đã copy link QR.';
	}

	function shortId(value?: string | null) {
		return value ? value.slice(0, 10) : 'ẩn danh';
	}

	function formatDate(value: string) {
		return new Date(value).toLocaleString('vi-VN');
	}
</script>

<section class="hero"><h1>Admin dashboard</h1><p>Điều hành demo: duyệt vendor, POI, audio, quản lý user, QR, settings và analytics.</p></section>
{#if error}<div class="card error">{error}</div>{/if}
{#if message}<div class="card success">{message}</div>{/if}

<div class="tabs scroll-tabs">
	{#each ['overview', 'vendors', 'pois', 'audio', 'users', 'qr', 'settings'] as item}
		<button aria-pressed={tab === item} onclick={() => (tab = item)}>{item}</button>
	{/each}
</div>

{#if tab === 'overview'}
	<div class="grid three">
		{#each stats as stat}
			<div class="card stat"><span class="muted">{stat[0]}</span><strong>{stat[1]}</strong></div>
		{/each}
	</div>
	<section class="card admin-command">
		<div>
			<h2 class="panel-title">Narration pipeline</h2>
			<p class="muted">Edge TTS tạo MP3, lưu trực tiếp vào Postgres cho các POI đã có mô tả tiếng Việt.</p>
		</div>
		<button class="primary" disabled={working} onclick={() => action(queueBackfill(), 'Đã xếp hàng backfill thuyết minh.')}>Backfill narration</button>
	</section>
	<section class="device-monitor">
		<div class="card monitor-head">
			<div>
				<h2 class="panel-title">Thiết bị đang kết nối qua QR</h2>
				<p class="muted">Theo dõi thiết bị đã scan QR trong 10 phút gần nhất, dựa trên guest/session và user agent.</p>
			</div>
			<strong>{activeQrDevices.length}</strong>
		</div>
		<div class="device-grid">
			{#each (activeQrDevices.length ? activeQrDevices : qrDevices.slice(0, 6)) as device}
				<article class:active-device={device.isActiveNow} class="device-card">
					<div class="device-status-row">
						<span class="pulse-dot"></span>
						<strong>{device.deviceSummary}</strong>
						<StatusBadge value={device.isActiveNow ? 'online' : 'offline'} />
					</div>
					<p class="muted small">{shortId(device.guestId)} · {device.language ?? 'lang ?'} · {formatDate(device.lastSeenAt)}</p>
					<div class="device-metrics"><span>{device.scanCount} scans</span><span>{device.uniqueTargetCount} targets</span></div>
					{#if device.recentTargets.length}
						<p class="small">{device.recentTargets.join(' · ')}</p>
					{/if}
				</article>
			{/each}
			{#if qrDevices.length === 0}
				<div class="card muted">Chưa có thiết bị nào đi vào hệ thống qua QR.</div>
			{/if}
		</div>
	</section>
	{#if analytics}
		<section class="card"><h2 class="panel-title">Analytics read model</h2><p>Shops: {analytics.totalShops} · POIs: {analytics.totalPois} · Favorites: {analytics.totalFavorites} · QR active: {analytics.activeQrCodes}</p></section>
	{/if}
{:else if tab === 'vendors'}
	<section class="card"><table class="responsive-table"><thead><tr><th>Vendor</th><th>Email</th><th>Ngày tạo</th><th></th></tr></thead><tbody>{#each vendors as vendor}<tr><td data-label="Vendor">{vendor.fullName}<br><span class="muted">{vendor.username}</span></td><td data-label="Email">{vendor.email}</td><td data-label="Ngày tạo">{new Date(vendor.createdAt).toLocaleDateString('vi-VN')}</td><td data-label="Thao tác" class="actions"><button class="primary" disabled={working} onclick={() => action(api.patch(`/admin/vendors/${vendor.id}/approve`), 'Đã duyệt vendor.')}>Duyệt</button><button class="danger" disabled={working} onclick={() => action(api.patch(`/admin/vendors/${vendor.id}/reject`, { reason: 'Không đạt điều kiện demo.' }), 'Đã từ chối vendor.')}>Từ chối</button></td></tr>{/each}</tbody></table></section>
{:else if tab === 'pois'}
	<section class="card"><table class="responsive-table"><thead><tr><th>POI</th><th>Shop</th><th>Trạng thái</th><th></th></tr></thead><tbody>{#each pendingPois as poi}<tr><td data-label="POI">{poi.name}</td><td data-label="Shop">{poi.shopName}</td><td data-label="Trạng thái"><StatusBadge value={poi.isActive} /> {#if poi.isLocked}<StatusBadge value="locked" />{/if}</td><td data-label="Thao tác" class="actions"><button class="primary" disabled={working} onclick={() => action(api.patch(`/admin/pois/${poi.id}/approve`), 'Đã duyệt POI.')}>Duyệt</button><button class="danger" disabled={working} onclick={() => action(api.patch(`/admin/pois/${poi.id}/reject`, { reason: 'Cần bổ sung nội dung.' }), 'Đã từ chối POI.')}>Từ chối</button></td></tr>{/each}</tbody></table></section>
{:else if tab === 'audio'}
	<section class="card audio-admin-head"><div><h2 class="panel-title">Audio moderation</h2><p class="muted">Duyệt, từ chối hoặc tạo lại thuyết minh đã xếp hàng.</p></div><button class="secondary" disabled={working} onclick={() => action(queueBackfill(), 'Đã xếp hàng backfill thuyết minh.')}>Backfill tất cả</button></section>
	<section class="card"><table class="responsive-table"><thead><tr><th>POI</th><th>Nội dung</th><th>Trạng thái</th><th>Lỗi</th><th></th></tr></thead><tbody>{#each pendingAudio as audio}<tr><td data-label="POI">{audio.poiName}<br><span class="muted small">{audio.language?.toUpperCase() ?? 'VI'} {#if audio.isManualOverride}· manual{/if}</span></td><td data-label="Nội dung">{audio.text}</td><td data-label="Trạng thái"><div class="actions compact-status"><StatusBadge value={audio.audioStatus} /><StatusBadge value={audio.approvalStatus} /></div>{#if audio.generatedAt}<span class="small muted">{new Date(audio.generatedAt).toLocaleString('vi-VN')}</span>{/if}</td><td data-label="Lỗi">{#if audio.generationError}<span class="error small">{audio.generationError}</span>{:else}<span class="muted small">Không có</span>{/if}</td><td data-label="Thao tác" class="actions"><button class="secondary" disabled={working} onclick={() => action(generateAudio(audio.id), 'Đã xếp hàng tạo audio.')}>Generate</button><button class="primary" disabled={working} onclick={() => action(api.patch(`/audio/${audio.id}/approve`), 'Đã duyệt audio.')}>Duyệt</button><button class="danger" disabled={working} onclick={() => action(api.patch(`/audio/${audio.id}/reject`), 'Đã từ chối audio.')}>Từ chối</button></td></tr>{/each}</tbody></table></section>
{:else if tab === 'users'}
	<section class="card"><table class="responsive-table"><thead><tr><th>User</th><th>Role</th><th>Active</th><th>Shops</th><th></th></tr></thead><tbody>{#each users as user}<tr><td data-label="User">{user.fullName}<br><span class="muted">{user.username}</span></td><td data-label="Role">{user.roleName}</td><td data-label="Active"><StatusBadge value={user.isActive} /></td><td data-label="Shops">{user.shops.map((shop) => shop.name).join(', ')}</td><td data-label="Thao tác" class="actions"><button class="secondary" disabled={working} onclick={() => action(api.patch(`/users/${user.id}/activate`), 'Đã kích hoạt user.')}>Bật</button><button class="secondary" disabled={working} onclick={() => action(api.patch(`/users/${user.id}/deactivate`), 'Đã tắt user.')}>Tắt</button></td></tr>{/each}</tbody></table></section>
{:else if tab === 'qr'}
	<section class="device-monitor">
		<div class="card monitor-head">
			<div>
				<h2 class="panel-title">QR device monitor</h2>
				<p class="muted">Mỗi card là một thiết bị/session đã mở hệ thống bằng QR.</p>
			</div>
			<button class="secondary" disabled={working} onclick={() => void loadAll()}>Refresh</button>
		</div>
		<div class="device-grid">
			{#each qrDevices as device}
				<article class:active-device={device.isActiveNow} class="device-card">
					<div class="device-status-row">
						<span class="pulse-dot"></span>
						<strong>{device.deviceSummary}</strong>
						<StatusBadge value={device.isActiveNow ? 'online' : 'offline'} />
					</div>
					<p class="muted small">Guest {shortId(device.guestId)} · Session {shortId(device.sessionId)}</p>
					<p class="small">Last seen {formatDate(device.lastSeenAt)} · First seen {formatDate(device.firstSeenAt)}</p>
					<div class="device-metrics"><span>{device.scanCount} lượt quét</span><span>{device.uniqueTargetCount} target</span><span>{device.language ?? 'lang ?'}</span></div>
					{#if device.recentTargets.length}
						<p class="muted small">{device.recentTargets.join(' · ')}</p>
					{/if}
				</article>
			{/each}
		</div>
	</section>
	<section class="card"><table class="responsive-table"><thead><tr><th>QR</th><th>Target</th><th>Lượt quét</th><th>Active</th><th></th></tr></thead><tbody>{#each qrs as qr}<tr><td data-label="QR">{#if qrImages[qr.id]}<img class="qr-thumb" src={qrImages[qr.id]} alt={qr.label ?? 'QR'} />{/if}<strong>{qr.label}</strong><br>{#if qr.scanUrl}<span class="muted small break-link">{qr.scanUrl}</span>{:else}<span class="muted small">QR cũ chưa có token hiển thị, regenerate để tạo link.</span>{/if}</td><td data-label="Target">{qr.targetType} · {qr.targetRoute}<br>{#if qr.targetUrl}<a class="small" href={qr.targetUrl} target="_blank" rel="noreferrer">Mở target</a>{/if}</td><td data-label="Lượt quét">{qr.currentUses}</td><td data-label="Active"><StatusBadge value={qr.isActive} /></td><td data-label="Thao tác" class="actions"><button class="secondary" disabled={working || !qr.scanUrl} onclick={() => void copyScanLink(qr)}>Copy link</button><button class="secondary" disabled={working} onclick={() => action(api.patch(`/qrcode/${qr.id}/activate`), 'Đã bật QR.')}>Bật</button><button class="secondary" disabled={working} onclick={() => action(api.patch(`/qrcode/${qr.id}/deactivate`), 'Đã tắt QR.')}>Tắt</button><button class="secondary" disabled={working} onclick={() => action(api.post(`/qrcode/${qr.id}/regenerate`), 'Đã tạo token mới.')}>Regenerate</button></td></tr>{/each}</tbody></table></section>
	<section class="card">
		<h2 class="panel-title">Lượt quét gần đây</h2>
		{#if qrScans.length === 0}
			<p class="muted">Chưa có lượt quét QR nào được ghi nhận.</p>
		{:else}
			<table class="responsive-table"><thead><tr><th>QR</th><th>Target</th><th>Thiết bị</th><th>Thời gian</th></tr></thead><tbody>{#each qrScans as scan}<tr><td data-label="QR">{scan.label ?? scan.qrCodeId}<br><span class="muted small">{shortId(scan.guestId)} · {shortId(scan.sessionId)}</span></td><td data-label="Target">{scan.targetType} · {scan.targetId}<br><span class="muted small">{scan.language ?? 'không rõ'}</span></td><td data-label="Thiết bị"><span class="small">{scan.userAgent ?? 'Không rõ thiết bị'}</span></td><td data-label="Thời gian">{formatDate(scan.createdAt)}</td></tr>{/each}</tbody></table>
		{/if}
	</section>
{:else if tab === 'settings'}
	<section class="card"><table class="responsive-table"><thead><tr><th>Key</th><th>Value</th><th>Updated</th></tr></thead><tbody>{#each settings as setting}<tr><td data-label="Key">{setting.key}</td><td data-label="Value">{setting.value}</td><td data-label="Updated">{setting.updatedAt}</td></tr>{/each}</tbody></table></section>
{/if}
