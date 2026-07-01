# Culinary Tourism System Frontend

SvelteKit frontend for the Quận 4 culinary tourism platform. API requests use the same browser origin and Vite proxies `/api` to `http://127.0.0.1:5117`.

## Local development

Start the backend on port 5117, then run:

```powershell
npm.cmd install
npm.cmd run dev -- --host 0.0.0.0 --port 5173
```

Open `http://localhost:5173` on the development PC. A phone can open the LAN address, but browser GPS normally requires trusted HTTPS.

## Phone GPS with Cloudflare Quick Tunnel

Install `cloudflared`, keep Vite running, then expose only the frontend:

```powershell
cloudflared tunnel --url http://localhost:5173
```

If `cloudflared` is installed inside WSL, run it from PowerShell with:

```powershell
wsl cloudflared tunnel --url http://localhost:5173
```

If your WSL distribution does not mirror Windows networking, replace `localhost` with the Windows host address visible from that distribution.

Open the generated `https://*.trycloudflare.com` URL on the phone. API and audio requests pass through the Vite proxy to the local backend, avoiding mixed HTTP/HTTPS content.

Quick Tunnel hostnames change each run. QR images use the current browser origin through the backend-provided `scanPath`, so regenerate or print them from the active tunnel session.

## QR location tracking

- A valid QR scan creates a pseudonymous 30-minute location session.
- The browser requests location permission and uses low-accuracy, movement-throttled updates.
- Tracking pauses in hidden tabs and stops automatically at expiry.
- The public map's location button works without QR, but local-only positions are not uploaded.
- Admin location monitoring is available in the QR tab.

The backend schema changed. Reset the Postgres volume before testing:

```powershell
cd <backend-repo>\docker\postgres
docker compose down -v
docker compose up -d
```

## Verification

```powershell
npm.cmd run check
npm.cmd run build
```
