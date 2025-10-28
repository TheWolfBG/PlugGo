const appMarkers = new Map(); // id -> marker
const appIcon = pinSvg('#0d6efd'); // различен цвят за App (сини), Google остава зелено

async function fetchAppStationsForBounds(bounds) {
    const ne = bounds.getNorthEast(), sw = bounds.getSouthWest();
    const source = document.getElementById('source-filter').value; // both|google|app
    const url = `/api/stations?north=${ne.lat()}&south=${sw.lat()}&east=${ne.lng()}&west=${sw.lng()}&source=${encodeURIComponent(source)}`;
    const res = await fetch(url);
    if (!res.ok) return [];
    return await res.json();
}

function syncAppMarkers(list) {
    // показваме новите, махаме старите извън списъка
    const keep = new Set(list.map(x => x.id));
    // remove gone
    for (const [id, m] of appMarkers.entries()) {
        if (!keep.has(id)) { m.setMap(null); appMarkers.delete(id); }
    }
    // add/update
    for (const s of list) {
        let m = appMarkers.get(s.id);
        const pos = new google.maps.LatLng(s.lat, s.lng);
        if (!m) {
            m = new google.maps.Marker({
                position: pos, map, title: s.name,
                icon: { url: appIcon, scaledSize: new google.maps.Size(36, 36), anchor: new google.maps.Point(18, 36) }
            });
            const info = new google.maps.InfoWindow({
                content:
                    `<div style="min-width:240px">
           <h6 style="margin:0 0 6px 0">${s.name}</h6>
           <div><strong>Адрес:</strong> ${s.addr || '—'}</div>
           ${s.opening ? `<div><strong>Работно време:</strong> ${s.opening}</div>` : ''}
           ${s.connectors ? `<div><strong>Конектори:</strong> ${s.connectors}</div>` : ''}
           <div class="mt-1"><span class="badge bg-primary">App</span></div>
         </div>`});
            m.addListener('click', () => info.open({ map, anchor: m }));
            appMarkers.set(s.id, m);
        } else {
            m.setPosition(pos);
        }
    }
}
