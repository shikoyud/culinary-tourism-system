<script lang="ts">
	import { onMount } from 'svelte';
	import { api } from '$lib/api/client';
	import PoiMap from '$lib/components/PoiMap.svelte';
	import { guest } from '$lib/state/guest.svelte';
	import { Clock3, Heart, MapPin, QrCode, Search } from '@lucide/svelte';
	import type { CategoryDto, PagedResponse, PoiDto, TourDto } from '$lib/types/api';

	let pois = $state<PoiDto[]>([]), tours = $state<TourDto[]>([]), categories = $state<CategoryDto[]>([]);
	let keyword = $state(''), categoryId = $state(''), selectedId = $state<string | null>(null);
	let loading = $state(true), error = $state<string | null>(null);
	const selectedPoi = $derived(pois.find((poi) => poi.id === selectedId) ?? pois[0]);
	const filteredPois = $derived(pois.filter((poi) =>
		(!keyword || `${poi.name} ${poi.shopName ?? ''} ${poi.description ?? ''}`.toLowerCase().includes(keyword.toLowerCase())) &&
		(!categoryId || String(poi.zoneType ?? '') === categoryId)));

	onMount(() => {
		const selectPoi = (event: Event) => { selectedId = (event as CustomEvent<string>).detail; };
		window.addEventListener('select-poi', selectPoi); void loadData();
		return () => window.removeEventListener('select-poi', selectPoi);
	});

	async function loadData() {
		loading = true; error = null;
		try {
			const [poiResponse, tourResponse, categoryResponse] = await Promise.all([
				api.get<PagedResponse<PoiDto>>('/pois', { lang: guest.lang, pageSize: 50 }),
				api.get<PagedResponse<TourDto>>('/tours', { lang: guest.lang, pageSize: 20 }), api.get<CategoryDto[]>('/categories')]);
			pois = poiResponse.items; tours = tourResponse.items; categories = categoryResponse; selectedId = pois[0]?.id ?? null;
			await guest.track('home_view');
		} catch (err) { error = err instanceof Error ? err.message : 'Không tải được dữ liệu.'; }
		finally { loading = false; }
	}
</script>

<section class="page-header home-header">
	<div><span class="eyebrow">Cẩm nang địa phương</span><h1>Ẩm thực Quận 4</h1><p>Những khu chợ, hàng quán và câu chuyện ẩm thực đặc trưng bên bờ sông Sài Gòn.</p></div>
	<a class="button primary" href="/qr"><QrCode size={18} /> Quét mã tại điểm đến</a>
</section>
{#if error}<div class="notice error">{error}</div>{/if}

<section class="explore-toolbar" aria-label="Tìm kiếm địa điểm">
	<label class="search-field"><Search size={18} /><input aria-label="Tìm địa điểm" placeholder="Tìm món ăn hoặc địa điểm" bind:value={keyword} /></label>
	<select aria-label="Lọc danh mục" bind:value={categoryId}><option value="">Tất cả danh mục</option>{#each categories as category}<option value={category.id}>{category.name} ({category.activePoiCount})</option>{/each}</select>
</section>

<div class="explore-layout">
	<section class="place-results">
		<div class="section-heading"><h2>Địa điểm nổi bật</h2><span class="result-count">{filteredPois.length} địa điểm</span></div>
		{#if loading}<div class="skeleton-list"><span></span><span></span><span></span></div>
		{:else if filteredPois.length === 0}<div class="empty-state"><MapPin size={26} /><p>Không tìm thấy địa điểm phù hợp.</p></div>
		{:else}<div class="place-list">{#each filteredPois as poi}
			<article class:active={selectedId === poi.id} class="place-row">
				{#if poi.imageUrl}<img src={api.mediaUrl(poi.imageUrl) ?? undefined} alt={poi.name} />{/if}
				<div class="place-row-copy"><div><h3>{poi.name}</h3><p><MapPin size={14} /> {poi.shopName ?? 'Điểm độc lập'}</p></div><p class="place-description">{poi.description ?? 'Nội dung đang được cập nhật.'}</p>
					<div class="place-meta"><span><Clock3 size={14} /> {poi.activeTime ?? 30} phút</span><button title="Hiển thị trên bản đồ" aria-label="Hiển thị trên bản đồ" onclick={() => (selectedId = poi.id)}><MapPin size={17} /></button><a href={`/pois/${poi.id}`}>Chi tiết</a><button title="Yêu thích" aria-label="Yêu thích" onclick={() => void guest.toggleFavorite(poi.id)}><Heart size={17} fill={guest.isFavorite(poi.id) ? 'currentColor' : 'none'} /></button></div>
				</div>
			</article>{/each}</div>{/if}
	</section>
	<aside class="map-column"><PoiMap pois={filteredPois} {selectedId} />
		{#if selectedPoi}<div class="map-selection"><div><span class="eyebrow">Đang chọn</span><h2>{selectedPoi.name}</h2><p>{selectedPoi.shopAddress ?? selectedPoi.shopName}</p></div><a class="button primary" href={`/pois/${selectedPoi.id}`}>Mở địa điểm</a></div>{/if}
	</aside>
</div>

<section class="tour-section"><div class="section-heading"><div><span class="eyebrow">Lộ trình đề xuất</span><h2>Khám phá theo tour</h2></div></div>
	<div class="tour-grid">{#each tours as tour}<a class="tour-card" href={`/tours/${tour.id}`}>{#if tour.imageUrl}<img src={tour.imageUrl} alt={tour.localizedName ?? tour.name} />{/if}<div><h3>{tour.localizedName ?? tour.name}</h3><p>{tour.description ?? 'Lộ trình khám phá ẩm thực Quận 4'}</p><span><Clock3 size={14} /> {tour.duration ?? 90} phút · {tour.poiCount} điểm</span></div></a>{/each}</div>
</section>
