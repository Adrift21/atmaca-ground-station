// Flight analysis page (UC-20): Leaflet map and uPlot charts linked by one time cursor.
// Everything that follows the mouse runs here in the browser; the server is only called for a selected range
// (statistics from all samples) and when the cursor is pinned on the map, so moving the cursor needs no round trip.

const LIBRARIES = [
    '/libs/leaflet/leaflet.css',
    '/libs/uplot/uPlot.min.css',
    '/libs/leaflet/leaflet.js',
    '/libs/uplot/uPlot.iife.min.js'
];

const TONE_COLORS = { info: '#2B5FD9', warn: '#E07A00', ok: '#1E9E6A', bad: '#D64545', grey: '#6B7385' };
const FENCE_COLOR = '#E07A00';
const CURSOR_COLOR = '#D64545';
const GRID_STEPS = [5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000];
const METRES_PER_DEGREE = 111320;
const CHART_HEIGHT = 140;

const loading = new Map();

function load(url) {
    if (!loading.has(url)) {
        loading.set(url, new Promise((resolve, reject) => {
            const css = url.endsWith('.css');
            const element = document.createElement(css ? 'link' : 'script');
            if (css) {
                element.rel = 'stylesheet';
                element.href = url;
            } else {
                element.src = url;
            }
            element.onload = resolve;
            element.onerror = () => reject(new Error('Could not load ' + url));
            document.head.appendChild(element);
        }));
    }
    return loading.get(url);
}

/** "00:18.7" – the format of the event list. */
function flightTime(seconds) {
    const minutes = Math.floor(seconds / 60);
    const rest = seconds - minutes * 60;
    return String(minutes).padStart(2, '0') + ':' + rest.toFixed(1).padStart(4, '0');
}

/** "3:05" – axis ticks. */
function axisTime(seconds) {
    const minutes = Math.floor(seconds / 60);
    return minutes + ':' + String(Math.floor(seconds - minutes * 60)).padStart(2, '0');
}

/** Axis numbers with a dot and as many decimals as the tick spacing needs (not the browser locale: "23,8"). */
function axisValues(_, ticks) {
    const step = ticks.length > 1 ? Math.abs(ticks[1] - ticks[0]) : 1;
    const decimals = step >= 1 || step === 0 ? 0 : Math.min(3, Math.ceil(-Math.log10(step) - 1e-9));
    return ticks.map(v => v.toFixed(decimals));
}

/** Tooltip content as plain text: Leaflet would insert a string as HTML. */
function textTip(text) {
    const span = document.createElement('span');
    span.textContent = text;
    return span;
}

function formatValue(value) {
    return Math.abs(value) >= 100 ? value.toFixed(0) : value.toFixed(1);
}

/** Bounds of a circle without adding it to a map. */
function circleBounds(center, radius) {
    const dLat = radius / METRES_PER_DEGREE;
    const dLon = radius / (METRES_PER_DEGREE * Math.cos(center[0] * Math.PI / 180));
    return window.L.latLngBounds([center[0] - dLat, center[1] - dLon], [center[0] + dLat, center[1] + dLon]);
}

class FlightView {
    constructor(mapElement, chartsElement, data, options, dotnet) {
        this.data = data;
        this.options = options;
        this.dotnet = dotnet;
        this.t = data.telemetry;
        this.charts = [];
        this.pinned = null;    // sample index of the pinned cursor
        this.pinnedKey = null; // what was clicked to pin it: "event:3" or "sample:120"
        this.range = null;
        this.mapElement = mapElement;
        this.buildMap();
        if (this.t && chartsElement) {
            this.buildCharts(chartsElement);
        }
    }

    // ---------------------------------------------------------------- map

