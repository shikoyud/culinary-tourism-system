<script lang="ts">
	import '../app.css';
	import favicon from '$lib/assets/favicon.svg';
	import { onMount } from 'svelte';
	import { page } from '$app/state';
	import { auth } from '$lib/state/auth.svelte';
	import { guest } from '$lib/state/guest.svelte';
	import { touristLocation } from '$lib/state/location.svelte';
	import { Compass, Heart, LayoutDashboard, LogIn, LogOut, MapPin, QrCode, Store } from '@lucide/svelte';

	let { children } = $props();
	const path = $derived(page.url.pathname);

	onMount(() => {
		void auth.init();
		guest.init();
		touristLocation.init();
	});

	function active(href: string) {
		return path === href || (href !== '/' && path.startsWith(href));
	}
</script>

<svelte:head>
	<link rel="icon" href={favicon} />
	<title>Du lịch ẩm thực Quận 4</title>
</svelte:head>

<div class="app-shell">
	<header class="topbar">
		<a class="brand" href="/">
			<span class="brand-mark"><MapPin size={20} /></span>
			<span>Ẩm thực Quận 4</span>
		</a>
		<nav class="nav" aria-label="Điều hướng chính">
			<a class:active={active('/')} href="/"><Compass size={16} /> Khám phá</a>
			<a class:active={active('/favorites')} href="/favorites"><Heart size={16} /> Yêu thích</a>
			<a class:active={active('/qr')} href="/qr"><QrCode size={16} /> Quét QR</a>
			{#if auth.isVendor}
				<a class:active={active('/vendor')} href="/vendor"><Store size={16} /> Đối tác</a>
			{/if}
			{#if auth.isAdmin}
				<a class:active={active('/admin')} href="/admin"><LayoutDashboard size={16} /> Quản trị</a>
			{/if}
			{#if auth.isAuthenticated}
				<button onclick={() => auth.logout()}><LogOut size={16} /> {auth.user?.username}</button>
			{:else}
				<a class:active={active('/login')} href="/login"><LogIn size={16} /> Đăng nhập</a>
			{/if}
		</nav>
	</header>
	{#if touristLocation.status === 'requesting' || touristLocation.status === 'granted'}
		<div class="location-sharing" role="status">
			<span class:active={touristLocation.status === 'granted'} class="location-dot"></span>
			<span>{touristLocation.status === 'granted' ? 'Đang chia sẻ vị trí tiết kiệm pin' : 'Đang xin quyền vị trí...'}</span>
			<button type="button" onclick={() => void touristLocation.stop()}>Dừng</button>
		</div>
	{/if}
	<main>
		{@render children()}
	</main>
</div>
