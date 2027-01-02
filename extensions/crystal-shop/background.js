"use strict";

importScripts("catalog.js", "ownership.js", "catalog-match.js");

let writes = Promise.resolve();
let itemIndex;

chrome.runtime.onInstalled.addListener(({ reason }) => {
    if (reason === "update") void refreshShopLists().catch(console.warn);
});

async function refreshShopLists() {
    const tabs = await chrome.tabs.query({ url: [...shopHosts].map(host => `https://${host}/shop*`) });
    const lists = tabs.filter(tab => {
        if (!tab.id || tab.discarded || tab.status !== "complete" || !tab.url || tab.pendingUrl) return false;
        const url = new URL(tab.url);
        return (isShopListingUrl(url) || productId(url) !== null) && url.hash !== "#dbtw-catalog-scan";
    });
    const manifest = chrome.runtime.getManifest();
    const filter = manifest.content_scripts.find(rule => rule.js.includes("shop.js"));
    const pagination = manifest.content_scripts.find(rule => rule.world === "MAIN");
    const outcomes = await Promise.allSettled(lists.map(async tab => {
        const target = { tabId: tab.id };
        const current = await chrome.tabs.sendMessage(tab.id, { action: "shop-filter-version" })
            .catch(() => null);
        if (current?.version === manifest.version) return;
        const url = new URL(tab.url);
        if (url.origin === "https://www.ff14.co.kr" && url.pathname.startsWith("/shop/item/")) {
            await chrome.scripting.executeScript({ target, world: "MAIN", files: pagination.js });
        }
        await chrome.scripting.insertCSS({ target, files: filter.css });
        await chrome.scripting.executeScript({ target, func: () => { globalThis.duckbillCrystalReapply = true; } });
        await chrome.scripting.executeScript({ target, files: filter.js });
        const applied = await chrome.tabs.sendMessage(tab.id, { action: "shop-filter-version" });
        if (applied?.version !== manifest.version) throw new Error("상점 필터를 적용할 수 없습니다.");
    }));
    const failed = outcomes.filter(outcome => outcome.status === "rejected").length;
    return { count: outcomes.length - failed, failed };
}

chrome.runtime.onMessage.addListener((message, sender, respond) => {
    if (sender.id !== chrome.runtime.id || !message || typeof message.action !== "string") return;
    const fromManager = sender.url === chrome.runtime.getURL("manage.html");
    const quickSetting = sender.url === chrome.runtime.getURL("popup.html") && ["profile", "mode"].includes(message.action);
    const fromShop = sender.url && isShopUrl(new URL(sender.url));
    if (!fromManager && !quickSetting && (!fromShop || !["product", "item", "open", "learn-detail"].includes(message.action))) return;
    if (message.action === "open") {
        chrome.runtime.openOptionsPage().then(() => respond({ ok: true }),
            error => respond({ ok: false, error: error.message }));
        return true;
    }
    if (message.action === "refresh-shop-lists") {
        refreshShopLists().then(result => respond({ ok: true, ...result }),
            error => respond({ ok: false, error: error.message }));
        return true;
    }
    const pending = writes.then(() => mutate(message));
    writes = pending.catch(() => {});
    pending.then(result => respond({ ok: true, ...result }),
        error => respond({ ok: false, error: error.message }));
    return true;
});

