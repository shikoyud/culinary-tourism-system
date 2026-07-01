<script lang="ts">
	import { onMount } from 'svelte';
	import maplibregl, { type StyleSpecification } from 'maplibre-gl';
	import 'maplibre-gl/dist/maplibre-gl.css';
	import type { QrLiveLocationDto } from '$lib/types/api';

	const style: StyleSpecification = {
		version: 8,
		sources: { osm: { type: 'raster', tiles: ['https://a.tile.openstreetmap.org/{z}/{x}/{y}.png', 'https://b.tile.openstreetmap.org/{z}/{x}/{y}.png'], tileSize: 256, attribution: '&copy; OpenStreetMap contributors' } },
		layers: [{ id: 'osm', type: 'raster', source: 'osm' }]
	};

	let { locations = [] }: { locations?: QrLiveLocationDto[] } = $props();
	let container: HTMLDivElement;
	let map: maplibregl.Map | null = null;
	let markers: maplibregl.Marker[] = [];
	let loaded = false;

	function render() {
		if (!map || !loaded) return;
		markers.forEach((marker) => marker.remove());
		const positioned = locations.filter((item) => item.latitude != null && item.longitude != null);
		markers = positioned.map((item) => {
			const element = document.createElement('div');
			element.className = `device-location-marker${item.isActiveNow ? ' active' : ''}`;
			const text = `${item.deviceSummary ?? 'Thiết bị'} · ${item.targetLabel ?? item.targetType ?? 'QR'} · ±${Math.round(item.accuracyMeters ?? 0)} m`;
			return new maplibregl.Marker({ element })
				.setLngLat([Number(item.longitude), Number(item.latitude)])
				.setPopup(new maplibregl.Popup({ offset: 16 }).setText(text))
				.addTo(map!);
		});
		if (positioned.length === 1) map.flyTo({ center: [Number(positioned[0].longitude), Number(positioned[0].latitude)], zoom: 15 });
		else if (positioned.length > 1) {
			const bounds = new maplibregl.LngLatBounds();
			positioned.forEach((item) => bounds.extend([Number(item.longitude), Number(item.latitude)]));
			map.fitBounds(bounds, { padding: 48, maxZoom: 16 });
		}
	}

	onMount(() => {
		map = new maplibregl.Map({ container, style, center: [106.706, 10.761], zoom: 14 });
		map.addControl(new maplibregl.NavigationControl(), 'top-right');
		map.on('load', () => { loaded = true; render(); });
		return () => map?.remove();
	});

	$effect(() => { locations; render(); });
</script>

<div class="map admin-location-map" bind:this={container}></div>
