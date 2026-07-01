<script lang="ts">
	import { onMount, tick } from 'svelte';
	import { page } from '$app/state';
	import { api } from '$lib/api/client';
	import { guest } from '$lib/state/guest.svelte';
	import StatusBadge from '$lib/components/StatusBadge.svelte';
	import type { AudioLanguageDto, NarrationDto, PoiDto, ReviewDto } from '$lib/types/api';

	let poi = $state<PoiDto | null>(null);
	let audio = $state<NarrationDto[]>([]);
	let languages = $state<AudioLanguageDto[]>([]);
	let reviews = $state<ReviewDto[]>([]);
	let selectedLang = $state(guest.lang || 'vi');
	let rating = $state(5);
	let comment = $state('');
	let message = $state<string | null>(null);
	let error = $state<string | null>(null);
	let loading = $state(true);
	let audioLoading = $state(false);
	let primaryAudio = $state<HTMLAudioElement | null>(null);
	let autoplayBlocked = $state(false);
	let autoplayTried = $state(false);

	const playableAudio = $derived(
		audio.find((item) => item.fileUrl && item.audioStatus?.toLowerCase() === 'ready' && item.approvalStatus?.toLowerCase() === 'approved')
			?? audio.find((item) => item.fileUrl)
			?? null
	);

	onMount(() => void load());

	async function load() {
		loading = true;
		error = null;
		try {
			const id = page.params.id;
			const [poiData, audioData, reviewData, languageData] = await Promise.all([
				api.get<PoiDto>(`/pois/${id}`, { lang: selectedLang }),
				api.get<NarrationDto[]>(`/pois/${id}/audio`, { lang: selectedLang }),
				api.get<ReviewDto[]>(`/pois/${id}/reviews`),
				api.get<AudioLanguageDto[]>('/audio/languages')
			]);
			poi = poiData;
			audio = audioData;
			reviews = reviewData;
			languages = languageData;
			await guest.track('poi_view', { poiId: id });
			if (isQrAutoplay()) {
				await guest.track('poi_view_from_qr', { poiId: id, qrScanId: page.url.searchParams.get('qrScanId') });
			}
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không tải được POI.';
		} finally {
			loading = false;
			if (isQrAutoplay()) await attemptAutoplay();
		}
	}

	async function changeLanguage() {
		guest.setLang(selectedLang);
		audioLoading = true;
		error = null;
		try {
			const id = page.params.id;
			[poi, audio] = await Promise.all([
				api.get<PoiDto>(`/pois/${id}`, { lang: selectedLang }),
				api.get<NarrationDto[]>(`/pois/${id}/audio`, { lang: selectedLang })
			]);
			if (isQrAutoplay()) await attemptAutoplay();
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không tải được thuyết minh theo ngôn ngữ đã chọn.';
		} finally {
			audioLoading = false;
		}
	}

	async function submitReview() {
		if (!poi) return;
		message = null;
		try {
			await api.post(`/pois/${poi.id}/reviews`, { guestId: guest.guestId, rating, comment });
			comment = '';
			message = 'Đã gửi đánh giá. Nội dung sẽ hiển thị sau khi admin duyệt.';
		} catch (err) {
			error = err instanceof Error ? err.message : 'Không gửi được đánh giá.';
		}
	}

	function isQrAutoplay() {
		return page.url.searchParams.get('autoplay') === '1';
	}

	async function attemptAutoplay() {
		if (!playableAudio?.fileUrl) {
			autoplayTried = true;
			return;
		}

		autoplayBlocked = false;
		autoplayTried = true;
		await tick();
		if (!primaryAudio) return;

		try {
			primaryAudio.muted = false;
			await guest.track('audio_play_attempt', { poiId: poi?.id, language: selectedLang, source: 'qr' });
			await primaryAudio.play();
		} catch {
			autoplayBlocked = true;
		}
	}
</script>