async function mutate(message) {
    const data = await chrome.storage.local.get(ownershipKey);
    let state = data[ownershipKey] ?? initialOwnership();
    const profile = state.profiles[state.active];
    let count, added;
    switch (message.action) {
        case "profile":
            if (!validLabel(message.label)) throw new Error("보유 목록 이름을 확인하세요.");
            if (!has(state.profiles, message.label)) {
                if (Object.keys(state.profiles).length >= 50) throw new Error("보유 목록은 50개까지 만들 수 있습니다.");
                state.profiles[message.label] = emptyProfile();
            }
            state.active = message.label;
            break;
        case "mode":
            if (!validMode(message.mode)) throw new Error("표시 방식을 확인하세요.");
            state.mode = message.mode;
            break;
        case "product": {
            validateEdit(state, message);
            if (productFilterException(state, message.id, namedFilterException(message.name)))
                throw new Error("이 상품은 보유 필터에서 제외됩니다.");
            const mapping = productMapping(state, message.id);
            if (!mapping && state.catalog?.[message.id]?.pending)
                throw new Error("구성품 연결이 불완전합니다. 확인된 아이템만 개별 체크하세요.");
            if (mapping) {
                for (const id of mapping.items) {
                    if (message.owned) profile.items[id] ??= mapping.names?.[id] ?? crystalItemNames[id] ??
                        (mapping.items.length === 1 ? mapping.name : "");
                    else delete profile.items[id];
                }
                delete profile.products[message.id];
            } else if (message.owned) {
                profile.products[message.id] = safeName(message.name);
            } else {
                delete profile.products[message.id];
            }
            break;
        }
        case "item":
            validateEdit(state, message);
            if (message.productId !== undefined) {
                if (!validId(message.productId) ||
                    !productStatus(state, message.productId).parts.some(part => part.item === message.id))
                    throw new Error("상품 구성이 바뀌었습니다. 목록을 다시 확인하세요.");
                delete profile.products[message.productId];
            }
            if (message.owned) profile.items[message.id] =
                safeName(message.name) || profile.items[message.id] || crystalItemNames[message.id] || "";
            else delete profile.items[message.id];
            break;
        case "mapping":
            if (!validId(message.id)) throw new Error("상품 ID를 확인하세요.");
            if (message.mapping === null) delete state.mappings[message.id];
            else {
                const mapping = readMapping(message.mapping);
                if (productFilterException(state, message.id, namedFilterException(mapping.name)))
                    throw new Error("이 상품은 보유 필터에서 제외됩니다.");
                state.mappings[message.id] = mapping;
            }
            break;
        case "learn-detail": {
            const { id, detail } = message;
            if (!validId(id) || typeof detail?.name !== "string" || !detail.name.trim() || detail.name.length > 200 ||
                !Array.isArray(detail.components) || detail.components.length > 100 ||
                !detail.components.every(name => typeof name === "string" && name.length > 0 && name.length <= 200))
                throw new Error("상품 상세 정보를 확인할 수 없습니다.");
            if (productMapping(state, id) || productFilterException(state, id) ||
                state.catalog?.[id]?.detailChecked === crystalDetailRevision)
                return {};
            itemIndex ??= loadCrystalItemIndex().catch(error => { itemIndex = null; throw error; });
            const row = await matchCrystalDetail(detail, await itemIndex);
            const received = readShopCatalog({ [id]: row }, 1);
            state.catalog ??= {};
            if (!has(state.catalog, id) && Object.keys(state.catalog).length >= 15000)
                throw new Error("상점 상품 저장 한도를 넘었습니다.");
            const category = state.catalog[id]?.category;
            state.catalog[id] = category ? { ...received[id], category } : received[id];
            break;
        }
        case "catalog": {
            const received = readShopCatalog(message.products, 100);
            state.catalog ??= {};
            for (const [id, row] of Object.entries(received)) {
                const previous = state.catalog[id];
                const exception = row.exception ?? previous?.exception;
                const category = row.category ?? previous?.category;
                if (exception) state.catalog[id] = { name: previous?.name ?? row.name, items: [], names: {}, exception };
                else if (message.detail === true || (!previous?.items.length && !previous?.detailChecked))
                    state.catalog[id] = row;
                if (category) state.catalog[id].category = category;
            }
            if (Object.keys(state.catalog).length > 15000) throw new Error("상점 상품 저장 한도를 넘었습니다.");
            break;
        }
        case "import": {
            const imported = readGameExport(message.file ?? {});
            if (!has(state.profiles, imported.character)) {
                if (Object.keys(state.profiles).length >= 50) throw new Error("보유 목록은 50개까지 만들 수 있습니다.");
                state.profiles[imported.character] = emptyProfile();
            }
            const items = state.profiles[imported.character].items;
            const ids = Object.keys(imported.items);
            added = ids.filter(id => !has(items, id)).length;
            if (Object.keys(items).length + added > 50000) throw new Error("보유 아이템은 목록당 50,000개까지 저장할 수 있습니다.");
            Object.assign(items, imported.items);
            state.active = imported.character;
            count = ids.length;
            break;
        }
        case "restore":
            state = readBackup(message.file ?? {});
            break;
        default:
            throw new Error("지원하지 않는 작업입니다.");
    }
    await chrome.storage.local.set({ [ownershipKey]: state });
    return { count, added };
}

function validateEdit(state, message) {
    if (message.profile !== state.active) throw new Error("선택된 보유 목록이 바뀌었습니다. 다시 시도하세요.");
    if (!validId(message.id) || typeof message.owned !== "boolean") throw new Error("항목 정보를 확인하세요.");
}

function safeName(name) {
    return typeof name === "string" ? name.trim().slice(0, 200) : "";
}