    buildMap() {
        const L = window.L;
        const d = this.data;
        const map = this.map = L.map(this.mapElement, { zoomSnap: 0.5 });
        this.home = [d.home.lat, d.home.lon];

        const tiles = L.tileLayer(this.options.tileUrl, { maxZoom: this.options.maxZoom, attribution: this.options.attribution });
        let loaded = 0;
        let failed = 0;
        tiles.on('tileload', () => loaded++);
        tiles.on('tileerror', () => {
            failed++;
            if (loaded === 0 && failed >= 4) {
                this.showGrid(tiles);
            }
        });
        // UC-20 20.0.E1: no tile at all (offline field laptop, blocked server) → plain metric grid.
        this.tileTimer = setTimeout(() => {
            if (loaded === 0) {
                this.showGrid(tiles);
            }
        }, 6000);
        L.control.scale({ imperial: false }).addTo(map);

        const bounds = L.latLngBounds([this.home]);
        const t = this.t;
        if (t) {
            // Added first, so it stays behind the path (an empty Leaflet path cannot be moved yet).
            this.rangeLine = L.polyline([], { color: '#1D2433', weight: 10, opacity: 0.16, interactive: false }).addTo(map);
            const n = t.time.length;
            let start = 0;
            for (let i = 1; i <= n; i++) {
                if (i === n || t.mode[i] !== t.mode[start]) {
                    // Each part ends at the first sample of the next mode, so the path has no gaps.
                    const points = [];
                    for (let j = start; j <= Math.min(i, n - 1); j++) {
                        points.push([t.latitude[j], t.longitude[j]]);
                    }
                    L.polyline(points, {
                        color: d.modeColors[t.mode[start]] ?? d.modeColors.UNKNOWN,
                        weight: 3.5,
                        lineCap: 'round',
                        lineJoin: 'round'
                    }).on('click', e => this.pinNearest(e.latlng)).addTo(map);
                    start = i;
                }
            }
            for (let i = 0; i < n; i++) {
                bounds.extend([t.latitude[i], t.longitude[i]]);
            }
        }

        if (d.fence) {
            L.circle(this.home, {
                radius: d.fence.radius, color: FENCE_COLOR, weight: 2, dashArray: '8 6', fill: false, interactive: false
            }).addTo(map);
            if (d.fence.release > 0) {
                L.circle(this.home, {
                    radius: d.fence.release, color: FENCE_COLOR, weight: 1.2, dashArray: '3 5', opacity: 0.8, fill: false,
                    interactive: false
                }).addTo(map);
            }
            if (d.fence.focus || !t) {
                bounds.extend(circleBounds(this.home, d.fence.radius));
            }
        }

        d.events.forEach((e, eventIndex) => {
            if (e.marker && e.lat != null && e.lon != null) {
                L.circleMarker([e.lat, e.lon], {
                    radius: 6, color: '#fff', weight: 2, fillColor: TONE_COLORS[e.tone] ?? TONE_COLORS.grey, fillOpacity: 1
                })
                    .bindTooltip(textTip(flightTime(e.time) + ' · ' + e.label))
                    .on('click', () => {
                        const pinned = this.selectEvent(eventIndex);
                        this.dotnet?.invokeMethodAsync('OnEventSelected', pinned ? eventIndex : null);
                    })
                    .addTo(map);
            }
        });

        L.marker(this.home, {
            icon: L.divIcon({ className: 'gs-map-home', html: 'H', iconSize: [22, 22] }),
            keyboard: false,
            zIndexOffset: 500
        }).bindTooltip(textTip(this.options.texts.home)).addTo(map);

        if (d.touchdown) {
            L.marker([d.touchdown.lat, d.touchdown.lon], {
                icon: L.divIcon({ className: 'gs-map-touchdown', html: '✕', iconSize: [18, 18] }),
                keyboard: false,
                zIndexOffset: 400
            }).bindTooltip(textTip(this.options.texts.touchdown)).addTo(map);
        }

        this.cursor = L.circleMarker(this.home, {
            radius: 7, color: CURSOR_COLOR, weight: 3, fillColor: '#fff', fillOpacity: 1, interactive: false
        });

        this.dataBounds = bounds;
        if (bounds.getNorthEast().equals(bounds.getSouthWest())) {
            map.setView(this.home, 17);
        } else {
            map.fitBounds(bounds.pad(0.08), { maxZoom: 19 });
        }
        tiles.addTo(map);
    }

    showGrid(tiles) {
        if (this.grid) {
            return;
        }
        const L = window.L;
        clearTimeout(this.tileTimer);
        this.map.removeLayer(tiles);
        this.mapElement.classList.add('gs-map-offline');

        const b = this.dataBounds;
        const cosLat = Math.cos(this.home[0] * Math.PI / 180);
        const span = Math.max(
            (b.getEast() - b.getWest()) * METRES_PER_DEGREE * cosLat,
            (b.getNorth() - b.getSouth()) * METRES_PER_DEGREE,
            20);
        const step = GRID_STEPS.find(s => span / s <= 8) ?? GRID_STEPS[GRID_STEPS.length - 1];
        const lines = Math.ceil(span / step) * 2 + 2;
        const dLat = step / METRES_PER_DEGREE;
        const dLon = step / (METRES_PER_DEGREE * cosLat);
        this.grid = L.layerGroup();
        for (let k = -lines; k <= lines; k++) {
            const style = { color: k === 0 ? '#B9C2D3' : '#DDE2EB', weight: 1, interactive: false };
            L.polyline([[this.home[0] + k * dLat, this.home[1] - lines * dLon], [this.home[0] + k * dLat, this.home[1] + lines * dLon]], style).addTo(this.grid);
            L.polyline([[this.home[0] - lines * dLat, this.home[1] + k * dLon], [this.home[0] + lines * dLat, this.home[1] + k * dLon]], style).addTo(this.grid);
        }
        this.grid.addTo(this.map);
        this.grid.eachLayer(layer => layer.bringToBack());

        const notice = L.control({ position: 'topright' });
        notice.onAdd = () => {
            const div = L.DomUtil.create('div', 'gs-map-notice');
            div.textContent = this.options.texts.tilesUnavailable.replace('{0}', step);
            return div;
        };
        notice.addTo(this.map);
    }

