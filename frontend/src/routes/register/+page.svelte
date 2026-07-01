<script lang="ts">
	import { api } from '$lib/api/client';
	import { Store } from '@lucide/svelte';
	let username = $state(''), fullName = $state(''), email = $state(''), password = $state('');
	let message = $state<string | null>(null), error = $state<string | null>(null);
	async function register() {
		message = null; error = null;
		try { await api.post('/auth/register', { username, fullName, email, password }); message = 'Đã gửi đăng ký. Chúng tôi sẽ thông báo sau khi tài khoản được duyệt.'; }
		catch (err) { error = err instanceof Error ? err.message : 'Không gửi được đăng ký.'; }
	}
</script>
<div class="auth-shell register-shell">
	<section class="auth-heading"><span class="auth-icon"><Store size={24} /></span><div><span class="eyebrow">Dành cho cơ sở kinh doanh</span><h1>Đăng ký đối tác</h1><p>Quản lý địa điểm, nội dung giới thiệu và thuyết minh đa ngôn ngữ.</p></div></section>
	<form class="auth-form" onsubmit={(event) => { event.preventDefault(); void register(); }}>
		<div class="form-grid"><label>Tên đăng nhập<input bind:value={username} autocomplete="username" required /></label><label>Họ và tên<input bind:value={fullName} autocomplete="name" required /></label><label>Email<input bind:value={email} type="email" autocomplete="email" required /></label><label>Mật khẩu<input bind:value={password} type="password" autocomplete="new-password" minlength="8" required /><span class="muted small">Tối thiểu 8 ký tự.</span></label></div>
		<button class="primary full-width" type="submit">Gửi đăng ký</button><a class="text-link" href="/login">Đã có tài khoản? Đăng nhập</a>
		{#if message}<p class="notice success">{message}</p>{/if}{#if error}<p class="notice error">{error}</p>{/if}
	</form>
</div>