{#if loading}
	<div class="card">Đang tải điểm dừng...</div>
{:else if error && !poi}
	<div class="card error">{error}</div>
{:else if poi}
	<section class="poi-hero">
		{#if poi.imageUrl}<img class="poi-hero-image" src={poi.imageUrl} alt={poi.name} />{/if}
		<div class="poi-hero-copy">
			<a class="button compact-button" href="/">Về bản đồ</a>
			<h1>{poi.name}</h1>
			<p>{poi.description ?? 'Điểm dừng chưa có mô tả.'}</p>
			<div class="actions touch-actions">
				<button class="secondary" onclick={() => guest.toggleFavorite(poi!.id)}>{guest.isFavorite(poi.id) ? 'Bỏ yêu thích' : 'Yêu thích'}</button>
				<select class="language-select" bind:value={selectedLang} onchange={() => void changeLanguage()} aria-label="Chọn ngôn ngữ thuyết minh">
					{#each languages as lang}
						<option value={lang.code}>{lang.name}</option>
					{/each}
				</select>
			</div>
		</div>
	</section>

	{#if error}<div class="card error">{error}</div>{/if}

	<div class="mobile-stack">
		<section class="card audio-panel">
			<div class="section-heading">
				<h2 class="panel-title">Audio thuyết minh</h2>
				{#if audioLoading}<span class="muted small">Đang tải...</span>{/if}
			</div>
			{#if audio.length === 0}
				<p class="muted">Chưa có audio được duyệt cho ngôn ngữ này.</p>
			{:else}
				{#if isQrAutoplay() && playableAudio?.fileUrl}
					<div class="autoplay-callout">
						<div>
							<strong>Thuyết minh QR</strong>
							<p class="muted small">Nếu trình duyệt chặn tự phát, chạm để nghe ngay.</p>
						</div>
						<button class="primary" type="button" onclick={() => void attemptAutoplay()}>Phát thuyết minh</button>
					</div>
				{:else if isQrAutoplay() && autoplayTried && !playableAudio?.fileUrl}
					<p class="muted">QR đã mở đúng điểm dừng, nhưng ngôn ngữ này chưa có audio sẵn sàng.</p>
				{/if}
				<div class="list">
					{#each audio as item}
						<article class="item audio-item">
							<header>
								<h3>{item.language?.toUpperCase() ?? selectedLang.toUpperCase()}</h3>
								<div class="actions compact-status"><StatusBadge value={item.audioStatus} /><StatusBadge value={item.approvalStatus} /></div>
							</header>
							<p>{item.text}</p>
							{#if item.generationError}<p class="error small">{item.generationError}</p>{/if}
							{#if item.fileUrl}
								{#if item.id === playableAudio?.id}
									<audio class="audio" controls preload="metadata" src={api.mediaUrl(item.fileUrl) ?? undefined} bind:this={primaryAudio}></audio>
								{:else}
									<audio class="audio" controls preload="metadata" src={api.mediaUrl(item.fileUrl) ?? undefined}></audio>
								{/if}
							{:else}
								<p class="muted small">Audio đang chờ tạo hoặc chưa sẵn sàng.</p>
							{/if}
						</article>
					{/each}
				</div>
				{#if autoplayBlocked}
					<p class="muted small">Trình duyệt cần bạn chạm nút phát để bắt đầu âm thanh.</p>
				{/if}
			{/if}
		</section>

		<section class="card info-panel">
			<h2 class="panel-title">Thông tin</h2>
			<div class="info-list">
				<p><strong>Địa điểm:</strong> {poi.shopName ?? 'Không thuộc shop'}</p>
				<p><strong>Địa chỉ:</strong> {poi.shopAddress ?? 'Đang cập nhật'}</p>
				<p><strong>Tọa độ:</strong> {poi.latitude}, {poi.longitude}</p>
				<p><strong>Thời lượng gợi ý:</strong> {poi.activeTime ?? 30} phút</p>
			</div>
		</section>

		<section class="card">
			<h2 class="panel-title">Đánh giá đã duyệt</h2>
			{#if reviews.length === 0}
				<p class="muted">Chưa có đánh giá hiển thị.</p>
			{:else}
				<div class="list">
					{#each reviews as review}
						<div class="item"><strong>{review.rating}/5</strong><p>{review.comment}</p><span class="small muted">{review.guestId}</span></div>
					{/each}
				</div>
			{/if}
		</section>

		<form class="card" onsubmit={(event) => { event.preventDefault(); void submitReview(); }}>
			<h2 class="panel-title">Gửi đánh giá</h2>
			<label>Điểm
				<select bind:value={rating}>
					<option value={5}>5</option><option value={4}>4</option><option value={3}>3</option><option value={2}>2</option><option value={1}>1</option>
				</select>
			</label>
			<label>Bình luận<textarea bind:value={comment} placeholder="Cảm nhận của bạn..."></textarea></label>
			<button class="primary full-width" type="submit">Gửi đánh giá</button>
			{#if message}<p class="success">{message}</p>{/if}
		</form>
	</div>
{/if}