    moveCursor(index) {
        if (index == null || !this.t) {
            this.cursor.remove();
            return;
        }
        this.cursor.setLatLng([this.t.latitude[index], this.t.longitude[index]]);
        if (!this.map.hasLayer(this.cursor)) {
            this.cursor.addTo(this.map);
        }
    }

    pinNearest(latlng) {
        const t = this.t;
        const cosLat = Math.cos(latlng.lat * Math.PI / 180);
        let best = 0;
        let bestDistance = Infinity;
        for (let i = 0; i < t.time.length; i++) {
            const dy = t.latitude[i] - latlng.lat;
            const dx = (t.longitude[i] - latlng.lng) * cosLat;
            const distance = dx * dx + dy * dy;
            if (distance < bestDistance) {
                bestDistance = distance;
                best = i;
            }
        }
        const key = 'sample:' + best;
        if (this.pinnedKey === key) {
            this.unpin();
        } else {
            this.pin(best, key);
        }
        // A point of the path is no event of the list.
        this.dotnet?.invokeMethodAsync('OnEventSelected', null);
    }

    // ---------------------------------------------------------------- charts

    buildCharts(container) {
        const uPlot = window.uPlot;
        const t = this.t;
        const syncKey = 'flight-' + Math.random().toString(36).slice(2);
        container.innerHTML = '';

        for (const def of this.data.charts) {
            const cell = document.createElement('div');
            cell.className = 'gs-chart';
            const head = document.createElement('div');
            head.className = 'gs-chart-head';
            const title = document.createElement('span');
            title.className = 'gs-chart-title';
            title.textContent = def.title + ' [' + def.unit + ']';
            const value = document.createElement('span');
            value.className = 'gs-chart-value';
            head.append(title, value);
            const plot = document.createElement('div');
            cell.append(head, plot);
            container.appendChild(cell);

            const axis = {
                stroke: '#8A93A6',
                grid: { stroke: '#EEF1F6', width: 1 },
                ticks: { show: false },
                font: '11px Inter, "Segoe UI", Arial, sans-serif'
            };
            const u = new uPlot({
                width: Math.max(200, cell.clientWidth),
                height: CHART_HEIGHT,
                legend: { show: false },
                padding: [6, 10, 0, 0],
                scales: { x: { time: false } },
                cursor: {
                    sync: { key: syncKey },
                    y: false, // a horizontal line means nothing in the other synced charts
                    drag: { x: true, y: false, setScale: false },
                    points: { size: 7, fill: def.color },
                    bind: { dblclick: () => null }
                },
                axes: [
                    { ...axis, space: 55, values: (_, ticks) => ticks.map(axisTime) },
                    { ...axis, size: 46, values: axisValues }
                ],
                series: [{}, { stroke: def.color, width: 1.6, points: { show: false } }],
                hooks: {
                    setCursor: [chart => this.onCursor(chart)],
                    setSelect: [chart => this.onSelect(chart)],
                    draw: [chart => this.drawMarks(chart)]
                }
            }, [t.time, t[def.key]], plot);
            u.gs = { def, value };
            u.over.addEventListener('dblclick', () => this.resetZoom(true));
            this.charts.push(u);
        }

        this.resizeObserver = new ResizeObserver(() => this.resize());
        this.resizeObserver.observe(container);
    }

    onCursor(chart) {
        const index = chart.cursor.idx ?? this.pinned;
        chart.gs.value.textContent = index == null
            ? ''
            : formatValue(chart.data[1][index]) + ' ' + chart.gs.def.unit + ' · ' + flightTime(this.t.time[index]);
        // Synced charts all report the same index; the map follows the first one only.
        if (chart === this.charts[0]) {
            this.moveCursor(index);
        }
    }

    onSelect(chart) {
        const select = chart.select;
        if (this.selecting || select.width < 3) {
            return;
        }
        const min = chart.posToVal(select.left, 'x');
        const max = chart.posToVal(select.left + select.width, 'x');
        this.selecting = true;
        for (const c of this.charts) {
            c.setSelect({ left: 0, top: 0, width: 0, height: 0 }, false);
        }
        this.selecting = false;
        this.zoom(min, max);
        this.dotnet?.invokeMethodAsync('OnRangeSelected', min, max);
    }

