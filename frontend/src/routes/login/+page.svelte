<script lang="ts">
	import { goto } from '$app/navigation';
	import { auth } from '$lib/state/auth.svelte';
	import { LogIn } from '@lucide/svelte';
	let username = $state(''), password = $state(''), error = $state<string | null>(null);
	async function login() {
		error = null;
		try { await auth.login(username, password); await goto(auth.isAdmin ? '/admin' : auth.isVendor ? '/vendor' : '/'); }
		catch (err) { error = err instanceof Error ? err.message : 'Đăng nhập thất bại.'; }
	}
</script>
<div class="auth-shell">
	<section class="auth-heading"><span class="auth-icon"><LogIn size={24} /></span><div><span class="eyebrow">Tài khoản hệ thống</span><h1>Đăng nhập</h1><p>Truy cập khu vực quản lý dành cho đối tác và quản trị viên.</p></div></section>
	<form class="auth-form" onsubmit={(event) => { event.preventDefault(); void login(); }}>
		<label>Tên đăng nhập<input bind:value={username} autocomplete="username" required /></label>
		<label>Mật khẩu<input bind:value={password} type="password" autocomplete="current-password" required /></label>
		<button class="primary full-width" type="submit" disabled={auth.loading || !username || !password}>{auth.loading ? 'Đang đăng nhập...' : 'Đăng nhập'}</button>
		<a class="text-link" href="/register">Đăng ký trở thành đối tác</a>
		{#if error || auth.error}<p class="notice error">{error ?? auth.error}</p>{/if}
	</form>
</div>
