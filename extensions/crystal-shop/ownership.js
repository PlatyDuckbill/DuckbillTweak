"use strict";

const ownershipKey = "crystalShopOwnershipV1";
const crystalDetailRevision = 3;
const defaultProfile = "기본";
const emptyProfile = () => ({ items: {}, products: {} });
const initialOwnership = () => ({
    active: defaultProfile, mode: "mark", profiles: { [defaultProfile]: emptyProfile() }, mappings: {}, catalog: {},
});
const validId = id => Number.isInteger(id) && id > 0 && id <= 999999;
const has = (object, key) => Object.hasOwn(object, key);
const validLabel = label => typeof label === "string" && label.length > 0 && label.length <= 100 &&
    label === label.trim() && !has(Object.prototype, label);
const validCategory = name => typeof name === "string" && name.length > 0 && name.length <= 30 && name === name.trim();
const validMode = mode => ["mark", "hide", "off"].includes(mode);
const shopHosts = new Set(["www.ff14.co.kr", "ff14.game.daum.net"]);
const filterExceptionLabels = Object.freeze({
    pass: "이용권", ceremony: "영원한 언약식", dye: "염료", boost: "모험록",
    service: "부가서비스", consumable: "소모품", support: "지원 상품", furnishing: "하우징",
    account: "계정 상품",
});
// Published product IDs whose names do not always include their storefront category.
const knownFilterExceptions = Object.freeze({
    1: "pass", 2: "pass", 36: "ceremony", 37: "ceremony", 38: "ceremony",
    482: "dye", 483: "dye", 484: "dye", 485: "dye", 486: "dye", 487: "dye", 492: "dye",
    493: "dye", 1243: "dye", 1244: "dye", 2241: "pass", 2257: "pass", 4220: "support",
    2890: "account", 2891: "account", 2892: "account", 3483: "account", 3791: "account", 4416: "account",
});

function categoryFilterException(path) {
    const category = /^\/shop\/item\/([^/]+)\/?$/i.exec(path)?.[1].toLowerCase();
    if (/^use(?:_sub\d+)?$/.test(category ?? "")) return "pass";
    if (category === "item_sub4") return "ceremony";
    if (category === "costume_sub5") return "dye";
    if (category === "service_sub2") return "boost";
    if (category === "service_sub3") return "account";
    if (/^service(?:_sub[145])?$/.test(category ?? "")) return "service";
    if (category === "item_sub1") return "consumable";
    if (category === "item_sub10") return "support";
    if (category === "item_sub5") return "furnishing";
    return null;
}

function namedFilterException(value) {
    if (typeof value !== "string") return null;
    const name = value.trim().replace(/\s+/g, " ");
    if (/서약 ?팔찌|^영원한 언약식|언약자 ?팔찌|언약의 반지/u.test(name)) return "ceremony";
    if (/모험록|^(?:시나리오|레벨) ?점핑/u.test(name)) return "boost";
    if (/이용권|^(?:정액제|정량제)|^스타터 패키지$/u.test(name)) return "pass";
    if (/^부가서비스|집사 고용권|이름 변경권|서버 이전권|홈 월드 이전권|캐릭터 이름 변경|^변경권/u.test(name)) return "service";
    if (/^염료|^특수 ?염료/u.test(name) ||
        /^(?:금속질 [가-힣]+색|부드러운 연(?:분홍|녹색|파랑|보라)|순백색|칠흑색|짙은 (?:녹색|파랑색|갈색|빨강))(?: \d+(?:\+\d+)? ?(?:개 ?)?묶음)?$/u.test(name))
        return "dye";
    if (/^환상약|^(?:표준|고급) ?환상약/u.test(name)) return "consumable";
    if (/^모험가 지원 세트/u.test(name)) return "support";
    if (/^디지털 (?:콜렉터|컬렉터)/u.test(name)) return "account";
    if (/^하우징/u.test(name)) return "furnishing";
    return null;
}

