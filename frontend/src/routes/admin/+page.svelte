<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { api } from '$lib/api/client';
	import { auth } from '$lib/state/auth.svelte';
	import StatusBadge from '$lib/components/StatusBadge.svelte';
	import DeviceLocationMap from '$lib/components/DeviceLocationMap.svelte';
	import AdminPoiManager from '$lib/components/admin/AdminPoiManager.svelte';
	import AdminQrCreator from '$lib/components/admin/AdminQrCreator.svelte';
	import AdminSettingsManager from '$lib/components/admin/AdminSettingsManager.svelte';
	import AdminShopManager from '$lib/components/admin/AdminShopManager.svelte';
	import AdminTourManager from '$lib/components/admin/AdminTourManager.svelte';
	import type { AdminDashboardDto, AnalyticsOverviewDto, AppSettingDto, BackfillLocalizationResultDto, CreateUserRequest, PagedResponse, PendingAudioDto, PendingPoiDto, PendingVendorDto, PoiListenAnalyticsDto, PoiVisitAnalyticsDto, QrCodeDto, QrDeviceSessionDto, QrLiveLocationDto, QrLocationOverviewDto, QrRouteAnalyticsResponse, QrScanEventDto, QueueLocalizationResultDto, ShopDto, UserDto } from '$lib/types/api';
	import QRCode from 'qrcode';

	let tab = $state('overview');
	let dashboard = $state<AdminDashboardDto | null>(null);
	let analytics = $state<AnalyticsOverviewDto | null>(null);
	let vendors = $state<PendingVendorDto[]>([]);
	let pendingPois = $state<PendingPoiDto[]>([]);
	let pendingAudio = $state<PendingAudioDto[]>([]);
	let listenAnalytics = $state<PoiListenAnalyticsDto[]>([]);
	let users = $state<UserDto[]>([]);
	let shops = $state<ShopDto[]>([]);
	let qrs = $state<QrCodeDto[]>([]);
	let qrScans = $state<QrScanEventDto[]>([]);
	let qrDevices = $state<QrDeviceSessionDto[]>([]);
	let liveLocations = $state<QrLiveLocationDto[]>([]);
	let locationOverview = $state<QrLocationOverviewDto | null>(null);
	let poiVisits = $state<PoiVisitAnalyticsDto[]>([]);
	let routeAnalytics = $state<QrRouteAnalyticsResponse>({ routes: [], transitions: [] });
	let historyDays = $state('30');
	let qrImages = $state<Record<string, string>>({});
	let settings = $state<AppSettingDto[]>([]);
	let audioDrafts = $state<Record<string, string>>({});
	let expandedAudioPoiKey = $state<string | null>(null);
	let selectedUserId = $state('');
	let assignShopIds = $state<string[]>([]);
	let newAdmin = $state<CreateUserRequest>({
		username: '',
		fullName: '',
		email: '',
		password: '',
		role: 0,
		isActive: true,
		shopIds: []
	});
	let message = $state<string | null>(null);
	let error = $state<string | null>(null);
	let working = $state(false);
	const tabItems = [
		{ id: 'overview', label: 'Tổng quan' }, { id: 'vendors', label: 'Đối tác' },
		{ id: 'shops', label: 'Cơ sở' }, { id: 'pois', label: 'POI' }, { id: 'tours', label: 'Tour' }, { id: 'audio', label: 'Thuyết minh' },
		{ id: 'users', label: 'Người dùng' }, { id: 'qr', label: 'QR & vị trí' }, { id: 'settings', label: 'Cấu hình' }
	];

	const stats = $derived(dashboard ? [
		['Thiết bị QR đang hoạt động', dashboard.activeQrDevices], ['Tổng thiết bị QR', dashboard.totalQrDevices], ['Lượt quét QR', dashboard.totalQrScans],
		['POI hoạt động', dashboard.activePois], ['Audio chờ duyệt', dashboard.pendingAudio], ['Vendor chờ duyệt', dashboard.pendingVendors]
	] : []);

	const activeQrDevices = $derived(qrDevices.filter((device) => device.isActiveNow));
	const audioByPoi = $derived.by(() => {
		const groups = new Map<string, { key: string; poiId: string | null; poiName: string; audio: PendingAudioDto[] }>();

		for (const narration of pendingAudio) {
			const key = narration.poiId ?? `name:${narration.poiName ?? 'unknown'}`;
			const group = groups.get(key) ?? {
				key,
				poiId: narration.poiId ?? null,
				poiName: narration.poiName ?? 'POI không xác định',
				audio: []
			};
			group.audio.push(narration);
			groups.set(key, group);
		}

		return Array.from(groups.values())
			.map((group) => ({
				...group,
				audio: [...group.audio].sort((a, b) => (a.language ?? '').localeCompare(b.language ?? '')),
				readyCount: group.audio.filter((item) => item.audioStatus?.toLowerCase() === 'ready').length,
				errorCount: group.audio.filter((item) => item.audioStatus?.toLowerCase() === 'failed' || item.generationError).length,
				pendingCount: group.audio.filter((item) => item.approvalStatus?.toLowerCase() === 'pending').length
			}))
			.sort((a, b) => a.poiName.localeCompare(b.poiName, 'vi'));
	});

	onMount(() => {
		let pollId: number | null = null;
		let cancelled = false;
		void (async () => {
			await auth.init();
			if (cancelled) return;
			if (!auth.isAdmin) {
				await goto('/login');
				return;
			}
			await loadAll();
			if (!cancelled) pollId = window.setInterval(() => { if (!document.hidden) void loadLiveLocations(); }, 30_000);
		})();
		return () => {
			cancelled = true;
			if (pollId !== null) window.clearInterval(pollId);
		};
	});

	async function loadAll() {
		error = null;
		try {
			const [dash, overview, vendorList, poiList, audioList, listenRows, userPage, shopPage, qrPage, scanRows, deviceRows, settingList] = await Promise.all([
				api.get<AdminDashboardDto>('/admin/dashboard'),
				api.get<AnalyticsOverviewDto>('/analytics/overview'),
				api.get<PendingVendorDto[]>('/admin/pending/vendors'),
				api.get<PendingPoiDto[]>('/admin/pending/pois'),
				api.get<PendingAudioDto[]>('/admin/audio'),
				api.get<PoiListenAnalyticsDto[]>('/analytics/poi-listens', { limit: 10 }),
				api.get<PagedResponse<UserDto>>('/users', { pageSize: 50 }),
				api.get<PagedResponse<ShopDto>>('/shops', { pageSize: 100 }),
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
			listenAnalytics = listenRows;
			users = userPage.items;
			shops = shopPage.items;
			qrs = qrPage.items;
			qrScans = scanRows;
			qrDevices = deviceRows;
			settings = settingList;
			audioDrafts = Object.fromEntries(audioList.map((audio) => [audio.id, audio.text ?? '']));
			if (!selectedUserId && userPage.items.length > 0) {
				const firstVendor = userPage.items.find((user) => user.role === 1) ?? userPage.items[0];
				selectedUserId = firstVendor.id;
			}
			syncAssignedShops();
			await renderQrImages(qrPage.items);
			await Promise.all([loadLiveLocations(), loadLocationAnalytics()]);
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không tải được trung tâm vận hành.';
		}
	}

	async function loadLiveLocations() {
		liveLocations = await api.get<QrLiveLocationDto[]>('/analytics/qr/locations/live', { limit: 100 });
	}

	async function loadLocationAnalytics() {
		const query = historyDays === 'all'
			? { from: '1970-01-01T00:00:00.000Z', limit: 50 }
			: { from: new Date(Date.now() - Number(historyDays) * 86_400_000).toISOString(), limit: 50 };
		[locationOverview, poiVisits, routeAnalytics] = await Promise.all([
			api.get<QrLocationOverviewDto>('/analytics/qr/location-overview', query),
			api.get<PoiVisitAnalyticsDto[]>('/analytics/qr/poi-visits', query),
			api.get<QrRouteAnalyticsResponse>('/analytics/qr/routes', query)
		]);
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

	async function saveAudioText(audio: PendingAudioDto) {
		const text = (audioDrafts[audio.id] ?? '').trim();
		if (!text) throw new Error('Nội dung thuyết minh không được để trống.');
		await api.put(`/audio/${audio.id}`, { text });
		message = 'Đã lưu nội dung thuyết minh.';
		await loadAll();
	}

	async function createAdmin() {
		const payload: CreateUserRequest = {
			...newAdmin,
			username: newAdmin.username.trim(),
			fullName: newAdmin.fullName.trim(),
			email: newAdmin.email.trim(),
			password: newAdmin.password,
			role: 0,
			isActive: true,
			shopIds: []
		};
		await api.post('/users', payload);
		newAdmin = { username: '', fullName: '', email: '', password: '', role: 0, isActive: true, shopIds: [] };
		message = 'Đã tạo tài khoản admin mới.';
		await loadAll();
	}

	async function assignShops() {
		if (!selectedUserId) throw new Error('Hãy chọn người dùng cần gán cơ sở.');
		await api.put(`/users/${selectedUserId}/shops`, { shopIds: assignShopIds });
		message = 'Đã cập nhật cơ sở cho người dùng.';
		await loadAll();
	}

	async function renderQrImages(rows: QrCodeDto[]) {
		const entries = await Promise.all(
			rows
				.filter((qr) => qrScanUrl(qr))
				.map(async (qr) => [
					qr.id,
					await QRCode.toDataURL(qrScanUrl(qr)!, {
						margin: 1,
						width: 132,
						color: { dark: '#0f2e24', light: '#fffdf8' }
					})
				] as const)
		);
		qrImages = Object.fromEntries(entries);
	}

	async function copyScanLink(qr: QrCodeDto) {
		const url = qrScanUrl(qr);
		if (!url) return;
		await navigator.clipboard.writeText(url);
		message = 'Đã copy link QR.';
	}

	function downloadQr(qr: QrCodeDto) {
		const image = qrImages[qr.id];
		if (!image) return;
		const link = document.createElement('a');
		link.href = image;
		link.download = `qr-${qr.id}.png`;
		link.click();
	}

	function qrScanUrl(qr: QrCodeDto) {
		if (qr.scanPath && typeof window !== 'undefined') return `${window.location.origin}${qr.scanPath}`;
		return qr.scanUrl;
	}

	function shortId(value?: string | null) {
		return value ? value.slice(0, 10) : 'ẩn danh';
	}

	function formatDate(value: string) {
		return new Date(value).toLocaleString('vi-VN');
	}

	function formatMinutes(value?: number | null) {
		if (value == null || value <= 0) return '0 phút';
		if (value >= 60) {
			const hours = Math.floor(value / 60);
			const minutes = value % 60;
			return minutes === 0 ? `${hours} giờ` : `${hours} giờ ${minutes} phút`;
		}

		return `${value} phút`;
	}

	function syncAssignedShops() {
		const user = users.find((item) => item.id === selectedUserId);
		assignShopIds = user?.shops.map((shop) => shop.id) ?? [];
	}

	function toggleAssignedShop(shopId: string, checked: boolean) {
		assignShopIds = checked
			? Array.from(new Set([...assignShopIds, shopId]))
			: assignShopIds.filter((id) => id !== shopId);
	}
</script>

<section class="page-header workspace-header admin-header"><div><span class="eyebrow">Hệ thống quản trị</span><h1>Trung tâm vận hành</h1><p>Kiểm duyệt nội dung, theo dõi khách tham quan và quản lý hoạt động toàn hệ thống.</p></div><span class="system-status"><span></span> Hệ thống hoạt động</span></section>
{#if error}<div class="card error">{error}</div>{/if}
{#if message}<div class="card success">{message}</div>{/if}

<div class="tabs scroll-tabs">
	{#each tabItems as item}
		<button aria-pressed={tab === item.id} onclick={() => (tab = item.id)}>{item.label}</button>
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
			<h2 class="panel-title">Tạo thuyết minh tự động</h2>
			<p class="muted">Edge TTS tạo MP3, lưu trực tiếp vào Postgres cho các POI đã có mô tả tiếng Việt.</p>
		</div>
		<button class="primary" disabled={working} onclick={() => action(queueBackfill(), 'Đã xếp hàng tạo thuyết minh.')}>Tạo nội dung còn thiếu</button>
	</section>
	<section class="device-monitor">
		<div class="card monitor-head">
			<div>
				<h2 class="panel-title">Thiết bị đang kết nối qua QR</h2>
				<p class="muted">Thiết bị truy cập qua QR trong 10 phút gần nhất.</p>
			</div>
			<strong>{activeQrDevices.length}</strong>
		</div>
		<div class="device-grid">
			{#each activeQrDevices as device}
				<article class:active-device={device.isActiveNow} class="device-card">
					<div class="device-status-row">
						<span class="pulse-dot"></span>
						<strong>{device.deviceSummary}</strong>
						<StatusBadge value="online" />
					</div>
					<p class="muted small">{shortId(device.guestId)} · {device.language ?? 'lang ?'} · {formatDate(device.lastSeenAt)}</p>
					<div class="device-metrics"><span>{device.scanCount} lượt quét</span><span>{device.uniqueTargetCount} điểm</span><span>Dwell {formatMinutes(device.dwellMinutes)}</span></div>
					{#if device.recentTargets.length}
						<p class="small">{device.recentTargets.join(' · ')}</p>
					{/if}
				</article>
			{/each}
			{#if activeQrDevices.length === 0}
				<div class="card muted">Chưa có thiết bị nào đi vào hệ thống qua QR.</div>
			{/if}
		</div>
	</section>
	<section class="location-dashboard">
		<div class="section-heading"><h2 class="panel-title">Bản đồ khách đang chia sẻ vị trí</h2><span class="muted small">Tự cập nhật mỗi 30 giây</span></div>
		<DeviceLocationMap locations={liveLocations} />
	</section>
	<section class="card">
		<div class="section-heading"><h2 class="panel-title">POI được nghe nhiều nhất</h2><span class="muted small">Xếp hạng theo lượt phát thuyết minh gần đây.</span></div>
		<div class="list">
			{#each listenAnalytics as item}
				<div class="item metric-row">
					<div>
						<strong>{item.poiName}</strong>
						<p class="muted small">{item.shopName ?? 'Chưa gắn cửa hàng'} · {item.uniqueListenerCount} thiết bị · {item.lastPlayedAt ? formatDate(item.lastPlayedAt) : 'chưa có thời gian'}</p>
					</div>
					<strong>{item.playCount}</strong>
				</div>
			{/each}
			{#if listenAnalytics.length === 0}
				<p class="muted">Chưa có dữ liệu nghe thuyết minh.</p>
			{/if}
		</div>
	</section>
	{#if analytics}
		<section class="system-summary"><span>{analytics.totalShops} cơ sở</span><span>{analytics.totalPois} POI</span><span>{analytics.totalFavorites} lượt yêu thích</span><span>{analytics.activeQrCodes} mã QR hoạt động</span></section>
	{/if}
{:else if tab === 'vendors'}
	<section class="card"><table class="responsive-table"><thead><tr><th>Đối tác</th><th>Email</th><th>Ngày tạo</th><th></th></tr></thead><tbody>{#each vendors as vendor}<tr><td data-label="Đối tác">{vendor.fullName}<br><span class="muted">{vendor.username}</span></td><td data-label="Email">{vendor.email}</td><td data-label="Ngày tạo">{new Date(vendor.createdAt).toLocaleDateString('vi-VN')}</td><td data-label="Thao tác" class="actions"><button class="primary" disabled={working} onclick={() => action(api.patch(`/admin/vendors/${vendor.id}/approve`), 'Đã duyệt đối tác.')}>Duyệt</button><button class="danger" disabled={working} onclick={() => action(api.patch(`/admin/vendors/${vendor.id}/reject`, { reason: 'Chưa đáp ứng yêu cầu tham gia.' }), 'Đã từ chối đối tác.')}>Từ chối</button></td></tr>{/each}</tbody></table></section>
{:else if tab === 'shops'}
	<AdminShopManager {shops} onchanged={loadAll} />
{:else if tab === 'pois'}
	{#if pendingPois.length > 0}<section class="card"><div class="section-heading"><h2 class="panel-title">POI chờ duyệt</h2><span class="badge warn">{pendingPois.length}</span></div><table class="responsive-table"><thead><tr><th>POI</th><th>Shop</th><th>Trạng thái</th><th></th></tr></thead><tbody>{#each pendingPois as poi}<tr><td data-label="POI">{poi.name}</td><td data-label="Shop">{poi.shopName}</td><td data-label="Trạng thái"><StatusBadge value={poi.isActive} /> {#if poi.isLocked}<StatusBadge value="locked" />{/if}</td><td data-label="Thao tác" class="actions"><button class="primary" disabled={working} onclick={() => action(api.patch(`/admin/pois/${poi.id}/approve`), 'Đã duyệt POI.')}>Duyệt</button><button class="danger" disabled={working} onclick={() => action(api.patch(`/admin/pois/${poi.id}/reject`, { reason: 'Cần bổ sung nội dung.' }), 'Đã từ chối POI.')}>Từ chối</button></td></tr>{/each}</tbody></table></section>{/if}
	<AdminPoiManager {shops} onchanged={loadAll} />
{:else if tab === 'tours'}
	<AdminTourManager onchanged={loadAll} />
{:else if tab === 'audio'}
	<section class="card audio-admin-head"><div><h2 class="panel-title">Quản lý thuyết minh</h2><p class="muted">Chỉnh sửa text, tạo lại audio và kiểm duyệt từng bản thuyết minh.</p></div><button class="secondary" disabled={working} onclick={() => action(queueBackfill(), 'Đã xếp hàng backfill thuyết minh.')}>Backfill tất cả</button></section>
	<section class="audio-poi-list">
		{#each audioByPoi as group (group.key)}
			<article class="card audio-poi-group">
				<button
					class="audio-poi-summary"
					type="button"
					aria-expanded={expandedAudioPoiKey === group.key}
					onclick={() => (expandedAudioPoiKey = expandedAudioPoiKey === group.key ? null : group.key)}
				>
					<span class="audio-poi-name"><strong>{group.poiName}</strong><span class="muted small">{group.audio.length} ngôn ngữ</span></span>
					<span class="audio-poi-counts">
						<span class="audio-count ready">{group.readyCount} sẵn sàng</span>
						{#if group.pendingCount > 0}<span class="audio-count pending">{group.pendingCount} chờ duyệt</span>{/if}
						{#if group.errorCount > 0}<span class="audio-count failed">{group.errorCount} lỗi</span>{/if}
					</span>
					<span class="audio-expand" aria-hidden="true">{expandedAudioPoiKey === group.key ? '−' : '+'}</span>
				</button>

				{#if expandedAudioPoiKey === group.key}
					<div class="audio-language-list">
						{#each group.audio as audio (audio.id)}
							<section class="audio-language-item">
								<div class="audio-language-heading">
									<strong>{audio.language?.toUpperCase() ?? 'VI'}</strong>
									<div class="actions compact-status"><StatusBadge value={audio.audioStatus} /><StatusBadge value={audio.approvalStatus} />{#if audio.isManualOverride}<span class="muted small">Manual</span>{/if}</div>
								</div>
								<textarea aria-label={`Nội dung thuyết minh ${audio.language?.toUpperCase() ?? 'VI'}`} rows="4" value={audioDrafts[audio.id] ?? ''} oninput={(event) => (audioDrafts[audio.id] = (event.currentTarget as HTMLTextAreaElement).value)}></textarea>
								{#if audio.generatedAt}<span class="small muted">Tạo lúc {new Date(audio.generatedAt).toLocaleString('vi-VN')}</span>{/if}
								{#if audio.generationError}<p class="error small audio-error">{audio.generationError}</p>{/if}
								<div class="actions audio-actions"><button class="secondary" disabled={working} onclick={() => action(saveAudioText(audio), 'Đã lưu nội dung thuyết minh.')}>Lưu text</button><button class="secondary" disabled={working} onclick={() => action(generateAudio(audio.id), 'Đã xếp hàng tạo audio.')}>Generate</button><button class="primary" disabled={working} onclick={() => action(api.patch(`/audio/${audio.id}/approve`), 'Đã duyệt audio.')}>Duyệt</button><button class="danger" disabled={working} onclick={() => action(api.patch(`/audio/${audio.id}/reject`), 'Đã từ chối audio.')}>Từ chối</button></div>
							</section>
						{/each}
					</div>
				{/if}
			</article>
		{/each}
		{#if audioByPoi.length === 0}<div class="card muted">Chưa có thuyết minh nào.</div>{/if}
	</section>
{:else if tab === 'users'}
	<section class="card">
		<h2 class="panel-title">Tạo tài khoản admin</h2>
		<div class="grid two">
			<label><span class="muted small">Username</span><input bind:value={newAdmin.username} /></label>
			<label><span class="muted small">Họ tên</span><input bind:value={newAdmin.fullName} /></label>
			<label><span class="muted small">Email</span><input bind:value={newAdmin.email} type="email" /></label>
			<label><span class="muted small">Mật khẩu</span><input bind:value={newAdmin.password} type="password" /></label>
		</div>
		<div class="actions"><button class="primary" disabled={working} onclick={() => action(createAdmin(), 'Đã tạo tài khoản admin mới.')}>Tạo admin</button></div>
	</section>
	<section class="card">
		<h2 class="panel-title">Gán cơ sở cho tài khoản</h2>
		<label>Người dùng
			<select bind:value={selectedUserId} onchange={() => syncAssignedShops()}>
				<option value="" disabled>Chọn người dùng</option>
				{#each users as user}
					<option value={user.id}>{user.fullName} ({user.roleName})</option>
				{/each}
			</select>
		</label>
		{#if selectedUserId}
			{@const selectedUser = users.find((user) => user.id === selectedUserId)}
			{#if selectedUser}
				<p class="muted small">Chỉ vendor mới cần gán cơ sở. Admin có thể để trống.</p>
				<div class="list">
					{#each shops as shop}
						<label class="item checkbox-row">
							<input
								type="checkbox"
								checked={assignShopIds.includes(shop.id)}
								disabled={selectedUser.role !== 1}
								onchange={(event) => toggleAssignedShop(shop.id, (event.currentTarget as HTMLInputElement).checked)}
							/>
							<span><strong>{shop.name}</strong><br /><span class="muted small">{shop.address ?? 'Chưa có địa chỉ'}</span></span>
						</label>
					{/each}
				</div>
				<div class="actions">
					<button class="primary" disabled={working || selectedUser.role !== 1} onclick={() => action(assignShops(), 'Đã cập nhật cơ sở cho người dùng.')}>Lưu gán cơ sở</button>
				</div>
			{/if}
		{/if}
	</section>
	<section class="card"><table class="responsive-table"><thead><tr><th>User</th><th>Role</th><th>Active</th><th>Shops</th><th></th></tr></thead><tbody>{#each users as user}<tr><td data-label="User">{user.fullName}<br><span class="muted">{user.username}</span></td><td data-label="Role">{user.roleName}</td><td data-label="Active"><StatusBadge value={user.isActive} /></td><td data-label="Shops">{user.shops.map((shop) => shop.name).join(', ')}</td><td data-label="Thao tác" class="actions"><button class="secondary" disabled={working} onclick={() => action(api.patch(`/users/${user.id}/activate`), 'Đã kích hoạt user.')}>Bật</button><button class="secondary" disabled={working} onclick={() => action(api.patch(`/users/${user.id}/deactivate`), 'Đã tắt user.')}>Tắt</button></td></tr>{/each}</tbody></table></section>
{:else if tab === 'qr'}
	<AdminQrCreator {shops} {qrs} onchanged={loadAll} />
	<section class="device-monitor">
		<div class="card monitor-head">
			<div>
				<h2 class="panel-title">Thiết bị truy cập qua QR</h2>
				<p class="muted">Chỉ hiển thị các thiết bị còn hoạt động trong hệ thống qua QR.</p>
			</div>
			<button class="secondary" disabled={working} onclick={() => void loadAll()}>Làm mới</button>
		</div>
		<div class="device-grid">
			{#each activeQrDevices as device}
				<article class:active-device={device.isActiveNow} class="device-card">
					<div class="device-status-row">
						<span class="pulse-dot"></span>
						<strong>{device.deviceSummary}</strong>
						<StatusBadge value="online" />
					</div>
					<p class="muted small">Guest {shortId(device.guestId)} · Session {shortId(device.sessionId)}</p>
					<p class="small">Gần nhất {formatDate(device.lastSeenAt)} · Lần đầu {formatDate(device.firstSeenAt)}</p>
					<div class="device-metrics"><span>{device.scanCount} lượt quét</span><span>{device.uniqueTargetCount} target</span><span>{device.language ?? 'lang ?'}</span><span>Dwell {formatMinutes(device.dwellMinutes)}</span></div>
					{#if device.recentTargets.length}
						<p class="muted small">{device.recentTargets.join(' · ')}</p>
					{/if}
				</article>
			{/each}
			{#if activeQrDevices.length === 0}
				<div class="card muted">Chưa có thiết bị nào đang hoạt động qua QR.</div>
			{/if}
		</div>
	</section>
	<section class="location-dashboard">
		<div class="section-heading location-toolbar">
			<div><h2 class="panel-title">Vị trí khách đang hoạt động</h2><p class="muted small">Chỉ hiển thị thiết bị đã cấp quyền vị trí sau khi quét QR.</p></div>
			<button class="secondary" type="button" onclick={() => void loadLiveLocations()}>Cập nhật bản đồ</button>
		</div>
		<DeviceLocationMap locations={liveLocations} />
		<div class="device-grid location-device-grid">
			{#each liveLocations as location}
				<article class:active-device={location.isActiveNow} class="device-card">
					<div class="device-status-row"><strong>{location.deviceSummary ?? 'Thiết bị'}</strong><StatusBadge value={location.status} /></div>
					<p class="small">{location.targetLabel ?? location.targetType ?? 'QR'} · {location.language ?? '?'}</p>
					<p class="muted small">{shortId(location.guestId)} · {location.lastReportedAt ? formatDate(location.lastReportedAt) : 'chưa gửi vị trí'} · dwell {formatMinutes(location.dwellMinutes)}</p>
					{#if location.accuracyMeters != null}<span class="small">Độ chính xác ±{Math.round(location.accuracyMeters)} m</span>{/if}
				</article>
			{/each}
		</div>
	</section>
	<section class="location-history">
		<div class="section-heading location-toolbar">
			<div><h2 class="panel-title">Phân tích hành trình</h2><p class="muted small">Lượt ghé POI và tuyến di chuyển được tổng hợp từ dữ liệu vị trí.</p></div>
			<select bind:value={historyDays} onchange={() => void loadLocationAnalytics()} aria-label="Khoảng thời gian location analytics">
				<option value="7">7 ngày</option><option value="30">30 ngày</option><option value="90">90 ngày</option><option value="all">Tất cả</option>
			</select>
		</div>
		{#if locationOverview}
			<div class="grid three location-stats">
				<div class="card stat"><span class="muted">Đang hoạt động</span><strong>{locationOverview.activeSessions}</strong></div>
				<div class="card stat"><span class="muted">Mẫu GPS</span><strong>{locationOverview.totalSamples}</strong></div>
				<div class="card stat"><span class="muted">Lượt ghé POI</span><strong>{locationOverview.totalPoiVisits}</strong></div>
				<div class="card stat"><span class="muted">Dwell trung bình</span><strong>{formatMinutes(Math.round(locationOverview.averageDwellMinutes))}</strong></div>
				<div class="card stat"><span class="muted">Dwell dài nhất</span><strong>{formatMinutes(Math.round(locationOverview.maxDwellMinutes))}</strong></div>
				<div class="card stat"><span class="muted">Đã cấp quyền</span><strong>{locationOverview.grantedSessions}</strong></div>
				<div class="card stat"><span class="muted">Từ chối</span><strong>{locationOverview.deniedSessions}</strong></div>
				<div class="card stat"><span class="muted">Không khả dụng</span><strong>{locationOverview.unavailableSessions}</strong></div>
			</div>
		{/if}
		<div class="grid two">
			<section class="card"><h3>Lưu lượng khách theo vùng</h3><div class="list">{#each poiVisits as visit}<div class="item metric-row"><div><strong>{visit.poiName}</strong><p class="muted small">{visit.uniqueSessionCount} thiết bị · dwell TB {formatMinutes(Math.round(visit.averageDwellMinutes))}</p></div><strong>{visit.visitCount}</strong></div>{/each}{#if poiVisits.length === 0}<p class="muted">Chưa có lượt ghé từ GPS.</p>{/if}</div></section>
			<section class="card"><h3>Chặng phổ biến</h3><div class="list">{#each routeAnalytics.transitions as edge}<div class="item"><strong>{edge.fromPoiName} → {edge.toPoiName}</strong><span class="muted small">{edge.usageCount} lượt</span></div>{/each}{#if routeAnalytics.transitions.length === 0}<p class="muted">Chưa đủ dữ liệu tuyến.</p>{/if}</div></section>
		</div>
		<section class="card"><h3>Lộ trình phổ biến</h3><div class="list">{#each routeAnalytics.routes as route}<div class="item metric-row"><span>{route.poiNames.join(' → ')}</span><strong>{route.usageCount}</strong></div>{/each}{#if routeAnalytics.routes.length === 0}<p class="muted">Chưa có phiên đi qua nhiều POI.</p>{/if}</div></section>
	</section>
	<section class="card"><table class="responsive-table"><thead><tr><th>QR</th><th>Target</th><th>Lượt quét</th><th>Active</th><th></th></tr></thead><tbody>{#each qrs as qr}<tr><td data-label="QR">{#if qrImages[qr.id]}<img class="qr-thumb" src={qrImages[qr.id]} alt={qr.label ?? 'QR'} />{/if}<strong>{qr.label}</strong><br>{#if qrScanUrl(qr)}<span class="muted small break-link">{qrScanUrl(qr)}</span>{:else}<span class="muted small">QR cũ chưa có token hiển thị, regenerate để tạo link.</span>{/if}</td><td data-label="Target">{qr.targetType} · {qr.targetRoute}<br>{#if qr.targetUrl}<a class="small" href={qr.targetUrl} target="_blank" rel="noreferrer">Mở target</a>{/if}</td><td data-label="Lượt quét">{qr.currentUses}</td><td data-label="Active"><StatusBadge value={qr.isActive} /></td><td data-label="Thao tác" class="actions"><button class="secondary" disabled={working || !qrScanUrl(qr)} onclick={() => void copyScanLink(qr)}>Copy link</button><button class="secondary" disabled={working || !qrImages[qr.id]} onclick={() => downloadQr(qr)}>Tải PNG</button><button class="secondary" disabled={working} onclick={() => action(api.patch(`/qrcode/${qr.id}/activate`), 'Đã bật QR.')}>Bật</button><button class="secondary" disabled={working} onclick={() => action(api.patch(`/qrcode/${qr.id}/deactivate`), 'Đã tắt QR.')}>Tắt</button><button class="secondary" disabled={working} onclick={() => action(api.post(`/qrcode/${qr.id}/regenerate`), 'Đã tạo token mới.')}>Regenerate</button></td></tr>{/each}</tbody></table></section>
	<section class="card">
		<h2 class="panel-title">Lượt quét gần đây</h2>
		{#if qrScans.length === 0}
			<p class="muted">Chưa có lượt quét QR nào được ghi nhận.</p>
		{:else}
			<table class="responsive-table"><thead><tr><th>QR</th><th>Target</th><th>Thiết bị</th><th>Thời gian</th></tr></thead><tbody>{#each qrScans as scan}<tr><td data-label="QR">{scan.label ?? scan.qrCodeId}<br><span class="muted small">{shortId(scan.guestId)} · {shortId(scan.sessionId)}</span></td><td data-label="Target">{scan.targetType} · {scan.targetId}<br><span class="muted small">{scan.language ?? 'không rõ'}</span></td><td data-label="Thiết bị"><span class="small">{scan.userAgent ?? 'Không rõ thiết bị'}</span></td><td data-label="Thời gian">{formatDate(scan.createdAt)}</td></tr>{/each}</tbody></table>
		{/if}
	</section>
{:else if tab === 'settings'}
	<AdminSettingsManager {settings} onchanged={loadAll} />
{/if}
