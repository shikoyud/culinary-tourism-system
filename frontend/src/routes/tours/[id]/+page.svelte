<script lang="ts">
	import { onMount } from 'svelte';
	import { page } from '$app/state';
	import { api } from '$lib/api/client';
	import { guest } from '$lib/state/guest.svelte';
	import type { TourDto } from '$lib/types/api';

	let tour = $state<TourDto | null>(null);
	let error = $state<string | null>(null);

	onMount(async () => {
		try {
			tour = await api.get<TourDto>(`/tours/${page.params.id}`, { lang: guest.lang });
			await guest.track('tour_view', { tourId: page.params.id });
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không tải được tour.';
		}
	});
</script>

{#if error}
	<div class="card error">{error}</div>
{:else if !tour}
	<div class="card">Đang tải tour...</div>
{:else}
	<section class="hero">
		<h1>{tour.localizedName ?? tour.name}</h1>
		<p>{tour.description ?? 'Lộ trình khám phá Quận 4'} · {tour.duration ?? 90} phút</p>
		<a class="button" href="/">Về bản đồ</a>
	</section>
	<div class="list">
		{#each tour.pois as poi, index}
			<a class="item" href={`/pois/${poi.id}`}>
				<header><h3>{index + 1}. {poi.name}</h3><span class="badge">{poi.shopName ?? 'POI'}</span></header>
				<p>{poi.description ?? 'Chưa có mô tả.'}</p>
			</a>
		{/each}
	</div>
{/if}