function productFilterException(state, id, observed = null) {
    const canonical = crystalProductAliases[id] ?? id;
    const product = state.catalog?.[id];
    const custom = state.mappings[id] ?? state.mappings[canonical];
    return knownFilterExceptions[id] ?? knownFilterExceptions[canonical] ?? product?.exception ?? observed ??
        namedFilterException(product?.name) ?? namedFilterException(custom?.name) ??
        namedFilterException(state.profiles[state.active].products[id]) ??
        Object.values(product?.names ?? {}).map(namedFilterException).find(Boolean) ?? null;
}

function isShopUrl(url) {
    return url.protocol === "https:" && shopHosts.has(url.hostname) && /^\/shop(?:\/|$)/.test(url.pathname);
}

function isShopListingUrl(url) {
    return isShopUrl(url) &&
        /^\/shop\/?$|^\/shop\/(?:item|search)(?:\/|$)|^\/shop\/home(?:\/(?:index|search))?\/?$/i.test(url.pathname);
}

function productId(url) {
    if (!isShopUrl(url)) return null;
    const match = /^\/shop\/home\/detail\/([1-9]\d{0,5})\/?$/i.exec(url.pathname);
    return match ? Number(match[1]) : null;
}

function productMapping(state, id) {
    const canonical = crystalProductAliases[id] ?? id;
    const learned = state.catalog?.[id];
    return state.mappings[id] ?? state.mappings[canonical] ?? crystalCatalog[canonical] ??
        (learned?.items.length ? learned : undefined);
}

// A partial match is never an authoritative mapping. Keep its rows separate
// so older readers cannot mistake just the resolved subset for a whole set.
function componentRows(state, id) {
    const mapping = productMapping(state, id);
    if (!mapping) return state.catalog?.[id]?.pending ?? [];
    const profile = state.profiles[state.active];
    return mapping.items.map(item => ({
        item,
        name: mapping.names?.[item] || crystalItemNames[item] || profile.items[item] ||
            (mapping.items.length === 1 ? mapping.name : `아이템 #${item}`),
    }));
}

function productStatus(state, id, observed = null) {
    const exception = productFilterException(state, id, observed);
    if (exception) return { owned: false, partial: false, count: 0, total: 0, exception, parts: [] };
    const profile = state.profiles[state.active];
    const parts = componentRows(state, id).map(({ item, name }) => ({
        item, name, checked: item === null ? null : has(profile.items, item),
    }));
    const total = parts.length;
    const count = parts.filter(part => part.checked).length;
    const unresolved = parts.filter(part => part.checked === null).length;
    const direct = has(profile.products, id);
    const bundle = total > 1;
    // A product-only check made before its contents were known is not evidence
    // of every item. Preserve the old entry until the user confirms the set.
    const owned = (direct && !bundle) || (total > 0 && count === total);
    return {
        owned, partial: count > 0 && !owned, count, total, parts, unresolved, bundle,
        previousCheck: direct && bundle && !owned,
        exception: null,
    };
}

function bundleLabel(status) {
    const label = status.owned ? "전체 보유" : status.partial ? "일부 보유" : "세트";
    const suffix = status.unresolved ? ` · 미확인 ${status.unresolved}` : "";
    return `${label} ${status.count}/${status.total}${suffix}`;
}

function partState(part) {
    return part.checked === null ? "미확인" : part.checked ? "보유 중" : "미체크";
}

function bundleDescription(status) {
    return status.parts.map(part => `${partState(part)} · ${part.name}`).join("\n");
}

function bundleHint(status) {
    if (status.unresolved) return "연결되지 않은 구성품이 있어 세트를 숨기지 않습니다.";
    if (status.previousCheck) return "기존 상품 체크가 있습니다. 전체 보유 여부를 구성품별로 확인하세요.";
    return "같은 아이템이 포함된 단품과 다른 세트에도 반영됩니다.";
}

function readNamedIds(record, limit) {
    const entries = readEntries(record, limit);
    for (const [key, name] of entries) {
        if (!validId(Number(key)) || String(Number(key)) !== key || typeof name !== "string" || name.length > 200)
            throw new Error("항목 ID 또는 이름 형식을 확인하세요.");
    }
    return Object.fromEntries(entries);
}

function readEntries(record, limit) {
    if (!record || typeof record !== "object" || Array.isArray(record))
        throw new Error("파일 형식이 올바르지 않습니다.");
    const entries = Object.entries(record);
    if (entries.length > limit) throw new Error("파일에 항목이 너무 많습니다.");
    return entries;
}

