"use strict";

const fixedCatalogCategories = ["use", "item_sub1", "service", "service_sub1", "service_sub2",
    "service_sub3", "service_sub4", "service_sub5", "costume", "costume_sub1", "costume_sub2",
    "costume_sub3", "costume_sub5", "costume_sub6", "item_sub2", "item_sub3", "item_sub4",
    "item_sub5", "item_sub6", "item_sub7", "item_sub8", "item_sub10"];
const catalogPageLimit = 180;
const catalogProductLimit = 15000;

async function waitForCatalogPage(tabId, url, signal) {
    await chrome.tabs.update(tabId, { url: url + crystalScanHash });
    const end = Date.now() + 20000;
    let problem = "";
    do {
        signal.throwIfAborted();
        const tab = await chrome.tabs.get(tabId);
        if (tab.status === "complete") {
            try {
                const reply = await chrome.tabs.sendMessage(tabId, { action: "scan-public-listing", url }, { frameId: 0 });
                if (reply?.result) return reply.result;
                problem = reply?.error || problem;
            } catch (error) { problem = error.message; }
        }
        await catalogPause(250);
    } while (Date.now() < end);
    throw new Error(problem || "공개 카테고리가 열리지 않았습니다.");
}

async function discoverCatalog(tabId, report, publish, signal) {
    const products = new Map();
    const pending = [crystalShopRoot, ...fixedCatalogCategories.map(path => crystalShopRoot + "item/" + path)];
    const seen = new Set(pending);
    let read = 0;
    let unconfirmed = 0;
    let failedInARow = 0;
    const discovered = [];
    for (; read < pending.length && read < catalogPageLimit && products.size < catalogProductLimit; read++) {
        signal.throwIfAborted();
        report(`카테고리 ${read + 1}/${pending.length} · 상품 ${products.size}개 찾음`);
        try {
            const page = await waitForCatalogPage(tabId, pending[read], signal);
            failedInARow = 0;
            if (page.unconfirmed) unconfirmed++;
            for (const [id, name, exception, category] of page.products) {
                if (!validId(id)) continue;
                const previous = products.get(id);
                if (!previous || (!previous.exception && exception) || (!previous.category && category)) {
                    const row = { name: previous?.name ?? name, items: [], exception: previous?.exception ?? exception,
                        category: previous?.category ?? category };
                    products.set(id, row);
                    discovered.push([id, row]);
                }
                if (products.size >= catalogProductLimit) break;
            }
            for (const address of page.categories) {
                const url = catalogCategory(address);
                if (!url || seen.has(url)) continue;
                seen.add(url);
                pending.push(url);
            }
        } catch (error) {
            signal.throwIfAborted();
            // Closing the scan tab stops the run rather than treating every remaining page as empty.
            await chrome.tabs.get(tabId);
            unconfirmed++;
            if (++failedInARow >= 3) { read++; break; }
        }
        if (read === 0 && discovered.length && discovered.length < 50)
            await publish(Object.fromEntries(discovered.splice(0)));
        while (discovered.length >= 50) await publish(Object.fromEntries(discovered.splice(0, 50)));
    }
    if (discovered.length) await publish(Object.fromEntries(discovered));
    return { products, unconfirmed: unconfirmed + pending.length - read };
}

async function readCrystalDetail(tabId, id, index) {
    const reply = await chrome.tabs.sendMessage(tabId, { action: "scan-public-detail", id }, { frameId: 0 });
    if (reply?.error) throw new Error(reply.error);
    const detail = reply?.result;
    if (!detail || detail.limited) return detail;
    return matchCrystalDetail(detail, index);
}

async function scanCrystalCatalog({ signal, report, publish }) {
    const tab = await chrome.tabs.create({ active: false, url: crystalShopRoot + crystalScanHash });
    const close = () => { void chrome.tabs.remove(tab.id).catch(() => {}); };
    signal.addEventListener("abort", close, { once: true });
    try {
        const discovery = await discoverCatalog(tab.id, report, publish, signal);
        signal.throwIfAborted();
        if (!discovery.products.size) throw new Error("공개 상품 목록을 읽지 못했습니다. 크리스탈샵 탭에서 이 확장의 사이트 액세스 설정을 확인하세요.");
        await waitForCatalogPage(tab.id, crystalShopRoot, signal);
        return await linkCrystalCatalog(tab.id, discovery, { signal, report, publish });
    } finally {
        signal.removeEventListener("abort", close);
        await chrome.tabs.remove(tab.id).catch(() => {});
    }
}

async function linkCrystalCatalog(tabId, discovery, { signal, report, publish }) {
    const entries = [...discovery.products];

    let index;
    try { index = await loadCrystalItemIndex(); }
    catch { return { found: entries.length, unconfirmed: discovery.unconfirmed, detailFailures: entries.length, indexUnavailable: true }; }
    let cursor = 0;
    let completed = 0;
    let linked = 0;
    let excluded = 0;
    let detailFailures = 0;
    let limited = false;
    let nextRequest = 0;
    while (cursor < entries.length && !limited) {
        signal.throwIfAborted();
        const batch = entries.slice(cursor, cursor + 24);
        cursor += batch.length;
        const updated = {};
        let offset = 0;
        async function worker() {
            while (offset < batch.length && !limited) {
                signal.throwIfAborted();
                const [id, row] = batch[offset++];
                if (row.exception) { completed++; excluded++; continue; }
                if (crystalCatalog[crystalProductAliases[id] ?? id]) { completed++; linked++; continue; }
                const delay = Math.max(0, nextRequest - Date.now());
                nextRequest = Date.now() + delay + 260;
                if (delay > 0) await catalogPause(delay);
                signal.throwIfAborted();
                try {
                    const detail = await readCrystalDetail(tabId, id, index);
                    if (detail?.limited) limited = true;
                    else if (detail) {
                        updated[id] = detail;
                        if (detail.items.length) linked++;
                        if (detail.exception) excluded++;
                    } else detailFailures++;
                } catch (error) {
                    signal.throwIfAborted();
                    detailFailures++;
                }
                completed++;
                report(`상품 구성 확인 ${completed}/${entries.length} · 아이템 연결 ${linked}개`);
            }
        }
        const outcomes = await Promise.allSettled([worker(), worker(), worker()]);
        if (Object.keys(updated).length) await publish(updated, true);
        const failure = outcomes.find(outcome => outcome.status === "rejected");
        if (failure) throw failure.reason;
    }
    return { found: entries.length, linked, excluded, unconfirmed: discovery.unconfirmed, detailFailures, limited };
}
