<script lang="ts">
	import { onMount } from 'svelte';
	import maplibregl, { type LngLatBoundsLike, type StyleSpecification } from 'maplibre-gl';
	import 'maplibre-gl/dist/maplibre-gl.css';
	import type { PoiDto } from '$lib/types/api';
	import { touristLocation } from '$lib/state/location.svelte';
	import { LocateFixed } from '@lucide/svelte';

	const rasterStyle: StyleSpecification = {
		version: 8,
		sources: {
			osm: {
				type: 'raster',
				tiles: [
					'https://a.tile.openstreetmap.org/{z}/{x}/{y}.png',
					'https://b.tile.openstreetmap.org/{z}/{x}/{y}.png',
					'https://c.tile.openstreetmap.org/{z}/{x}/{y}.png'
				],
				tileSize: 256,
				attribution: '&copy; OpenStreetMap contributors'
			}
		},
		layers: [
			{
				id: 'osm',
				type: 'raster',
				source: 'osm'
			}
		]
	};

	let { pois = [], selectedId = null }: { pois?: PoiDto[]; selectedId?: string | null } = $props();
	let container: HTMLDivElement;
	let map: maplibregl.Map | null = null;
	let markers: maplibregl.Marker[] = [];
	let userMarker: maplibregl.Marker | null = null;
	let hasLoaded = false;

	function fitToPois() {
		if (!map || pois.length === 0) return;
		if (pois.length === 1) {
			map.flyTo({ center: [Number(pois[0].longitude), Number(pois[0].latitude)], zoom: 15, essential: true });
			return;
		}
		const bounds = pois.reduce((acc, poi) => {
			acc.extend([Number(poi.longitude), Number(poi.latitude)]);
			return acc;
		}, new maplibregl.LngLatBounds([Number(pois[0].longitude), Number(pois[0].latitude)], [Number(pois[0].longitude), Number(pois[0].latitude)]));
		map.fitBounds(bounds as LngLatBoundsLike, { padding: 56, maxZoom: 15, duration: 600 });
	}

	function renderMarkers() {
		if (!map || !hasLoaded) return;
		markers.forEach((marker) => marker.remove());
		markers = pois.map((poi) => {
			const element = document.createElement('button');
			element.className = `map-marker${selectedId === poi.id ? ' active' : ''}`;
			element.title = poi.name;
			element.type = 'button';
			element.onclick = () => window.dispatchEvent(new CustomEvent('select-poi', { detail: poi.id }));
			return new maplibregl.Marker({ element })
				.setLngLat([Number(poi.longitude), Number(poi.latitude)])
				.setPopup(new maplibregl.Popup({ offset: 18 }).setHTML(`<strong>${poi.name}</strong><br>${poi.shopName ?? ''}`))
				.addTo(map!);
		});
		fitToPois();
	}

	function renderUserLocation() {
		if (!map || !hasLoaded || !touristLocation.position) return;
		const point = touristLocation.position;
		if (!userMarker) {
			const element = document.createElement('div');
			element.className = 'user-location-marker';
			userMarker = new maplibregl.Marker({ element })
				.setPopup(new maplibregl.Popup({ offset: 16 }).setText(`Vị trí của bạn · ±${Math.round(point.accuracy)} m`))
				.addTo(map);
		}
		userMarker.setLngLat([point.longitude, point.latitude]);
		userMarker.getPopup().setText(`Vị trí của bạn · ±${Math.round(point.accuracy)} m`);
	}

	function locateMe() {
		if (touristLocation.position && map) {
			map.flyTo({ center: [touristLocation.position.longitude, touristLocation.position.latitude], zoom: 16, essential: true });
			return;
		}
		touristLocation.locateOnce();
	}

	onMount(() => {
		map = new maplibregl.Map({
			container,
			style: rasterStyle,
			center: [106.706, 10.761],
			zoom: 14,
		});
		map.addControl(new maplibregl.NavigationControl({ visualizePitch: true }), 'top-right');
		map.on('load', () => {
			hasLoaded = true;
			map?.resize();
			renderMarkers();
			renderUserLocation();
		});
		setTimeout(() => map?.resize(), 150);
		return () => {
			userMarker?.remove();
			map?.remove();
		};
	});

	$effect(() => {
		pois;
		selectedId;
		renderMarkers();
		if (selectedId && map && hasLoaded) {
			const selected = pois.find((poi) => poi.id === selectedId);
			if (selected) {
				map.flyTo({ center: [Number(selected.longitude), Number(selected.latitude)], zoom: Math.max(map.getZoom(), 15), essential: true });
			}
		}
	});

	$effect(() => {
		touristLocation.position;
		renderUserLocation();
		if (touristLocation.position && map && hasLoaded) {
			map.flyTo({ center: [touristLocation.position.longitude, touristLocation.position.latitude], zoom: Math.max(map.getZoom(), 15), essential: true });
		}
	});
</script>

<div class="map-shell">
	<div class="map" bind:this={container}></div>
	<button class="map-locate-button" type="button" onclick={locateMe} title="Vị trí của tôi" aria-label="Vị trí của tôi"><LocateFixed size={20} /></button>
	{#if touristLocation.error}<div class="map-location-error">{touristLocation.error}</div>{/if}
</div>