function readMapping(mapping) {
    if (!mapping || typeof mapping.name !== "string" || mapping.name.trim().length === 0 || mapping.name.length > 200 ||
        !Array.isArray(mapping.items) || mapping.items.length < 1 || mapping.items.length > 100 ||
        !mapping.items.every(validId))
        throw new Error("상품명과 게임 아이템 ID 목록을 확인하세요.");
    return { name: mapping.name.trim(), items: [...new Set(mapping.items)] };
}

function readShopCatalog(catalog, limit) {
    const products = {};
    for (const [key, row] of readEntries(catalog, limit)) {
        if (!validId(Number(key)) || String(Number(key)) !== key || !row ||
            typeof row.name !== "string" || !row.name.trim() || row.name.length > 200 ||
            !Array.isArray(row.items) || row.items.length > 100 || !row.items.every(validId))
            throw new Error("상점 상품 목록 형식을 확인하세요.");
        const names = readNamedIds(row.names ?? {}, 100);
        const items = [...new Set(row.items)];
        if (Object.keys(names).some(id => !items.includes(Number(id))))
            throw new Error("상점 구성품 이름 형식을 확인하세요.");
        if (row.exception != null && (typeof row.exception !== "string" || !has(filterExceptionLabels, row.exception)))
            throw new Error("상점 상품 제외 분류를 확인하세요.");
        products[key] = { name: row.name.trim(), items, names };
        if (row.pending !== undefined) {
            if (items.length || !Array.isArray(row.pending) || row.pending.length < 2 || row.pending.length > 100 ||
                !row.pending.some(part => part?.item === null) ||
                row.pending.some(part => !part || (part.item !== null && !validId(part.item)) ||
                    typeof part.name !== "string" || !part.name.trim() || part.name.length > 200))
                throw new Error("일부 구성품의 연결 정보를 확인하세요.");
            products[key].pending = row.pending.map(({ item, name }) => ({ item, name }));
        }
        if (row.exception) products[key].exception = row.exception;
        if (row.category !== undefined) {
            if (!validCategory(row.category)) throw new Error("상점 상품 분류를 확인하세요.");
            products[key].category = row.category;
        }
        if ([true, 2, crystalDetailRevision].includes(row.detailChecked))
            products[key].detailChecked = row.detailChecked;
    }
    return products;
}

function readBackup(file) {
    const state = file.state;
    if (file.format !== "duckbill-crystal-shop-backup" || file.version !== 1 ||
        !state || !validLabel(state.active) || !validMode(state.mode))
        throw new Error("크리스탈샵 확장 백업 파일을 선택하세요.");
    const profiles = {};
    for (const [label, profile] of readEntries(state.profiles, 50)) {
        if (!validLabel(label) || !profile) throw new Error("보유 목록 이름을 확인하세요.");
        profiles[label] = { items: readNamedIds(profile.items, 50000), products: readNamedIds(profile.products, 20000) };
    }
    if (!has(profiles, state.active)) throw new Error("백업에 선택된 보유 목록이 없습니다.");
    const mappings = {};
    for (const [key, mapping] of readEntries(state.mappings, 20000)) {
        if (!validId(Number(key)) || String(Number(key)) !== key) throw new Error("상품 ID가 올바르지 않습니다.");
        mappings[key] = readMapping(mapping);
    }
    const catalog = readShopCatalog(state.catalog ?? {}, 15000);
    return { active: state.active, mode: state.mode, profiles, mappings, catalog };
}

function readGameExport(file) {
    if (file.format !== "duckbilltweak-ownership" || file.version !== 1 ||
        !validLabel(file.character) || !Array.isArray(file.items) || file.items.length > 50000)
        throw new Error("DuckbillTweak에서 내보낸 보유 정보 JSON을 선택하세요.");
    const items = {};
    for (const entry of file.items) {
        if (!entry || !validId(entry.itemId) || typeof entry.name !== "string" || entry.name.length > 200)
            throw new Error("게임 아이템 ID 또는 이름을 확인하세요.");
        items[entry.itemId] = entry.name;
    }
    return { character: file.character, items };
}