    zoom(min, max) {
        const L = window.L;
        const t = this.t;
        this.range = [min, max];
        for (const c of this.charts) {
            c.setScale('x', { min, max });
        }
        const points = [];
        for (let i = 0; i < t.time.length; i++) {
            if (t.time[i] >= min && t.time[i] <= max) {
                points.push([t.latitude[i], t.longitude[i]]);
            }
        }
        this.rangeLine.setLatLngs(points);
        if (points.length > 0) {
            const rangeBounds = L.latLngBounds(points);
            if (!this.map.getBounds().contains(rangeBounds)) {
                this.map.fitBounds(rangeBounds.pad(0.2), { maxZoom: 19 });
            }
        }
    }

    resetZoom(notify) {
        if (!this.t) {
            return;
        }
        const t = this.t;
        this.range = null;
        this.rangeLine.setLatLngs([]);
        for (const c of this.charts) {
            c.setScale('x', { min: t.time[0], max: t.time[t.time.length - 1] });
        }
        if (notify) {
            this.dotnet?.invokeMethodAsync('OnRangeCleared');
        }
    }

    drawMarks(chart) {
        const { ctx, bbox } = chart;
        const ratio = window.devicePixelRatio || 1;
        const line = (time, color, dash, width) => {
            const x = Math.round(chart.valToPos(time, 'x', true));
            if (x < bbox.left || x > bbox.left + bbox.width) {
                return;
            }
            ctx.strokeStyle = color;
            ctx.lineWidth = width * ratio;
            ctx.setLineDash(dash.map(v => v * ratio));
            ctx.beginPath();
            ctx.moveTo(x + 0.5, bbox.top);
            ctx.lineTo(x + 0.5, bbox.top + bbox.height);
            ctx.stroke();
        };

        ctx.save();
        for (const e of this.data.events) {
            if (e.marker) {
                line(e.time, (TONE_COLORS[e.tone] ?? TONE_COLORS.grey) + '70', [], 1);
            }
        }
        if (this.pinned != null) {
            line(this.t.time[this.pinned], CURSOR_COLOR, [4, 3], 1.4);
        }
        ctx.restore();
    }

    resize() {
        for (const c of this.charts) {
            const width = Math.max(200, c.root.parentElement.clientWidth);
            if (width !== c.width) {
                c.setSize({ width, height: CHART_HEIGHT });
            }
        }
        this.map.invalidateSize();
    }

    // ---------------------------------------------------------------- called from .NET

    /**
     * Event marker on the map or row of the event list: pins the cursor at the event (red line on the charts, red
     * circle on the map). The same event again removes the pin. Returns whether the event is pinned now.
     */
    selectEvent(eventIndex) {
        const key = 'event:' + eventIndex;
        if (this.pinnedKey === key) {
            this.unpin();
            return false;
        }
        const t = this.t;
        if (!t) {
            this.pinnedKey = key; // demo flight without samples: only the list shows the selection
            return true;
        }
        this.pin(this.nearestIndex(this.data.events[eventIndex].time), key);
        return true;
    }

    /** Index of the drawn sample closest to a flight time. */
    nearestIndex(time) {
        const t = this.t;
        let lo = 0;
        let hi = t.time.length - 1;
        while (lo < hi) {
            const mid = (lo + hi) >> 1;
            if (t.time[mid] < time) {
                lo = mid + 1;
            } else {
                hi = mid;
            }
        }
        return lo > 0 && Math.abs(t.time[lo - 1] - time) <= Math.abs(t.time[lo] - time) ? lo - 1 : lo;
    }

    pin(index, key) {
        const t = this.t;
        this.pinned = index;
        this.pinnedKey = key;
        if (this.range && (t.time[index] < this.range[0] || t.time[index] > this.range[1])) {
            this.resetZoom(true);
        }
        this.refreshCursor();
        const position = window.L.latLng(t.latitude[index], t.longitude[index]);
        if (!this.map.getBounds().contains(position)) {
            this.map.panTo(position);
        }
    }

    unpin() {
        this.pinned = null;
        this.pinnedKey = null;
        if (this.t) {
            this.refreshCursor();
        }
    }

    refreshCursor() {
        for (const c of this.charts) {
            c.redraw(false);
            this.onCursor(c);
        }
        this.moveCursor(this.pinned);
    }

    dispose() {
        clearTimeout(this.tileTimer);
        this.resizeObserver?.disconnect();
        for (const c of this.charts) {
            c.destroy();
        }
        this.charts = [];
        this.map.remove();
        this.mapElement.classList.remove('gs-map-offline');
        this.dotnet = null;
    }
}

export async function create(mapElement, chartsElement, data, options, dotnet) {
    await Promise.all(LIBRARIES.map(load));
    return new FlightView(mapElement, chartsElement, data, options, dotnet);
}
