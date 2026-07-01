<script lang="ts">
	let { value }: { value: string | boolean | null | undefined } = $props();

	const raw = $derived(String(value ?? 'Chưa rõ'));
	const normalized = $derived(raw.toLowerCase());
	const label = $derived(
		value === true
			? 'Hoạt động'
			: value === false
				? 'Tắt'
				: normalized === 'queued'
					? 'Đang chờ'
					: normalized === 'generating'
						? 'Đang tạo'
						: normalized === 'failed'
							? 'Lỗi'
							: normalized === 'ready'
								? 'Sẵn sàng'
								: normalized === 'approved'
									? 'Đã duyệt'
					: normalized === 'pending'
						? 'Chờ duyệt'
						: normalized === 'online'
							? 'Trực tuyến'
							: normalized === 'offline'
								? 'Ngoại tuyến'
								: normalized === 'granted'
									? 'Đã cấp quyền'
									: normalized === 'denied'
										? 'Đã từ chối'
										: normalized === 'unavailable'
											? 'Không khả dụng'
											: normalized === 'stopped'
												? 'Đã dừng'
												: normalized === 'expired'
													? 'Đã hết hạn'
													: normalized === 'visible'
														? 'Đang hiển thị'
														: normalized === 'hidden'
															? 'Đang ẩn'
															: normalized === 'locked'
																? 'Đã khóa'
							: raw
	);
	const tone = $derived(
		['approved', 'ready', 'active', 'online', 'granted', 'visible', 'hoạt động', 'true'].includes(normalized)
			? 'good'
			: ['pending', 'queued', 'generating', 'generation_requested', 'chờ duyệt', 'đang chờ', 'đang tạo'].includes(normalized)
				? 'warn'
				: ['rejected', 'inactive', 'failed', 'offline', 'denied', 'unavailable', 'stopped', 'expired', 'hidden', 'locked', 'false', 'tắt', 'lỗi'].includes(normalized)
					? 'bad'
					: 'neutral'
	);
</script>

<span class="badge {tone}">{label}</span>
