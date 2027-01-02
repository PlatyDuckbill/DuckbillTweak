"use strict";

async function loadCrystalItemIndex() {
    const response = await fetch(chrome.runtime.getURL("kr-item-index.json.gz"));
    if (!response.ok || !response.body) throw new Error("한국 게임 아이템 색인을 열 수 없습니다.");
    const content = response.body.pipeThrough(new DecompressionStream("gzip"));
    return new Response(content).json();
}

async function linkedCrystalItems(names, index) {
    const resolved = [];
    const encoder = new TextEncoder();
    for (const name of new Set(names)) {
        const hash = await crypto.subtle.digest("SHA-256", encoder.encode(name));
        const digest = Array.from(new Uint8Array(hash, 0, 16), byte => byte.toString(16).padStart(2, "0")).join("").toUpperCase();
        const id = index[digest];
        resolved.push([validId(id) ? id : null, name]);
    }
    if (resolved.some(([id]) => id === null)) {
        const row = { items: [], names: {} };
        if (resolved.length > 1) row.pending = resolved.map(([item, name]) => ({ item, name }));
        return row;
    }
    return { items: [...new Set(resolved.map(([id]) => id))], names: Object.fromEntries(resolved) };
}

async function matchCrystalDetail(detail, index) {
    const exception = namedFilterException(detail.name) ??
        detail.components.map(namedFilterException).find(Boolean);
    if (exception) return { name: detail.name, items: [], exception, detailChecked: crystalDetailRevision };
    return { name: detail.name, ...await linkedCrystalItems(detail.components, index), detailChecked: crystalDetailRevision };
}
