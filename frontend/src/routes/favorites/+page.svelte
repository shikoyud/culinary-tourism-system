<script lang="ts">
	import { onMount } from 'svelte';
	import { api } from '$lib/api/client';
	import { guest } from '$lib/state/guest.svelte';
	import { Heart, MapPin } from '@lucide/svelte';

	let loading = $state(true);

	onMount(async () => {
		try {
			await guest.loadFavorites();
		} finally {
			loading = false;
		}
	});
</script>

<section class="page-header workspace-header">
	<div>
		<span class="eyebrow">Danh sách cá nhân</span>
		<h1>Địa điểm yêu thích</h1>
		<p>Lưu lại những quán và điểm dừng bạn muốn quay lại trong hành trình ẩm thực.</p>
	</div>
</section>

{#if loading}
	<div class="card">Đang tải danh sách yêu thích...</div>
{:else if guest.favorites.length === 0}
	<section class="card empty-state">
		<Heart size={28} />
		<p>Bạn chưa lưu địa điểm nào. Chạm vào nút yêu thích ở trang POI hoặc bản đồ để thêm.</p>
	</section>
{:else}
	<section class="tour-grid">
		{#each guest.favorites as favorite}
			{#if favorite.poi}
				<article class="tour-card">
					{#if favorite.poi.imageUrl}
						<img src={api.mediaUrl(favorite.poi.imageUrl) ?? undefined} alt={favorite.poi.name} />
					{/if}
					<div>
						<h3>{favorite.poi.name}</h3>
						<p>{favorite.poi.description ?? 'Mô tả đang được cập nhật.'}</p>
						<span><MapPin size={14} /> {favorite.poi.shopName ?? 'Điểm độc lập'}</span>
						<div class="actions">
							<a class="button primary" href={`/pois/${favorite.poi.id}`}>Mở địa điểm</a>
							<button class="secondary" type="button" onclick={() => void guest.toggleFavorite(favorite.poi!.id)}>Bỏ lưu</button>
						</div>
					</div>
				</article>
			{/if}
		{/each}
	</section>
{/if}
